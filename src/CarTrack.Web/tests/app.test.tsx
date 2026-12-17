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

  test("distinguishes a temporary authentication outage and allows retry", async () => {
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 503 }));
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 401 }));
    await renderApp();
    expect(await screen.findByRole("alert")).toBeDefined();
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Erneut versuchen" })));
    expect(await screen.findByRole("link", { name: "Anmelden" })).toBeDefined();
  });
});
