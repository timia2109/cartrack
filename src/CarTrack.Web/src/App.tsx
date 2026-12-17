import { useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

type CurrentUser = { id: string; displayName: string | null; language: "de" | "en" | null; isAdmin: boolean };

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
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    document.documentElement.lang = language;
  }, [language]);

  useEffect(() => {
    const controller = new AbortController();
    const signal = controller.signal;
    setSession({ status: "loading" });
    setCsrfToken(undefined);
    setCsrfError(false);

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
        if (user.language) void i18nRef.current.changeLanguage(user.language);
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
      </main>
    </div>
  );
}
