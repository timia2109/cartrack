import { useSessionFetch } from "./api";
import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";

type CatalogStatus = {
  available: boolean;
  repository: string;
  version: string | null;
  lastAppliedAt: string | null;
  lastSuccessfulCheckAt: string | null;
  lastCheckedAt: string | null;
  missingEvidenceSources: number;
  licenseUrl: string | null;
};

type StatusState =
  | { status: "loading" | "unavailable" | "forbidden" }
  | { status: "ready"; data: CatalogStatus };

export function CatalogStatusPanel({ refreshKey = 0 }: { refreshKey?: number }) {
  const { t, i18n } = useTranslation("common");
  const sessionFetch = useSessionFetch();
  const [state, setState] = useState<StatusState>({ status: "loading" });
  const [attempt, setAttempt] = useState(0);
  const language = i18n.resolvedLanguage ?? "en";
  const formatDate = (value: string | null) => value
    ? new Intl.DateTimeFormat(language, { dateStyle: "medium", timeStyle: "short" }).format(new Date(value))
    : t("catalogStatus.notYet");

  useEffect(() => {
    const controller = new AbortController();
    const signal = controller.signal;
    setState({ status: "loading" });

    async function loadStatus() {
      try {
        const response = await sessionFetch("/api/v1/catalog/status", { signal, cache: "no-store" });
        if (signal.aborted) return;
        if (response.status === 401 || response.status === 403) {
          setState({ status: "forbidden" });
          return;
        }
        if (!response.ok) throw new Error("Catalog status unavailable");
        const data: CatalogStatus = await response.json();
        if (!signal.aborted) setState({ status: "ready", data });
      } catch {
        if (!signal.aborted) setState({ status: "unavailable" });
      }
    }

    void loadStatus();
    return () => controller.abort();
  }, [attempt, refreshKey, sessionFetch]);

  if (state.status === "forbidden") return null;

  return (
    <section className="card mt-6 border border-base-300 bg-base-100 shadow-sm" aria-labelledby="catalog-status-heading">
      <div className="card-body gap-4 p-6 sm:p-10">
        <h2 id="catalog-status-heading" className="text-xl font-semibold">{t("catalogStatus.title")}</h2>
        {state.status === "loading" && <p role="status">{t("catalogStatus.loading")}</p>}
        {state.status === "unavailable" && <p role="alert">{t("catalogStatus.unavailable")}</p>}
        {state.status === "ready" && (
          <>
            <p className="font-medium">{state.data.available ? t("catalogStatus.available", { version: state.data.version }) : t("catalogStatus.empty")}</p>
            <dl className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <div>
                <dt className="text-sm text-base-content/75">{t("catalogStatus.lastApplied")}</dt>
                <dd>{formatDate(state.data.lastAppliedAt)}</dd>
              </div>
              <div>
                <dt className="text-sm text-base-content/75">{t("catalogStatus.lastSuccess")}</dt>
                <dd>{formatDate(state.data.lastSuccessfulCheckAt)}</dd>
              </div>
            </dl>
            {state.data.missingEvidenceSources > 0 && (
              <p className="text-sm text-base-content/75">{t("catalogStatus.missingEvidenceSources", { count: state.data.missingEvidenceSources })}</p>
            )}
            {state.data.licenseUrl && (
              <a className="link w-fit" href={state.data.licenseUrl} rel="noreferrer">
                {t("catalogStatus.appliedLicense", { version: state.data.version })}
              </a>
            )}
          </>
        )}
        {state.status !== "loading" && (
          <div className="card-actions">
            <button type="button" className="btn btn-outline" onClick={() => setAttempt((value) => value + 1)}>
              {t("catalogStatus.refresh")}
            </button>
          </div>
        )}
      </div>
    </section>
  );
}
