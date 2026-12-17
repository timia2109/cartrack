import { useEffect } from "react";
import { useTranslation } from "react-i18next";

export function App() {
  const { t, i18n } = useTranslation("common");
  const language = i18n.resolvedLanguage ?? "en";

  useEffect(() => {
    document.documentElement.lang = language;
  }, [language]);

  return (
    <div className="min-h-screen bg-base-200 text-base-content font-sans">
      <header className="navbar border-b border-base-300 bg-base-100 px-4 sm:px-8">
        <div className="flex-1 gap-2 text-xl font-bold tracking-tight">
          <span className="inline-block h-5 w-1.5 rounded-full bg-primary" aria-hidden="true" />
          CarTrack
        </div>
        <label className="flex items-center gap-3 text-sm font-medium">
          <span className="sr-only sm:not-sr-only">{t("language")}</span>
          <select
            className="select select-bordered w-auto"
            value={language}
            onChange={(event) => void i18n.changeLanguage(event.target.value)}
          >
            <option value="de" lang="de">Deutsch</option>
            <option value="en" lang="en">English</option>
          </select>
        </label>
      </header>
      <main className="mx-auto max-w-3xl px-4 py-16 sm:px-8">
        <section className="card border border-base-300 bg-base-100 shadow-sm">
          <div className="card-body gap-3 p-6 sm:p-10">
            <h1 className="text-3xl font-semibold tracking-tight sm:text-4xl">{t("title")}</h1>
            <p className="text-base-content/75">{t("setup")}</p>
          </div>
        </section>
      </main>
    </div>
  );
}
