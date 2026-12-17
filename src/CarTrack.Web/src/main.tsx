import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { I18nextProvider } from "react-i18next";
import { App } from "./App";
import { initializeI18n, resolveLanguage } from "./i18n";

const rootElement = document.getElementById("root");
if (!rootElement) {
  throw new Error("The application root is missing.");
}

const i18n = await initializeI18n(resolveLanguage(navigator.languages));

createRoot(rootElement).render(
  <StrictMode>
    <I18nextProvider i18n={i18n}>
      <App />
    </I18nextProvider>
  </StrictMode>,
);
