import { describe, expect, test } from "bun:test";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { I18nextProvider } from "react-i18next";
import { App } from "../src/App";
import { initializeI18n, resolveLanguage } from "../src/i18n";

describe("Language selection", () => {
  test("uses a supported browser language and falls back to English", () => {
    expect(resolveLanguage(["de-DE"])).toBe("de");
    expect(resolveLanguage(["en-GB"])).toBe("en");
    expect(resolveLanguage(["fr-FR", "de-AT"])).toBe("de");
    expect(resolveLanguage(["fr-FR"])).toBe("en");
    expect(resolveLanguage([])).toBe("en");
  });

  test("renders German and switches the application to English", async () => {
    const i18n = await initializeI18n("de");
    render(
      <I18nextProvider i18n={i18n}>
        <App />
      </I18nextProvider>,
    );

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
