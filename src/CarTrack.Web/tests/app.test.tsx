import { afterEach, beforeEach, describe, expect, setDefaultTimeout, spyOn, test } from "bun:test";
import { act, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { I18nextProvider } from "react-i18next";
import { App } from "../src/App";
import { initializeI18n, resolveLanguage } from "../src/i18n";

// Rendering the complete SPA competes with the other Docker build stages on shared runners.
setDefaultTimeout(30_000);

let fetchMock: ReturnType<typeof spyOn<typeof globalThis, "fetch">>;
beforeEach(() => { fetchMock = spyOn(globalThis, "fetch"); });
afterEach(() => fetchMock.mockRestore());

const emptyCatalog = {
  available: false, repository: "MeterApp/vehicle-db", version: null, lastAppliedAt: null,
  lastSuccessfulCheckAt: null, lastCheckedAt: null, missingEvidenceSources: 0, licenseUrl: null,
};

const emptyStatistics = {
  totals: { vehicles: 0, drivenVehicles: 0, manufacturers: 0, models: 0, currentVehicles: 0, formerVehicles: 0, drivingEvents: 0,
    personalDistanceKm: null, knownDistanceEvents: 0, unavailableDistanceEvents: 0, personalDistanceEstimated: false,
    ownershipMileageKm: null, knownMileagePeriods: 0, unavailableMileagePeriods: 0, ownershipMileageEstimated: false,
    averageOwnershipDays: null, knownDurationPeriods: 0, totalOwnershipDays: null },
  distributions: { manufacturers: [], vehicleTypes: [], powertrains: [], energySources: [], transmissions: [] },
  records: {}, years: [], options: { manufacturers: [], vehicleTypes: [], firstYear: null, lastYear: null },
};

function mockSignedIn(language: "de" | "en", isAdmin = false, responses: Record<string, Response[]> = {}, theme = "System") {
  fetchMock.mockImplementation(Object.assign(async (input: RequestInfo | URL) => {
    const path = String(input);
    const queued = responses[path]?.shift();
    if (queued) return queued;
    switch (path) {
      case "/api/v1/me": return Response.json({ id: "fixture", displayName: "Example", language, theme, isAdmin, today: "2026-12-18", defaultPlateCountryCode: null });
      case "/auth/csrf": return Response.json({ requestToken: "fictional-request-token" });
      case "/api/v1/statistics": return Response.json(emptyStatistics);
      case "/api/v1/history?page=1&limit=5": return Response.json({ page: 1, limit: 5, total: 0, entries: [] });
      case "/api/v1/reference/countries": return Response.json(["DE", "FR", "US"]);
      case "/api/v1/garage?current=true&page=1&limit=24": return Response.json({ page: 1, limit: 24, total: 0, vehicles: [] });
      case "/api/v1/vehicles?page=1&limit=24": return Response.json({ page: 1, limit: 24, total: 0, vehicles: [] });
      case "/api/v1/catalog/status": return Response.json(emptyCatalog);
      case "/api/v1/me/preferences/vehicle-types": return Response.json([]);
      case "/api/v1/admin/status": return Response.json({ version: "0.1.0", commit: null, databaseStatus: "Healthy" });
      case "/api/v1/admin/catalog/runs?page=1&limit=25": return Response.json({ page: 1, limit: 25, total: 0, runs: [] });
      default:
        if (path.endsWith("/images")) return Response.json({ enabled: true, maxUploadBytes: 20_000_000, maxImages: 20, mainImageId: null, images: [] });
        if (path.endsWith("/odometer")) return Response.json({ kilometers: null, ambiguous: false, readings: [] });
        if (path.endsWith("/owners")) return Response.json({ owners: [], isCurrentOwner: false });
        throw new Error(`Unexpected request: ${path}`);
    }
  }, { preconnect: globalThis.fetch.preconnect }));
}

async function renderApp(language: "de" | "en" = "de", path = "/", routerState?: unknown) {
  window.history.replaceState(routerState ? { usr: routerState, key: "fixture", idx: 0 } : {}, "", path);
  const i18n = await initializeI18n(language);
  await act(async () => {
    render(
      <I18nextProvider i18n={i18n}>
        <App />
      </I18nextProvider>,
    );
  });
}

describe("Language selection", () => {
  test("uses a supported browser language and falls back to English", () => {
    expect(resolveLanguage(["de-DE"])).toBe("de");
    expect(resolveLanguage(["en-GB"])).toBe("en");
    expect(resolveLanguage(["fr-FR", "de-AT"])).toBe("de");
    expect(resolveLanguage(["fr-FR"])).toBe("en");
    expect(resolveLanguage([])).toBe("en");
  });

  test("renders German and switches the application to English", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 401 }));
    await renderApp();

    expect(screen.getByRole("heading", { name: "Deine Fahrzeughistorie" })).toBeDefined();
    expect(document.documentElement.lang).toBe("de");

    fireEvent.change(screen.getByRole("combobox", { name: "Sprache" }), { target: { value: "en" } });

    await waitFor(() => {
      expect(screen.getByRole("heading", { name: "Your vehicle history" })).toBeDefined();
      expect(document.documentElement.lang).toBe("en");
      expect(screen.getByRole("combobox", { name: "Language" })).toBeDefined();
    });
  });
});

describe("Dashboard plates", () => {
  test("displays the current garage plate and historically resolved drive plates without guessing missing plates", async () => {
    const currentPlate = { id: "current", countryCode: "DE", displayValue: "XX CT 900", isPrimary: true, confirmedForToday: true };
    const historicPlate = { id: "historical", countryCode: "FR", displayValue: "AA-000-ZZ", isPrimary: false, confirmedForToday: true };
    const drive = { id: "drive", vehicleId: "vehicle", kind: "driving", manufacturerName: "Example", modelName: "Roadster",
      start: { year: 2022 }, distanceKm: null, dated: true };
    mockSignedIn("en", false, {
      "/api/v1/garage?current=true&page=1&limit=24": [Response.json({ page: 1, limit: 24, total: 1, vehicles: [
        { id: "vehicle", manufacturerName: "Example", modelName: "Roadster", plate: currentPlate, current: true, periods: [] },
      ] })],
      "/api/v1/history?page=1&limit=5": [Response.json({ page: 1, limit: 5, total: 2, entries: [
        { ...drive, plate: historicPlate }, { ...drive, id: "uncertain-drive", modelName: "Tourer", plate: null },
      ] })],
    });
    await renderApp("en");
    expect(await screen.findByText("XX CT 900")).toBeDefined();
    expect(await screen.findByText("AA-000-ZZ")).toBeDefined();
    const unknownDrive = screen.getByRole("link", { name: /Example Tourer/ });
    expect(within(unknownDrive).queryByText("License plate")).toBeNull();
  });
});

describe("Catalog attribution", () => {
  test("displays the compilation license and links to the verified original source terms in both languages", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 401 }));
    await renderApp();
    expect(screen.getByRole("link", { name: "MeterApp und Mitwirkenden" }).getAttribute("href")).toBe("https://github.com/MeterApp/vehicle-db");
    expect(screen.getByRole("link", { name: "CC BY 4.0" }).getAttribute("href")).toBe("https://creativecommons.org/licenses/by/4.0/");
    expect(screen.getByRole("link", { name: "Originalquellen und Lizenzen (Referenzstand 2.155.0)" }).getAttribute("href"))
      .toBe("https://github.com/MeterApp/vehicle-db/blob/v2.155.0/DATA-LICENSE.md");

    fireEvent.change(screen.getByRole("combobox", { name: "Sprache" }), { target: { value: "en" } });
    expect(await screen.findByRole("link", { name: "MeterApp and contributors" })).toBeDefined();
    expect(screen.getByRole("link", { name: "Original sources and licenses (reference release 2.155.0)" })).toBeDefined();
  });
});

describe("Catalog status", () => {
  test("shows the applied release and its source terms after refresh to an ordinary user", async () => {
    const licenseUrl = "https://github.com/MeterApp/vehicle-db/blob/v2.200.0/DATA-LICENSE.md";
    mockSignedIn("de", false, { "/api/v1/catalog/status": [Response.json(emptyCatalog), Response.json({
      ...emptyCatalog, available: true, version: "v2.200.0", licenseUrl, missingEvidenceSources: 27,
      lastAppliedAt: "2026-12-18T10:00:00Z", lastSuccessfulCheckAt: "2026-12-18T10:00:00Z",
    })] });
    await renderApp();
    expect(await screen.findByText("Noch kein Katalog importiert.")).toBeDefined();
    fireEvent.click(screen.getByRole("button", { name: "Katalogstand aktualisieren" }));
    expect(await screen.findByText("Datenstand v2.200.0")).toBeDefined();
    expect(screen.getByText("Bei 27 Belegen fehlen Quellenmetadaten.")).toBeDefined();
    expect(screen.getByRole("link", { name: "Originalquellen und Lizenzen (v2.200.0)" }).getAttribute("href")).toBe(licenseUrl);
    expect(fetchMock.mock.calls.some(([url]) => String(url).startsWith("/api/v1/admin/"))).toBe(false);
  });
});

describe("Catalog vehicle type preferences", () => {
  test("saves an explicit deselection with CSRF and shows an empty search selection", async () => {
    const path = "/api/v1/me/preferences/vehicle-types";
    mockSignedIn("de", false, {
      [path]: [Response.json([{ id: "fixture-motorcycle", externalId: 1, name: "Motorcycle", enabled: true }])],
      [`${path}/fixture-motorcycle`]: [new Response(null, { status: 204 })],
    });
    await renderApp("de", "/settings");
    const checkbox = await screen.findByRole("checkbox", { name: "Motorrad" }) as HTMLInputElement;
    expect(checkbox.checked).toBe(true);
    await waitFor(() => expect(checkbox.disabled).toBe(false));
    fireEvent.click(checkbox);
    expect(await screen.findByText("Du hast keine Fahrzeugtypen für die Katalogsuche ausgewählt.")).toBeDefined();
    expect(checkbox.checked).toBe(false);
    const request = fetchMock.mock.calls.find(([url]) => url === `${path}/fixture-motorcycle`);
    expect(request?.[1]?.method).toBe("PUT");
    expect(new Headers(request?.[1]?.headers).get("X-CSRF-TOKEN")).toBe("fictional-request-token");
    expect(JSON.parse(request?.[1]?.body as string)).toEqual({ enabled: false });
  });
});

describe("Catalog search UI", () => {
  const model = { id: "fixture-model", manufacturerId: "fixture-make", manufacturer: "Fiktiv", vehicleTypeId: "fixture-type", vehicleType: "Passenger car", name: "Raven", isActive: true };
  const firstSearch = "/api/v1/catalog/search?q=raven&page=1&limit=25";
  test("debounces input for 300 ms and displays local model details with missing provenance", async () => {
    mockSignedIn("en", false, {
      [firstSearch]: [Response.json({ page: 1, limit: 25, total: 1, models: [model] })],
      "/api/v1/catalog/models/fixture-model": [Response.json({ model, modelYears: [{ id: "fixture-year", year: 2020, isActive: true, sources: [] }],
        identities: [{ id: "fixture-generation", kind: "generation", name: "Generation F1", parentId: null, isAvailableForSelection: true,
          codes: ["F1"], years: [2020], yearBasis: "catalog-year" }],
        evidence: [{ id: "fixture-evidence", externalSourceId: "fixture-missing", url: "https://example.invalid/evidence", hasSourceMetadata: false, source: null }],
      })],
    });
    await renderApp("en", "/settings");
    const search = screen.getByRole("searchbox", { name: "Manufacturer or model" });
    fireEvent.change(search, { target: { value: "ra" } });
    await act(async () => { await new Promise((resolve) => setTimeout(resolve, 100)); });
    fireEvent.change(search, { target: { value: "raven" } });
    await act(async () => { await new Promise((resolve) => setTimeout(resolve, 150)); });
    expect(fetchMock.mock.calls.some(([url]) => String(url).startsWith("/api/v1/catalog/search?"))).toBe(false);
    expect(await screen.findByText("Fiktiv Raven")).toBeDefined();
    const requests = fetchMock.mock.calls.filter(([url]) => String(url).startsWith("/api/v1/catalog/search?"));
    expect(requests.map(([url]) => url)).toEqual([firstSearch]);
    fireEvent.click(screen.getByRole("button", { name: /Fiktiv Raven/ }));
    expect(await screen.findByText("Generation F1")).toBeDefined();
    expect(screen.getByRole("link", { name: "fixture-missing" })).toBeDefined();
    expect(screen.getByText(/Source metadata missing/)).toBeDefined();
  });

  test("refreshes the search after a type preference changes and displays the empty result", async () => {
    const typesPath = "/api/v1/me/preferences/vehicle-types";
    mockSignedIn("en", false, {
      [typesPath]: [Response.json([{ id: "fixture-type", externalId: 2, name: "Passenger Car", enabled: true }])],
      [`${typesPath}/fixture-type`]: [new Response(null, { status: 204 })],
      [firstSearch]: [Response.json({ page: 1, limit: 25, total: 1, models: [model] }), Response.json({ page: 1, limit: 25, total: 0, models: [] })],
    });
    await renderApp("en", "/settings");
    fireEvent.change(screen.getByRole("searchbox", { name: "Manufacturer or model" }), { target: { value: "raven" } });
    expect(await screen.findByText("Fiktiv Raven")).toBeDefined();
    fireEvent.click(screen.getByRole("checkbox", { name: "Passenger car" }));
    expect(await screen.findByText("No matching models found.")).toBeDefined();
    expect(screen.queryByText("Fiktiv Raven")).toBeNull();
  });
});

describe("Session UI", () => {
  test("offers browser navigation to Keycloak when signed out", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 401 }));
    await renderApp();
    const login = await screen.findByRole("link", { name: "Anmelden" });
    expect(login.getAttribute("href")).toBe("/auth/login");
  });

  test("uses the personal language and submits a CSRF-protected logout form", async () => {
    mockSignedIn("en");
    await renderApp();
    const logout = await screen.findByRole("button", { name: "Sign out" }) as HTMLButtonElement;
    await waitFor(() => expect(logout.disabled).toBe(false));
    expect(document.documentElement.lang).toBe("en");
    expect(logout.form?.getAttribute("method")).toBe("post");
    expect(logout.form?.getAttribute("action")).toBe("/auth/logout");
    const token = logout.form?.querySelector<HTMLInputElement>("input[name=__RequestVerificationToken]");
    expect(token?.value).toBe("fictional-request-token");
  });

  test("saves language changes for the signed-in user and supports the browser-language default", async () => {
    mockSignedIn("de", false, { "/api/v1/me/preferences": [new Response(null, { status: 204 }), new Response(null, { status: 204 })] });
    await renderApp();

    fireEvent.change(screen.getByRole("combobox", { name: "Sprache" }), { target: { value: "en" } });
    await waitFor(() => {
      expect(document.documentElement.lang).toBe("en");
      expect((screen.getByRole("combobox", { name: "Language" }) as HTMLSelectElement).disabled).toBe(false);
    });
    const preferenceRequests = () => fetchMock.mock.calls.filter(([url]) => url === "/api/v1/me/preferences");
    expect(preferenceRequests()).toHaveLength(1);
    const [url, request] = preferenceRequests()[0]!;
    expect(url).toBe("/api/v1/me/preferences");
    expect(request?.method).toBe("PATCH");
    expect(new Headers(request?.headers).get("X-CSRF-TOKEN")).toBe("fictional-request-token");
    expect(JSON.parse(request?.body as string)).toEqual({ language: "en" });

    fireEvent.change(screen.getByRole("combobox", { name: "Language" }), { target: { value: "auto" } });
    await waitFor(() => expect(document.documentElement.lang).toBe(resolveLanguage(navigator.languages)));
    await waitFor(() => expect((screen.getByRole("combobox", { name: /^(Language|Sprache)$/ }) as HTMLSelectElement).value).toBe("auto"));
    expect(preferenceRequests()).toHaveLength(2);
    expect(JSON.parse(preferenceRequests()[1]![1]?.body as string)).toEqual({ language: null });
  });

  test("a failed preference change preserves the current language", async () => {
    mockSignedIn("de", false, { "/api/v1/me/preferences": [new Response(null, { status: 400 })] });
    await renderApp();

    fireEvent.change(screen.getByRole("combobox", { name: "Sprache" }), { target: { value: "en" } });
    expect(await screen.findByRole("alert")).toBeDefined();
    expect(document.documentElement.lang).toBe("de");
    expect((screen.getByRole("combobox", { name: "Sprache" }) as HTMLSelectElement).value).toBe("de");
  });

  test("distinguishes a temporary authentication outage and allows retry", async () => {
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 503 }));
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 401 }));
    await renderApp();
    expect(await screen.findByRole("alert")).toBeDefined();
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Erneut versuchen" })));
    expect(await screen.findByRole("link", { name: "Anmelden" })).toBeDefined();
  });
});

describe("Theme preference", () => {
  test("loads the personal theme and switches back to the automatic system theme only after saving", async () => {
    mockSignedIn("en", false, { "/api/v1/me/preferences/theme": [new Response(null, { status: 204 })] }, "Dark");
    await renderApp("en", "/settings");
    expect(document.documentElement.dataset.theme).toBe("dark");
    const select = screen.getByRole("combobox", { name: "Theme" }) as HTMLSelectElement;
    await waitFor(() => expect(select.disabled).toBe(false));
    fireEvent.change(select, { target: { value: "System" } });
    await waitFor(() => expect(document.documentElement.dataset.theme).toBeUndefined());
    const request = fetchMock.mock.calls.find(([url]) => url === "/api/v1/me/preferences/theme");
    expect(request?.[1]?.method).toBe("PATCH");
    expect(new Headers(request?.[1]?.headers).get("X-CSRF-TOKEN")).toBe("fictional-request-token");
    expect(JSON.parse(request?.[1]?.body as string)).toEqual({ theme: "System" });
  });

  test("keeps the previous theme if saving fails", async () => {
    mockSignedIn("de", false, { "/api/v1/me/preferences/theme": [new Response(null, { status: 400 })] }, "Light");
    await renderApp("de", "/settings");
    fireEvent.change(screen.getByRole("combobox", { name: "Design" }), { target: { value: "Dark" } });
    expect(await screen.findByText("Die Designeinstellung konnte nicht gespeichert werden.")).toBeDefined();
    expect(document.documentElement.dataset.theme).toBe("light");
    expect((screen.getByRole("combobox", { name: "Design" }) as HTMLSelectElement).value).toBe("Light");
  });
});

describe("Admin status", () => {
  test("displays localized build and database status to administrators", async () => {
    const commit = "0123456789abcdef0123456789abcdef01234567";
    mockSignedIn("de", true, { "/api/v1/admin/status": [Response.json({ version: "0.2.3", commit, databaseStatus: "Healthy" })] });
    await renderApp("de", "/admin");
    expect(await screen.findByRole("heading", { name: "Systemstatus" })).toBeDefined();
    expect(await screen.findByText("0.2.3")).toBeDefined();
    expect(screen.getByText(commit)).toBeDefined();
    expect(screen.getByText("Bereit")).toBeDefined();
    const request = fetchMock.mock.calls.find(([url]) => url === "/api/v1/admin/status");
    expect(request?.[1]?.cache).toBe("no-store");
  });

  test("does not request admin status for ordinary users", async () => {
    mockSignedIn("de");
    await renderApp("de", "/admin");
    await waitFor(() => expect((screen.getByRole("button", { name: "Abmelden" }) as HTMLButtonElement).disabled).toBe(false));
    expect(screen.queryByRole("heading", { name: "Systemstatus" })).toBeNull();
    expect(fetchMock.mock.calls.some(([url]) => String(url).startsWith("/api/v1/admin/"))).toBe(false);
  });

  test("retries temporary errors and refreshes the build and readiness status", async () => {
    mockSignedIn("en", true, { "/api/v1/admin/status": [
      new Response(null, { status: 503 }),
      Response.json({ version: "0.1.0", commit: null, databaseStatus: "Unhealthy" }),
      Response.json({ version: "0.1.0", commit: null, databaseStatus: "Healthy" }),
    ] });
    await renderApp("de", "/admin");
    expect(await screen.findByText("System status is currently unavailable.")).toBeDefined();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(await screen.findByText("Not ready")).toBeDefined();
    expect(screen.getByText("Unknown")).toBeDefined();
    fireEvent.click(screen.getByRole("button", { name: "Refresh" }));
    expect(await screen.findByText("Ready")).toBeDefined();
  });

  test("removes a previously visible status when the server withdraws admin access", async () => {
    mockSignedIn("de", true, { "/api/v1/admin/status": [
      Response.json({ version: "0.1.0", commit: null, databaseStatus: "Healthy" }), new Response(null, { status: 403 }),
    ] });
    await renderApp("de", "/admin");
    expect(await screen.findByText("Bereit")).toBeDefined();
    const status = screen.getByRole("region", { name: "Systemstatus" });
    await act(async () => { fireEvent.click(within(status).getByRole("button", { name: "Aktualisieren" })); });
    await waitFor(() => expect(document.contains(status)).toBe(false));
    expect(screen.queryByText("Systemstatus")).toBeNull();
    expect(screen.queryByText("0.1.0")).toBeNull();
  });
});


describe("Catalog import administration", () => {
  const run = {
    id: "fixture-run", trigger: "Manual", status: "Applied", releaseTag: "v1.0.0",
    startedAt: "2026-12-18T10:00:00Z", completedAt: "2026-12-18T10:00:10Z",
    inserted: 16, updated: 0, retired: 0, reactivated: 0, unchanged: 0, missingEvidenceSources: 1,
    failureCategory: null, failureDetails: null,
  };
  const firstPage = "/api/v1/admin/catalog/runs?page=1&limit=25";
  const sync = "/api/v1/admin/catalog/sync";

  test("starts a CSRF-protected import and refreshes the applied status and run history", async () => {
    mockSignedIn("de", true, {
      [firstPage]: [Response.json({ page: 1, limit: 25, total: 0, runs: [] }), Response.json({ page: 1, limit: 25, total: 1, runs: [run] })],
      [sync]: [new Response(null, { status: 202 })],
      "/api/v1/catalog/status": [Response.json(emptyCatalog), Response.json({
        ...emptyCatalog, available: true, version: "v1.0.0", missingEvidenceSources: 1,
      })],
    });
    await renderApp("de", "/admin");
    expect(await screen.findByText("Noch keine Importläufe.")).toBeDefined();
    const catalogImport = screen.getByRole("region", { name: "Katalogimport" });
    await act(async () => { fireEvent.click(within(catalogImport).getByRole("button", { name: "Import starten" })); });
    expect(await screen.findByText("Der Import wurde angenommen.")).toBeDefined();
    expect(await screen.findByText("Übernommen v1.0.0")).toBeDefined();
    expect(await screen.findByText("Datenstand v1.0.0")).toBeDefined();
    const request = fetchMock.mock.calls.find(([url]) => url === sync);
    expect(request?.[1]?.method).toBe("POST");
    expect(new Headers(request?.[1]?.headers).get("X-CSRF-TOKEN")).toBe("fictional-request-token");
  });

  test("shows busy feedback, sanitized retirement details and paginated history", async () => {
    const failed = { ...run, id: "fixture-failed", releaseTag: "v2.0.0", status: "Failed", failureCategory: "RetirementLimit",
      failureDetails: { limitPercent: 10, groups: [{ group: "Models", previouslyActive: 100, missing: 11 }] } };
    const failurePage = { page: 1, limit: 25, total: 26, runs: [failed] };
    mockSignedIn("en", true, {
      [firstPage]: [Response.json(failurePage), Response.json(failurePage)],
      [sync]: [new Response(null, { status: 409 })],
      "/api/v1/admin/catalog/runs?page=2&limit=25": [Response.json({ page: 2, limit: 25, total: 26, runs: [run] })],
    });
    await renderApp("de", "/admin");
    expect(await screen.findByText("Models: 11 of 100 missing (limit 10%).")).toBeDefined();
    fireEvent.click(screen.getByRole("button", { name: "Start import" }));
    expect(await screen.findByText("An import is already running or the database is busy.")).toBeDefined();
    fireEvent.click(await screen.findByRole("button", { name: "Next" }));
    expect(await screen.findByText("Applied v1.0.0")).toBeDefined();
    expect(screen.getByText("Page 2 of 2")).toBeDefined();
  });
});

describe("Personal vehicle views", () => {
  const car = { id: "fixture-car", manufacturerName: "Example", modelName: "Raven", nickname: "Test car", vehicleType: "Passenger Car", buildYear: 2020,
    plate: { id: "fixture-plate", countryCode: "DE", displayValue: "ZZ-FX 12", isPrimary: true, confirmedForToday: true } };
  test("shows garage cards, switches ownership filters, and keeps route while collapsing navigation", async () => {
    mockSignedIn("en", false, {
      "/api/v1/garage?current=true&page=1&limit=24": [Response.json({ page: 1, limit: 24, total: 1, vehicles: [{ ...car, current: true, periods: [{ id: "period", from: { year: 2020, month: 6 }, until: null, current: true, type: "Leasing", otherDescription: null }] }] })],
      "/api/v1/garage?current=false&page=1&limit=24": [Response.json({ page: 1, limit: 24, total: 0, vehicles: [] })],
    });
    await renderApp("en", "/garage");
    expect(await screen.findByRole("heading", { name: "Example Raven" })).toBeDefined();
    expect(screen.getByText("ZZ-FX 12")).toBeDefined();
    expect(screen.getByText(/June 2020/)).toBeDefined();
    fireEvent.click(screen.getByRole("button", { name: "Collapse sidebar" }));
    expect(screen.getByRole("button", { name: "Expand sidebar" })).toBeDefined();
    expect(window.location.pathname).toBe("/garage");
    fireEvent.click(screen.getByRole("button", { name: "Former" }));
    expect(await screen.findByText("No former vehicles in your garage.")).toBeDefined();
    expect(screen.queryByRole("heading", { name: "Example Raven" })).toBeNull();
    expect(within(screen.getByRole("navigation", { name: "Main navigation" })).queryByRole("link", { name: "Administration" })).toBeNull();
  });

  test("performs the debounced local global search using the POST body", async () => {
    mockSignedIn("en", false, { "/api/v1/search": [Response.json({ private: { page: 1, limit: 6, total: 1, vehicles: [car] }, catalog: { page: 1, limit: 6, total: 0, models: [] } })] });
    await renderApp("en");
    const search = screen.getByRole("searchbox", { name: "Global search" });
    fireEvent.change(search, { target: { value: "ZZ-FX 12" } });
    await act(async () => { await new Promise(resolve => setTimeout(resolve, 150)); });
    expect(fetchMock.mock.calls.some(([url]) => url === "/api/v1/search")).toBe(false);
    expect(await screen.findByRole("button", { name: /Example Raven/ })).toBeDefined();
    const request = fetchMock.mock.calls.find(([url]) => url === "/api/v1/search");
    expect(request?.[1]?.method).toBe("POST");
    expect(JSON.parse(request?.[1]?.body as string)).toMatchObject({ text: "ZZ-FX 12" });
    expect(new Headers(request?.[1]?.headers).get("X-CSRF-TOKEN")).toBe("fictional-request-token");
    expect(window.location.search).toBe("");
  });

  test("captures a manual vehicle and undated drive atomically with known zero distance", async () => {
    const route = `/api/v1/vehicles/${car.id}`;
    mockSignedIn("en", false, {
      "/api/v1/vehicles/capture": [Response.json({ vehicleId: car.id, drivingEventId: "fixture-event", ownershipPeriodId: null, warnings: [] }, { status: 201 })],
      [route]: [Response.json({ ...car, version: "fixture-version", notes: null })],
      [`${route}/driving-events?page=1&limit=25`]: [Response.json({ page: 1, limit: 25, total: 0, events: [] })],
      [`${route}/ownership-periods?page=1&limit=25`]: [Response.json({ page: 1, limit: 25, total: 0, periods: [] })],
      [`${route}/plate-assignments`]: [Response.json([])],
      [`${route}/technical-details`]: [new Response(null, { status: 404 })],
    });
    await renderApp("en", "/capture");
    fireEvent.change(screen.getByRole("textbox", { name: "Manufacturer" }), { target: { value: "Example" } });
    fireEvent.change(screen.getByRole("textbox", { name: "Model" }), { target: { value: "Raven" } });
    fireEvent.change(screen.getByRole("spinbutton", { name: "Date Year" }), { target: { value: "" } });
    fireEvent.change(screen.getByRole("spinbutton", { name: "Manual distance (km)" }), { target: { value: "0" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(window.location.pathname).toBe(`/vehicles/${car.id}`));
    const request = fetchMock.mock.calls.find(([url]) => url === "/api/v1/vehicles/capture");
    const body = JSON.parse(request?.[1]?.body as string);
    expect(body.newVehicle).toMatchObject({ manufacturerName: "Example", modelName: "Raven" });
    expect(body.driving).toMatchObject({ date: null, manualDistanceKm: 0 });
    expect(body.ownership).toBeNull();
  });
});

test("discards private cached data when the browser session changes account", async () => {
  const oldUser = { id: "old-fixture", displayName: "First", language: "en", theme: "System", isAdmin: false, today: "2026-12-18" };
  const newUser = { ...oldUser, id: "new-fixture", displayName: "Second" };
  let account = oldUser;
  let finishOldPage!: (response: Response) => void;
  const oldPage = new Promise<Response>(resolve => { finishOldPage = resolve; });
  fetchMock.mockImplementation(Object.assign(async (input: RequestInfo | URL, options?: RequestInit) => {
    const path = String(input);
    const expected = new Headers(options?.headers).get("X-CarTrack-User");
    if (path === "/api/v1/me") return expected && expected !== account.id ? Response.json({ code: "session_changed" }, { status: 401 }) : Response.json(account);
    if (path === "/auth/csrf") return Response.json({ requestToken: "fictional-token" });
    if (expected !== account.id) return Response.json({ code: "session_changed" }, { status: 401 });
    if (path === "/api/v1/vehicles?page=1&limit=24") return Response.json({ page: 1, limit: 24, total: account === oldUser ? 25 : 1,
      vehicles: [{ id: `${account.id}-car`, manufacturerName: account.displayName, modelName: "Private fixture" }] });
    if (path === "/api/v1/vehicles?page=2&limit=24") return oldPage;
    throw new Error("Unexpected request");
  }, { preconnect: globalThis.fetch.preconnect }));
  await renderApp("en", "/vehicles");
  expect(await screen.findByRole("heading", { name: "First Private fixture" })).toBeDefined();
  fireEvent.click(screen.getByRole("button", { name: "Next" }));
  await waitFor(() => expect(fetchMock.mock.calls.some(([path]) => path === "/api/v1/vehicles?page=2&limit=24")).toBe(true));
  account = newUser;
  await act(async () => window.dispatchEvent(new Event("focus")));
  expect(await screen.findByRole("heading", { name: "Second Private fixture" })).toBeDefined();
  await act(async () => finishOldPage(Response.json({ page: 2, limit: 24, total: 25,
    vehicles: [{ id: "old-late", manufacturerName: "First", modelName: "Late fixture" }] })));
  expect(screen.queryByRole("heading", { name: "First Private fixture" })).toBeNull();
  expect(screen.queryByRole("heading", { name: "First Late fixture" })).toBeNull();
});

test("hides cached private content before a browser history restore and waits for the current account", async () => {
  const first = { id: "first-fixture", displayName: "First", language: "en", theme: "System", isAdmin: false, today: "2026-12-19" };
  const second = { ...first, id: "second-fixture", displayName: "Second" };
  let account = first;
  let pendingSession: Promise<Response> | undefined;
  let completeSession!: (response: Response) => void;
  fetchMock.mockImplementation(Object.assign(async (input: RequestInfo | URL, options?: RequestInit) => {
    const path = String(input);
    if (path === "/api/v1/me") return pendingSession ?? Response.json(account);
    if (path === "/auth/csrf") return Response.json({ requestToken: "fictional-token" });
    if (new Headers(options?.headers).get("X-CarTrack-User") !== account.id) return new Response(null, { status: 401 });
    if (path === "/api/v1/vehicles?page=1&limit=24") return Response.json({ page: 1, limit: 24, total: 1,
      vehicles: [{ id: `${account.id}-car`, manufacturerName: account.displayName, modelName: "Private fixture" }] });
    throw new Error("Unexpected request");
  }, { preconnect: globalThis.fetch.preconnect }));
  await renderApp("en", "/vehicles");
  expect(await screen.findByRole("heading", { name: "First Private fixture" })).toBeDefined();
  const transition = (type: string) => Object.assign(new Event(type), { persisted: true });
  await act(async () => window.dispatchEvent(transition("pagehide")));
  expect(document.documentElement.style.visibility).toBe("hidden");
  account = second;
  pendingSession = new Promise(resolve => { completeSession = resolve; });
  await act(async () => window.dispatchEvent(transition("pageshow")));
  expect(document.documentElement.style.visibility).toBe("");
  expect(screen.queryByRole("heading", { name: "First Private fixture" })).toBeNull();
  expect(screen.queryByRole("heading", { name: "Second Private fixture" })).toBeNull();
  await act(async () => completeSession(Response.json(second)));
  expect(await screen.findByRole("heading", { name: "Second Private fixture" })).toBeDefined();
  expect(screen.queryByRole("heading", { name: "First Private fixture" })).toBeNull();
});

test("capture rechecks old navigation snapshots against the active account before displaying them", async () => {
  const route = "/api/v1/vehicles/foreign-fixture";
  mockSignedIn("en", false, { [route]: [new Response(null, { status: 404 })] });
  await renderApp("en", "/capture", { existingVehicle: { id: "foreign-fixture", manufacturerName: "First", modelName: "Private fixture", vin: "Fictional" } });
  expect(await screen.findByRole("alert")).toBeDefined();
  expect(screen.queryByText("First Private fixture")).toBeNull();
  expect(fetchMock.mock.calls.some(([path, options]) => path === route && new Headers(options?.headers).get("X-CarTrack-User") === "fixture")).toBe(true);
});

test("renders historical profile and foreign driver without exposing shared profile or drive mutations", async () => {
  const id = "fixture-historical", route = `/api/v1/vehicles/${id}`;
  mockSignedIn("en", false, {
    [route]: [Response.json({ id, manufacturerName: "Example", modelName: "Classic", isReadOnly: true, canDelete: false, warnings: [] })],
    [`${route}/technical-details`]: [Response.json({ profile: { powerKw: 70 }, version: "fixture-technical-version" })],
    [`${route}/plate-assignments`]: [Response.json([])],
    [`${route}/ownership-periods?page=1&limit=25`]: [Response.json({ page: 1, limit: 25, total: 0, periods: [] })],
    [`${route}/driving-events?page=1&limit=25`]: [Response.json({ page: 1, limit: 25, total: 1, events: [
      { id: "fixture-drive", canEdit: false, driver: { id: "other", displayName: "Example Driver" }, date: { year: 2020 }, distanceKm: 50, warnings: [] },
    ] })],
  });
  await renderApp("en", `/vehicles/${id}`);
  expect(await screen.findByText("Historical vehicle profile")).toBeDefined();
  expect(await screen.findByText("Driver: Example Driver")).toBeDefined();
  for (const name of ["Edit profile", "Edit technical details", "Add plate assignment", "Record vehicle reading", "Edit drive",
    "Propose another driver", "Add photos", "Find model images", "Move to recycle bin"]) {
    expect(screen.queryByRole("button", { name })).toBeNull();
  }
  fireEvent.click(screen.getByRole("button", { name: "Edit personal details" }));
  const personal = screen.getByRole("dialog", { name: "Edit personal details" });
  expect(within(personal).getByRole("textbox", { name: "Nickname" })).toBeDefined();
  expect(within(personal).getByRole("textbox", { name: "Notes" })).toBeDefined();
  expect(within(personal).queryByRole("textbox", { name: "Manufacturer" })).toBeNull();
  expect(within(personal).queryByRole("textbox", { name: "VIN" })).toBeNull();
});

test("edits vehicle and technical profiles independently using versioned requests and metric conversion", async () => {
  const id = "fixture-edit-car", route = `/api/v1/vehicles/${id}`;
  const base = { id, version: "profile-version", manufacturerName: "Example", modelName: "Raven", nickname: null, vehicleType: null, buildYear: null, modelYear: null,
    catalogModelId: null, catalogGenerationId: null, catalogFaceliftId: null, catalogModelYearId: null, generationName: null, faceliftName: null, seriesCode: null,
    firstRegistration: null, color: null, trim: null, vin: null, hsn: null, tsn: null, notes: null, warnings: [] };
  const updated = { ...base, color: "Blue", version: "profile-version-2" };
  const technical = { version: "technical-version", profile: { powerKw: 73.549875, energySources: [] } };
  mockSignedIn("en", false, {
    [route]: [Response.json(base), Response.json(updated), Response.json(updated), Response.json(updated)],
    [`${route}/driving-events?page=1&limit=25`]: [Response.json({ page: 1, limit: 25, total: 0, events: [] }), Response.json({ page: 1, limit: 25, total: 0, events: [] }), Response.json({ page: 1, limit: 25, total: 0, events: [] })],
    [`${route}/ownership-periods?page=1&limit=25`]: [Response.json({ page: 1, limit: 25, total: 0, periods: [] }), Response.json({ page: 1, limit: 25, total: 0, periods: [] }), Response.json({ page: 1, limit: 25, total: 0, periods: [] })],
    [`${route}/plate-assignments`]: [Response.json([]), Response.json([]), Response.json([])],
    [`${route}/technical-details`]: [new Response(null, { status: 404 }), new Response(null, { status: 404 }), Response.json(technical, { status: 201 }), Response.json(technical)],
  });
  await renderApp("en", `/vehicles/${id}`);
  fireEvent.click(await screen.findByRole("button", { name: "Edit profile" }));
  const profileDialog = screen.getByRole("dialog", { name: "Edit profile" });
  fireEvent.change(within(profileDialog).getByRole("textbox", { name: "Color" }), { target: { value: "Blue" } });
  fireEvent.click(within(profileDialog).getByRole("button", { name: "Save" }));
  expect(await screen.findByText("Blue")).toBeDefined();
  const profile = fetchMock.mock.calls.find(([url,options]) => url === route && options?.method === "PUT");
  expect(new Headers(profile?.[1]?.headers).get("If-Match")).toBe('"profile-version"');
  expect(JSON.parse(profile?.[1]?.body as string)).toMatchObject({ color: "Blue", firstRegistration: null });
  fireEvent.click(await screen.findByRole("button", { name: "Edit technical details" }));
  const techDialog = screen.getByRole("dialog", { name: "Edit technical details" });
  fireEvent.change(within(techDialog).getByRole("combobox", { name: "Power Unit" }), { target: { value: "alternate" } });
  fireEvent.change(within(techDialog).getByRole("spinbutton", { name: "Power" }), { target: { value: "100" } });
  fireEvent.click(within(techDialog).getByRole("button", { name: "Save" }));
  await waitFor(() => expect(fetchMock.mock.calls.some(([url,options]) => url === `${route}/technical-details` && options?.method === "POST")).toBe(true));
  const tech = fetchMock.mock.calls.find(([url,options]) => url === `${route}/technical-details` && options?.method === "POST");
  expect(JSON.parse(tech?.[1]?.body as string).powerKw).toBeCloseTo(73.549875);
  expect(JSON.parse(tech?.[1]?.body as string).energySources).toEqual([]);
});

test("ends a possession period and adds an odometer reading through the vehicle history", async () => {
  const id = "fixture-owned", route = `/api/v1/vehicles/${id}`, periodId = "fixture-ownership";
  const vehicle = { id, version: "fixture-version", manufacturerName: "Example", modelName: "Owned", notes: null, warnings: [] };
  const period = { id: periodId, version: "period-version", from: { year: 2020, month: 6 }, until: null, status: "Current", recordedStatus: "Current", type: "Leasing", otherDescription: null,
    mileageKm: null, readings: [], warnings: [], transitionFromPeriodId: null, transitionOn: null, hasReversedReadings: false };
  const ended = { ...period, status: "Ended", recordedStatus: "Ended", version: "period-version-2" };
  const withReading = { ...ended, readings: [{ id: "fixture-reading", version: "reading-version", kind: "Return", kilometers: 12000, date: null }] };
  const page = (row: unknown) => Response.json({ page: 1, limit: 25, total: 1, periods: [row] });
  mockSignedIn("en", false, {
    [route]: [Response.json(vehicle), Response.json(vehicle), Response.json(vehicle)],
    [`${route}/ownership-periods?page=1&limit=25`]: [page(period), page(ended), page(withReading)],
    [`${route}/ownership-periods/${periodId}`]: [Response.json(ended)],
    [`${route}/ownership-periods/${periodId}/odometer-readings`]: [Response.json({ reading: withReading.readings[0], mileageKm: null, hasReversedReadings: false }, { status: 201 })],
    [`${route}/driving-events?page=1&limit=25`]: [Response.json({ page: 1, limit: 25, total: 0, events: [] }), Response.json({ page: 1, limit: 25, total: 0, events: [] }), Response.json({ page: 1, limit: 25, total: 0, events: [] })],
    [`${route}/plate-assignments`]: [Response.json([]), Response.json([]), Response.json([])],
    [`${route}/technical-details`]: [new Response(null, { status: 404 }), new Response(null, { status: 404 }), new Response(null, { status: 404 })],
  });
  await renderApp("en", `/vehicles/${id}`);
  fireEvent.click(await screen.findByRole("button", { name: "Edit ownership" }));
  const editor = screen.getByRole("dialog", { name: "Edit ownership" });
  fireEvent.change(within(editor).getByRole("combobox", { name: "Ownership status" }), { target: { value: "Ended" } });
  fireEvent.click(within(editor).getByRole("button", { name: "Save" }));
  expect(await screen.findByText("Ended", { selector: "span" })).toBeDefined();
  const write = fetchMock.mock.calls.find(([url,options]) => url === `${route}/ownership-periods/${periodId}` && options?.method === "PUT");
  expect(new Headers(write?.[1]?.headers).get("If-Match")).toBe('"period-version"');
  expect(JSON.parse(write?.[1]?.body as string)).toMatchObject({ status: "Ended", from: { year: 2020, month: 6 }, until: null });
  fireEvent.click(screen.getByRole("button", { name: "Add odometer reading" }));
  const reading = screen.getByRole("dialog", { name: "Add odometer reading" });
  fireEvent.change(within(reading).getByRole("spinbutton", { name: "Odometer (km)" }), { target: { value: "12000" } });
  fireEvent.change(within(reading).getByRole("combobox", { name: "Reading kind" }), { target: { value: "Return" } });
  fireEvent.click(within(reading).getByRole("button", { name: "Save" }));
  await waitFor(() => expect(fetchMock.mock.calls.some(([url,options]) => url === `${route}/ownership-periods/${periodId}/odometer-readings` && options?.method === "POST")).toBe(true));
  const request = fetchMock.mock.calls.find(([url,options]) => url === `${route}/ownership-periods/${periodId}/odometer-readings` && options?.method === "POST");
  expect(JSON.parse(request?.[1]?.body as string)).toEqual({ kilometers: 12000, kind: "Return", date: null });
});

test("corrects two restoration conflicts together and preserves the original operation until success", async () => {
  const id = "fixture-deleted", assignmentId = "fixture-assignment", route = `/api/v1/recycle-bin/${id}/Vehicle/${id}`;
  const entry = { vehicleId: id, id, kind: "Vehicle", version: "fixture-version", operationId: "fixture-operation", deletedAt: "2026-12-10T00:00:00Z", expiresAt: "2027-01-09T00:00:00Z", manufacturerName: "Example", modelName: "Raven", nickname: null, date: null, blockedByKind: null, blockedById: null,
    counts: { vehicles: 1, drivingEvents: 1, plateAssignments: 1 } };
  const conflict = { code: "restore_conflict", conflicts: [{ kind: "Vehicle", id, code: "duplicate_vin", conflictingId: "fixture-other" }, { kind: "PlateAssignment", id: assignmentId, code: "plate_interval_overlap", conflictingId: "fixture-other-plate" }] };
  mockSignedIn("en", false, {
    "/api/v1/recycle-bin?page=1&limit=25": [Response.json({ page: 1, limit: 25, total: 1, entries: [entry] }), Response.json({ page: 1, limit: 25, total: 0, entries: [] })],
    [route]: [Response.json({ version: entry.version, blockedById: null, records: [{ id, kind: "Vehicle", parentId: null, profile: { vin: "FIKTIV42" } }, { id: assignmentId, kind: "PlateAssignment", parentId: id, profile: { plate: { id: "fixture-plate", countryCode: "DE", displayValue: "ZZ-FX 12" }, validFrom: { year: 2020, month: 1, day: 1 }, validUntil: null, isPrimary: true } }] }, { headers: { ETag: '"fixture-version"' } })],
    [`${route}/restore`]: [Response.json(conflict, { status: 409 }), Response.json({ restored: true, warnings: [] })],
  });
  await renderApp("en", "/recycle-bin");
  fireEvent.click(await screen.findByRole("button", { name: "Restore" }));
  const dialog = screen.getByRole("dialog", { name: "Restore" });
  await waitFor(() => expect((within(dialog).getByRole("button", { name: "Restore" }) as HTMLButtonElement).disabled).toBe(false));
  fireEvent.click(within(dialog).getByRole("button", { name: "Restore" }));
  const vin = await within(dialog).findByRole("textbox", { name: "VIN" });
  expect(within(dialog).getByText("The plate is assigned to another vehicle within this period.")).toBeDefined();
  fireEvent.change(vin, { target: { value: "" } });
  fireEvent.change(within(dialog).getByRole("textbox", { name: "License plate" }), { target: { value: "ZZ-FX 13" } });
  fireEvent.click(within(dialog).getByRole("button", { name: "Restore" }));
  expect(await screen.findByText("Your recycle bin is empty.")).toBeDefined();
  const writes = fetchMock.mock.calls.filter(([url]) => url === `${route}/restore`);
  expect(writes).toHaveLength(2);
  expect(new Headers(writes[1]?.[1]?.headers).get("If-Match")).toBe('"fixture-version"');
  expect(JSON.parse(writes[1]?.[1]?.body as string)).toMatchObject({ vin: { vin: null }, assignments: [{ id: assignmentId, value: { plate: { countryCode: "DE", displayValue: "ZZ-FX 13" }, validFrom: { year: 2020, month: 1, day: 1 }, isPrimary: true } }] });
});

test("uploads private images as raw bytes and imports only the explicitly selected Wikimedia candidate", async () => {
  const id = "fixture-image-car", route = `/api/v1/vehicles/${id}`, images = route + "/images";
  const vehicle = { id, manufacturerName: "Example", modelName: "Raven", catalogModelId: "catalog-fixture", version: "fixture-version" };
  const upload = { id: "own-image", vehicleId: id, version: "own-version", source: "Upload", isPrimary: false, width: 1200, height: 600 };
  const attribution = { title: "File:Fixture.webp", sourceUrl: "https://commons.wikimedia.org/wiki/File:Fixture.webp", author: "Fictional artist", licenseName: "CC BY-SA 4.0", licenseUrl: "https://creativecommons.org/licenses/by-sa/4.0/", credit: "Own work", changes: "Converted to WebP." };
  const publicImage = { ...upload, ...attribution, sourceTitle: attribution.title, id: "public-image", source: "Wikimedia", version: "public-version" };
  let saved: (typeof upload | typeof publicImage)[] = [];
  let mainImageId: string | null = null;
  fetchMock.mockImplementation(Object.assign(async (input: RequestInfo | URL, options?: RequestInit) => {
    const path = String(input), method = options?.method ?? "GET";
    if (path === "/api/v1/me") return Response.json({ id: "fixture", displayName: "Example", language: "en", theme: "System", isAdmin: false });
    if (path === "/auth/csrf") return Response.json({ requestToken: "fixture-csrf" });
    if (path === route) return Response.json(vehicle);
    if (path === route + "/technical-details") return new Response(null, { status: 404 });
    if (path === route + "/odometer") return Response.json({ kilometers: null, ambiguous: false, readings: [] });
    if (path === route + "/owners") return Response.json({ owners: [], isCurrentOwner: false });
    if (path === route + "/plate-assignments") return Response.json([]);
    if (path.startsWith(route + "/driving-events")) return Response.json({ page: 1, limit: 25, total: 0, events: [] });
    if (path.startsWith(route + "/ownership-periods")) return Response.json({ page: 1, limit: 25, total: 0, periods: [] });
    if (path === images) return Response.json({ enabled: true, maxUploadBytes: 20_000_000, maxImages: 20, mainImageId, images: saved });
    if (path === images + "/upload") { saved = [upload]; mainImageId = upload.id; return Response.json(upload, { status: 201 }); }
    if (path === images + "/wikimedia/search") return Response.json([{ token: "candidate-fixture", attribution, previewDataUrl: null }]);
    if (path === images + "/wikimedia/import") { saved = [upload, publicImage]; return Response.json(publicImage, { status: 201 }); }
    if (path === images + "/public-image/primary" && method === "PUT") { mainImageId = publicImage.id; saved = [upload, { ...publicImage, isPrimary: true }]; return Response.json(saved[1]); }
    if (path === images + "/public-image" && method === "DELETE") { mainImageId = upload.id; saved = [upload]; return new Response(null, { status: 204 }); }
    // The component also works with a missing rendition. Real WebP bytes are verified by the container test.
    if (path.includes("/content")) return new Response(null, { status: 404 });
    throw new Error(`Unexpected request: ${path}`);
  }, { preconnect: globalThis.fetch.preconnect }));
  await renderApp("en", `/vehicles/${id}`);
  const fileInput = await screen.findByLabelText("Add photos", { selector: "input" });
  const file = new File([new Uint8Array([1, 2, 3])], "fictional.jpg", { type: "image/jpeg" });
  fireEvent.change(fileInput, { target: { files: [file] } });
  expect(await screen.findByText("Your photo")).toBeDefined();
  const uploadRequest = fetchMock.mock.calls.find(([url]) => url === images + "/upload");
  expect(uploadRequest?.[1]?.body).toBe(file);
  expect(new Headers(uploadRequest?.[1]?.headers).get("Content-Type")).toBe("application/octet-stream");
  expect(new Headers(uploadRequest?.[1]?.headers).get("X-CSRF-TOKEN")).toBe("fixture-csrf");
  const searchImages = screen.getByRole("button", { name: "Find model images" }) as HTMLButtonElement;
  await waitFor(() => expect(searchImages.disabled).toBe(false));
  fireEvent.click(searchImages);
  const dialog = await screen.findByRole("dialog", { name: "Find model images" });
  expect(await within(dialog).findByText("Fictional artist", { exact: false })).toBeDefined();
  expect(fetchMock.mock.calls.some(([url]) => url === images + "/wikimedia/import")).toBe(false);
  fireEvent.click(within(dialog).getByRole("button", { name: "Select image" }));
  await waitFor(() => expect(screen.queryByRole("dialog", { name: "Find model images" })).toBeNull());
  const importRequest = fetchMock.mock.calls.find(([url]) => url === images + "/wikimedia/import");
  expect(JSON.parse(importRequest?.[1]?.body as string)).toEqual({ token: "candidate-fixture" });
  fireEvent.click(await screen.findByRole("button", { name: "File:Fixture.webp" }));
  expect(await screen.findByRole("link", { name: "CC BY-SA 4.0" })).toBeDefined();
  fireEvent.click(screen.getByRole("button", { name: "Set as main image" }));
  expect(await screen.findByRole("button", { name: "Reset main image" })).toBeDefined();
  fireEvent.click(screen.getByRole("button", { name: "Delete image" }));
  const deletion = await screen.findByRole("dialog", { name: "Delete image" });
  fireEvent.click(within(deletion).getByRole("button", { name: "Delete image" }));
  await waitFor(() => expect(screen.queryByRole("dialog", { name: "Delete image" })).toBeNull());
  expect(await screen.findByText("Your photo")).toBeDefined();
});

test("provides German and English messages for private API errors and stale versions", async () => {
  const de = (await import("../src/locales/de/app.json")).default.errors;
  const en = (await import("../src/locales/en/app.json")).default.errors;
  expect(Object.keys(de).sort()).toEqual(Object.keys(en).sort());
  for (const code of ["invalid_catalog_reference", "future_vehicle_date", "csrf_invalid", "invalid_vehicle_lookup",
    "plate_assignment_version_conflict", "recycle_version_required", "invalid_restore_correction", "technical_details_already_exist"] as const) {
    expect(de[code]).toBeTruthy();
    expect(en[code]).toBeTruthy();
    expect(de[code]).not.toBe(en[code]);
  }
});
