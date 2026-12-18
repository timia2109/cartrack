import { useCallback, useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { AdminStatusPanel } from "./AdminStatusPanel";
import { CatalogStatusPanel } from "./CatalogStatusPanel";
import { CatalogImportPanel } from "./CatalogImportPanel";
import { CatalogTypePreferencesPanel } from "./CatalogTypePreferencesPanel";
import { CatalogSearchPanel } from "./CatalogSearchPanel";
import { resolveLanguage, type AppLanguage } from "./i18n";

type UserTheme = "System" | "Light" | "Dark";
type CurrentUser = { id: string; displayName: string | null; language: "de" | "en" | null; theme: UserTheme; isAdmin: boolean };

type SessionState =
  | { status: "loading" | "anonymous" | "unavailable" }
  | { status: "authenticated"; user: CurrentUser };

export function App() {
  const { t, i18n } = useTranslation("common");
  const i18nRef = useRef(i18n);
  i18nRef.current = i18n;
  const language = i18n.resolvedLanguage ?? "en";
  const [session, setSession] = useState<SessionState>({ status: "loading" });
  const [csrfToken, setCsrfToken] = useState<string>();
  const [csrfError, setCsrfError] = useState(false);
  const [savingLanguage, setSavingLanguage] = useState(false);
  const [languageSaveError, setLanguageSaveError] = useState(false);
  const [savingTheme, setSavingTheme] = useState(false);
  const [themeSaveError, setThemeSaveError] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const [catalogRefresh, setCatalogRefresh] = useState(0);
  const refreshCatalog = useCallback(() => setCatalogRefresh((value) => value + 1), []);
  const [typeRefresh, setTypeRefresh] = useState(0);
  const refreshTypes = useCallback(() => setTypeRefresh((value) => value + 1), []);

  useEffect(() => {
    document.documentElement.lang = language;
  }, [language]);

  const theme = session.status === "authenticated" ? session.user.theme : "System";
  useEffect(() => {
    if (theme === "Light" || theme === "Dark") document.documentElement.dataset.theme = theme.toLowerCase();
    else delete document.documentElement.dataset.theme;
    return () => { delete document.documentElement.dataset.theme; };
  }, [theme]);

  useEffect(() => {
    const controller = new AbortController();
    const signal = controller.signal;
    setSession({ status: "loading" });
    setCsrfToken(undefined);
    setCsrfError(false);
    setLanguageSaveError(false);
    setThemeSaveError(false);

    async function loadSession() {
      try {
        const response = await fetch("/api/v1/me", { signal, cache: "no-store" });
        if (signal.aborted) return;
        if (response.status === 401) {
          setSession({ status: "anonymous" });
          return;
        }
        if (!response.ok) throw new Error("Session unavailable");
        const user: CurrentUser = await response.json();
        if (signal.aborted) return;
        void i18nRef.current.changeLanguage(user.language ?? resolveLanguage(navigator.languages));
        setSession({ status: "authenticated", user });

        try {
          const csrf = await fetch("/auth/csrf", { signal, cache: "no-store" });
          if (!csrf.ok) throw new Error("CSRF token unavailable");
          const data: { requestToken: string } = await csrf.json();
          if (!signal.aborted) setCsrfToken(data.requestToken);
        } catch {
          if (!signal.aborted) setCsrfError(true);
        }
      } catch {
        if (!signal.aborted) setSession({ status: "unavailable" });
      }
    }

    void loadSession();
    return () => controller.abort();
  }, [attempt]);

  async function changeLanguagePreference(selected: AppLanguage | "auto") {
    const preference = selected === "auto" ? null : selected;
    const displayLanguage = preference ?? resolveLanguage(navigator.languages);
    if (session.status !== "authenticated") {
      await i18n.changeLanguage(displayLanguage);
      return;
    }
    if (!csrfToken || savingLanguage) return;

    setSavingLanguage(true);
    setLanguageSaveError(false);
    try {
      const response = await fetch("/api/v1/me/preferences", {
        method: "PATCH",
        headers: { "Content-Type": "application/json", "X-CSRF-TOKEN": csrfToken },
        body: JSON.stringify({ language: preference }),
      });
      if (response.status === 401) {
        setSession({ status: "anonymous" });
        setCsrfToken(undefined);
        return;
      }
      if (!response.ok) throw new Error("Could not save language preference");

      setSession((current) => current.status === "authenticated" && current.user.id === session.user.id
        ? { status: "authenticated", user: { ...current.user, language: preference } } : current);
      await i18n.changeLanguage(displayLanguage);
    } catch {
      setLanguageSaveError(true);
    } finally {
      setSavingLanguage(false);
    }
  }

  async function changeThemePreference(selected: UserTheme) {
    if (session.status !== "authenticated" || !csrfToken || savingTheme) return;
    setSavingTheme(true);
    setThemeSaveError(false);
    try {
      const response = await fetch("/api/v1/me/preferences/theme", {
        method: "PATCH",
        headers: { "Content-Type": "application/json", "X-CSRF-TOKEN": csrfToken },
        body: JSON.stringify({ theme: selected }),
      });
      if (response.status === 401) {
        setSession({ status: "anonymous" });
        setCsrfToken(undefined);
        return;
      }
      if (!response.ok) throw new Error("Could not save theme preference");
      setSession((current) => current.status === "authenticated" && current.user.id === session.user.id
        ? { status: "authenticated", user: { ...current.user, theme: selected } } : current);
    } catch {
      setThemeSaveError(true);
    } finally {
      setSavingTheme(false);
    }
  }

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
            value={session.status === "authenticated" ? session.user.language ?? "auto" : language}
            disabled={session.status === "authenticated" && (!csrfToken || savingLanguage)}
            onChange={(event) => void changeLanguagePreference(event.target.value as AppLanguage | "auto")}
          >
            {session.status === "authenticated" && <option value="auto">{t("browserLanguage")}</option>}
            <option value="de" lang="de">Deutsch</option>
            <option value="en" lang="en">English</option>
          </select>
        </label>
        {session.status === "authenticated" && (
          <form action="/auth/logout" method="post" className="ml-3">
            <input type="hidden" name="__RequestVerificationToken" value={csrfToken ?? ""} />
            <button type="submit" className="btn btn-ghost" disabled={!csrfToken}>{t("logout")}</button>
          </form>
        )}
      </header>
      <main className="mx-auto max-w-3xl px-4 py-16 sm:px-8">
        <section className="card border border-base-300 bg-base-100 shadow-sm">
          <div className="card-body gap-3 p-6 sm:p-10">
            <h1 className="text-3xl font-semibold tracking-tight sm:text-4xl">{t("title")}</h1>
            {session.status === "loading" && <p role="status">{t("loadingSession")}</p>}
            {session.status === "anonymous" && (
              <>
                <p className="text-base-content/75">{t("loginDescription")}</p>
                <div className="card-actions mt-3">
                  <a className="btn btn-primary" href="/auth/login">{t("login")}</a>
                </div>
              </>
            )}
            {session.status === "authenticated" && (
              <>
                {session.user.displayName && <p>{t("signedInAs", { name: session.user.displayName })}</p>}
                <p className="text-base-content/75">{t("setup")}</p>
                {csrfError && <p role="alert">{t("logoutUnavailable")}</p>}
                {languageSaveError && <p role="alert">{t("languageSaveFailed")}</p>}
                <label className="flex flex-wrap items-center gap-3 text-sm font-medium">
                  <span>{t("theme.label")}</span>
                  <select className="select select-bordered w-auto" value={theme} disabled={!csrfToken || savingTheme}
                    onChange={(event) => void changeThemePreference(event.target.value as UserTheme)}>
                    <option value="System">{t("theme.System")}</option>
                    <option value="Light">{t("theme.Light")}</option>
                    <option value="Dark">{t("theme.Dark")}</option>
                  </select>
                </label>
                {themeSaveError && <p role="alert">{t("theme.saveFailed")}</p>}
              </>
            )}
            {(session.status === "unavailable" || csrfError) && (
              <div>
                {session.status === "unavailable" && <p role="alert">{t("sessionUnavailable")}</p>}
                <button className="btn btn-outline mt-3" onClick={() => setAttempt((value) => value + 1)}>{t("retry")}</button>
              </div>
            )}
          </div>
        </section>
        {session.status === "authenticated" && (
          <>
            <CatalogStatusPanel key={`catalog-${session.user.id}`} refreshKey={catalogRefresh} />
            <CatalogSearchPanel key={`search-${session.user.id}`} refreshKey={catalogRefresh + typeRefresh} />
            <CatalogTypePreferencesPanel key={`types-${session.user.id}`} csrfToken={csrfToken} refreshKey={catalogRefresh} onChanged={refreshTypes} />
          </>
        )}
        {session.status === "authenticated" && session.user.isAdmin && (
          <>
            <AdminStatusPanel key={`admin-${session.user.id}`} />
            <CatalogImportPanel key={`import-${session.user.id}`} csrfToken={csrfToken} onCatalogChanged={refreshCatalog} />
          </>
        )}
      </main>
      <footer className="mx-auto max-w-3xl px-4 pb-8 text-sm text-base-content/75 sm:px-8">
        <p>
          {t("catalogAttribution.source")} {" "}
          <a className="link" href="https://github.com/MeterApp/vehicle-db" rel="noreferrer">{t("catalogAttribution.author")}</a>
          {" · "}
          <a className="link" href="https://creativecommons.org/licenses/by/4.0/" rel="noreferrer">CC BY 4.0</a>
          {" · "}
          <a className="link" href="https://github.com/MeterApp/vehicle-db/blob/v2.155.0/DATA-LICENSE.md" rel="noreferrer">
            {t("catalogAttribution.originalSources", { version: "2.155.0" })}
          </a>
        </p>
        <p className="mt-1">{t("catalogAttribution.localProcessing")}</p>
      </footer>
    </div>
  );
}
