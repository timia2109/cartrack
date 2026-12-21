import { useCallback, useEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { useTranslation } from "react-i18next";
import { AuthenticatedApp } from "./AuthenticatedApp";
import { type CurrentUser, type UserTheme } from "./api";
import { resolveLanguage, type AppLanguage } from "./i18n";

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
  const activeUserId = session.status === "authenticated" ? session.user.id : undefined;
  const activeIdRef = useRef(activeUserId);
  activeIdRef.current = activeUserId;
  const expireSession = useCallback(() => {
    if (activeIdRef.current === activeUserId) setAttempt(value => value + 1);
  }, [activeUserId]);
  const updateCountry = useCallback((countryCode: string | null) => {
    setSession(current => current.status === "authenticated" && current.user.id === activeUserId ?
      { status: "authenticated", user: { ...current.user, defaultPlateCountryCode: countryCode } } : current);
  }, [activeUserId]);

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
    setSavingLanguage(false);
    setSavingTheme(false);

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

  useEffect(() => {
    // A cached document can retain the complete private React tree. Cover it before
    // freezing and discard its session state before revealing a restored document.
    function hideCachedPage(event: PageTransitionEvent) {
      if (event.persisted) document.documentElement.style.visibility = "hidden";
    }
    function restoreCachedPage(event: PageTransitionEvent) {
      if (!event.persisted) return;
      flushSync(() => {
        setSession({ status: "loading" });
        setCsrfToken(undefined);
        setAttempt(value => value + 1);
      });
      document.documentElement.style.removeProperty("visibility");
    }
    window.addEventListener("pagehide", hideCachedPage);
    window.addEventListener("pageshow", restoreCachedPage);
    return () => {
      window.removeEventListener("pagehide", hideCachedPage);
      window.removeEventListener("pageshow", restoreCachedPage);
    };
  }, []);

  useEffect(() => {
    if (!activeUserId) return;
    let controller: AbortController | undefined;
    async function checkAccount() {
      controller?.abort();
      controller = new AbortController();
      const signal = controller.signal;
      try {
        const response = await fetch("/api/v1/me", { signal, cache: "no-store", headers: { "X-CarTrack-User": activeUserId! } });
        if (signal.aborted || activeIdRef.current !== activeUserId) return;
        if (response.status === 401) { expireSession(); return; }
        if (!response.ok) return;
        const user = await response.json() as CurrentUser;
        if (signal.aborted || activeIdRef.current !== activeUserId) return;
        if (user.id !== activeUserId) { expireSession(); return; }
        setSession(current => current.status === "authenticated" && current.user.id === user.id ?
          { status: "authenticated", user: { ...current.user, isAdmin: user.isAdmin, today: user.today } } : current);
      } catch { /* The existing UI remains usable while a transient availability check fails. */ }
    }
    window.addEventListener("focus", checkAccount);
    return () => { controller?.abort(); window.removeEventListener("focus", checkAccount); };
  }, [activeUserId, expireSession]);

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
        headers: { "Content-Type": "application/json", "X-CSRF-TOKEN": csrfToken, "X-CarTrack-User": session.user.id },
        body: JSON.stringify({ language: preference }),
      });
      if (activeIdRef.current !== session.user.id) return;
      if (response.status === 401) {
        expireSession();
        return;
      }
      if (!response.ok) throw new Error("Could not save language preference");

      setSession((current) => current.status === "authenticated" && current.user.id === session.user.id
        ? { status: "authenticated", user: { ...current.user, language: preference } } : current);
      await i18n.changeLanguage(displayLanguage);
    } catch {
      if (activeIdRef.current === session.user.id) setLanguageSaveError(true);
    } finally {
      if (activeIdRef.current === session.user.id) setSavingLanguage(false);
    }
  }

  async function changeThemePreference(selected: UserTheme) {
    if (session.status !== "authenticated" || !csrfToken || savingTheme) return;
    setSavingTheme(true);
    setThemeSaveError(false);
    try {
      const response = await fetch("/api/v1/me/preferences/theme", {
        method: "PATCH",
        headers: { "Content-Type": "application/json", "X-CSRF-TOKEN": csrfToken, "X-CarTrack-User": session.user.id },
        body: JSON.stringify({ theme: selected }),
      });
      if (activeIdRef.current !== session.user.id) return;
      if (response.status === 401) {
        expireSession();
        return;
      }
      if (!response.ok) throw new Error("Could not save theme preference");
      setSession((current) => current.status === "authenticated" && current.user.id === session.user.id
        ? { status: "authenticated", user: { ...current.user, theme: selected } } : current);
    } catch {
      if (activeIdRef.current === session.user.id) setThemeSaveError(true);
    } finally {
      if (activeIdRef.current === session.user.id) setSavingTheme(false);
    }
  }

  const languagePicker = <label className="flex items-center gap-2 text-sm font-medium">
    <span className="sr-only">{t("language")}</span>
    <select aria-label={t("language")} className="select select-bordered select-sm w-auto" value={session.status === "authenticated" ? session.user.language ?? "auto" : language}
      disabled={session.status === "authenticated" && (!csrfToken || savingLanguage)} onChange={event => void changeLanguagePreference(event.target.value as AppLanguage | "auto")}>
      {session.status === "authenticated" && <option value="auto">{t("browserLanguage")}</option>}<option value="de" lang="de">Deutsch</option><option value="en" lang="en">English</option>
    </select>
  </label>;
  const footer = <footer className="px-4 sm:px-6 py-5 text-xs text-base-content/75 border-t border-base-300"><p>{t("catalogAttribution.source")} {" "}
    <a className="link" href="https://github.com/MeterApp/vehicle-db" rel="noreferrer">{t("catalogAttribution.author")}</a>{" · "}
    <a className="link" href="https://creativecommons.org/licenses/by/4.0/" rel="noreferrer">CC BY 4.0</a>{" · "}
    <a className="link" href="https://github.com/MeterApp/vehicle-db/blob/v2.155.0/DATA-LICENSE.md" rel="noreferrer">{t("catalogAttribution.originalSources", { version: "2.155.0" })}</a></p>
    <p className="mt-1">{t("catalogAttribution.localProcessing")}</p></footer>;
  if (session.status === "authenticated") {
    const themePicker = <div><label className="flex flex-wrap items-center gap-3 text-sm font-medium"><span>{t("theme.label")}</span>
      <select className="select select-bordered w-auto" value={theme} disabled={!csrfToken || savingTheme} onChange={event => void changeThemePreference(event.target.value as UserTheme)}>
        <option value="System">{t("theme.System")}</option><option value="Light">{t("theme.Light")}</option><option value="Dark">{t("theme.Dark")}</option>
      </select></label>{themeSaveError && <p role="alert" className="mt-2">{t("theme.saveFailed")}</p>}</div>;
    const logout = <form action="/auth/logout" method="post"><input type="hidden" name="__RequestVerificationToken" value={csrfToken ?? ""}/><button type="submit" className="btn btn-ghost btn-sm" disabled={!csrfToken}>{t("logout")}</button></form>;
    const notices = <>{languageSaveError && <p role="alert" className="alert alert-error mb-3">{t("languageSaveFailed")}</p>}{csrfError && <div className="alert alert-warning mb-3"><p role="alert">{t("logoutUnavailable")}</p><button className="btn btn-sm" onClick={() => setAttempt(value => value + 1)}>{t("retry")}</button></div>}</>;
    return <AuthenticatedApp key={session.user.id} user={session.user} csrfToken={csrfToken} onExpired={expireSession} onCountryChanged={updateCountry} language={languagePicker} theme={themePicker} logout={logout} footer={footer} notices={notices}/>;
  }
  return <div className="app-viewport app-safe-width bg-base-200 text-base-content font-sans flex flex-col">
    <header className="app-safe-header navbar border-b border-base-300 bg-base-100 px-4 sm:px-8"><div className="flex-1 gap-2 text-xl font-bold tracking-tight"><img src="/brand/cartrack.svg" width="36" height="36" alt="" />CarTrack</div>{languagePicker}</header>
    <main className="mx-auto w-full max-w-3xl px-4 py-16 sm:px-8 grow"><section className="card border border-base-300 bg-base-100 shadow-sm"><div className="card-body gap-3 p-6 sm:p-10">
      <h1 className="text-3xl font-semibold tracking-tight sm:text-4xl">{t("title")}</h1>
      {session.status === "loading" && <p role="status">{t("loadingSession")}</p>}
      {session.status === "anonymous" && <><p className="text-base-content/75">{t("loginDescription")}</p><div className="card-actions mt-3"><a className="btn btn-primary" href="/auth/login">{t("login")}</a></div></>}
      {session.status === "unavailable" && <div><p role="alert">{t("sessionUnavailable")}</p><button className="btn btn-outline mt-3" onClick={() => setAttempt(value => value + 1)}>{t("retry")}</button></div>}
    </div></section></main><div className="app-safe-footer">{footer}</div>
  </div>;
}
