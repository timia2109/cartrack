import { createInstance } from "i18next";
import { initReactI18next } from "react-i18next";
import de from "./locales/de/common.json";
import en from "./locales/en/common.json";
import deApp from "./locales/de/app.json";
import enApp from "./locales/en/app.json";

export type AppLanguage = "de" | "en";

export function resolveLanguage(preferences: readonly string[]): AppLanguage {
  for (const preference of preferences) {
    const language = preference.toLowerCase().split("-")[0];
    if (language === "de" || language === "en") {
      return language;
    }
  }

  return "en";
}

export async function initializeI18n(language: AppLanguage) {
  const instance = createInstance();
  await instance.use(initReactI18next).init({
    lng: language,
    fallbackLng: "en",
    supportedLngs: ["de", "en"],
    defaultNS: "common",
    ns: ["common", "app"],
    resources: {
      de: { common: de, app: deApp },
      en: { common: en, app: enApp },
    },
    interpolation: { escapeValue: false },
  });
  return instance;
}
