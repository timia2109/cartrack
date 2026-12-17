import { afterEach, beforeEach, describe, expect, spyOn, test } from "bun:test";
import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { I18nextProvider } from "react-i18next";
import { App } from "../src/App";
import { initializeI18n, resolveLanguage } from "../src/i18n";

let fetchMock: ReturnType<typeof spyOn<typeof globalThis, "fetch">>;
beforeEach(() => { fetchMock = spyOn(globalThis, "fetch"); });
afterEach(() => fetchMock.mockRestore());

async function renderApp(language: "de" | "en" = "de") {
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

describe("Session UI", () => {
  test("offers browser navigation to Keycloak when signed out", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 401 }));
    await renderApp();
    const login = await screen.findByRole("link", { name: "Anmelden" });
    expect(login.getAttribute("href")).toBe("/auth/login");
  });

  test("uses the personal language and submits a CSRF-protected logout form", async () => {
    fetchMock.mockResolvedValueOnce(Response.json({ id: "fixture", displayName: "Example", language: "en", isAdmin: false }));
    fetchMock.mockResolvedValueOnce(Response.json({ requestToken: "fictional-request-token" }));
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
    fetchMock.mockResolvedValueOnce(Response.json({ id: "fixture", displayName: "Example", language: "de", isAdmin: false }));
    fetchMock.mockResolvedValueOnce(Response.json({ requestToken: "fictional-request-token" }));
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }));
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }));
    await renderApp();

    fireEvent.change(screen.getByRole("combobox", { name: "Sprache" }), { target: { value: "en" } });
    await waitFor(() => {
      expect(document.documentElement.lang).toBe("en");
      expect((screen.getByRole("combobox", { name: "Language" }) as HTMLSelectElement).disabled).toBe(false);
    });
    expect(fetchMock.mock.calls).toHaveLength(3);
    const [url, request] = fetchMock.mock.calls[2]!;
    expect(url).toBe("/api/v1/me/preferences");
    expect(request?.method).toBe("PATCH");
    expect(new Headers(request?.headers).get("X-CSRF-TOKEN")).toBe("fictional-request-token");
    expect(JSON.parse(request?.body as string)).toEqual({ language: "en" });

    fireEvent.change(screen.getByRole("combobox", { name: "Language" }), { target: { value: "auto" } });
    await waitFor(() => expect(document.documentElement.lang).toBe(resolveLanguage(navigator.languages)));
    await waitFor(() => expect((screen.getByRole("combobox") as HTMLSelectElement).value).toBe("auto"));
    expect(fetchMock.mock.calls).toHaveLength(4);
    expect(JSON.parse(fetchMock.mock.calls[3]![1]?.body as string)).toEqual({ language: null });
  });

  test("a failed preference change preserves the current language", async () => {
    fetchMock.mockResolvedValueOnce(Response.json({ id: "fixture", displayName: "Example", language: "de", isAdmin: false }));
    fetchMock.mockResolvedValueOnce(Response.json({ requestToken: "fictional-request-token" }));
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 400 }));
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

describe("Admin status", () => {
  function mockAdminSession(language: "de" | "en" = "de", isAdmin = true) {
    fetchMock.mockResolvedValueOnce(Response.json({ id: "fixture", displayName: "Example", language, isAdmin }));
    fetchMock.mockResolvedValueOnce(Response.json({ requestToken: "fictional-request-token" }));
  }

  test("displays localized build and database status to administrators", async () => {
    mockAdminSession();
    const commit = "0123456789abcdef0123456789abcdef01234567";
    fetchMock.mockResolvedValueOnce(Response.json({ version: "0.2.3", commit, databaseStatus: "Healthy" }));
    await renderApp();
    expect(await screen.findByRole("heading", { name: "Systemstatus" })).toBeDefined();
    expect(await screen.findByText("0.2.3")).toBeDefined();
    expect(screen.getByText(commit)).toBeDefined();
    expect(screen.getByText("Bereit")).toBeDefined();
    expect(fetchMock.mock.calls[2]![0]).toBe("/api/v1/admin/status");
    expect(fetchMock.mock.calls[2]![1]?.cache).toBe("no-store");
  });

  test("does not request admin status for ordinary users", async () => {
    mockAdminSession("de", false);
    await renderApp();
    await waitFor(() => expect((screen.getByRole("button", { name: "Abmelden" }) as HTMLButtonElement).disabled).toBe(false));
    expect(screen.queryByRole("heading", { name: "Systemstatus" })).toBeNull();
    expect(fetchMock.mock.calls).toHaveLength(2);
  });

  test("retries temporary errors and refreshes the build and readiness status", async () => {
    mockAdminSession("en");
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 503 }));
    fetchMock.mockResolvedValueOnce(Response.json({ version: "0.1.0", commit: null, databaseStatus: "Unhealthy" }));
    fetchMock.mockResolvedValueOnce(Response.json({ version: "0.1.0", commit: null, databaseStatus: "Healthy" }));
    await renderApp();
    expect(await screen.findByText("System status is currently unavailable.")).toBeDefined();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(await screen.findByText("Not ready")).toBeDefined();
    expect(screen.getByText("Unknown")).toBeDefined();
    fireEvent.click(screen.getByRole("button", { name: "Refresh" }));
    expect(await screen.findByText("Ready")).toBeDefined();
  });

  test("removes a previously visible status when the server withdraws admin access", async () => {
    mockAdminSession();
    fetchMock.mockResolvedValueOnce(Response.json({ version: "0.1.0", commit: null, databaseStatus: "Healthy" }));
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 403 }));
    await renderApp();
    expect(await screen.findByText("Bereit")).toBeDefined();
    fireEvent.click(screen.getByRole("button", { name: "Aktualisieren" }));
    await waitFor(() => expect(screen.queryByRole("heading", { name: "Systemstatus" })).toBeNull());
    expect(screen.queryByText("0.1.0")).toBeNull();
  });
});
