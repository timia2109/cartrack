import { useSessionFetch } from "./api";
import { useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

type RunStatus = "Running" | "Applied" | "Unchanged" | "Failed" | "Cancelled" | "SkippedBusy" | "Interrupted";
type CatalogRun = {
  id: string;
  trigger: "Scheduled" | "Manual";
  status: RunStatus;
  startedAt: string;
  completedAt: string | null;
  releaseTag: string | null;
  inserted: number;
  updated: number;
  retired: number;
  reactivated: number;
  unchanged: number;
  missingEvidenceSources: number;
  failureCategory: string | null;
  failureDetails: {
    limitPercent?: number;
    groups?: { group: string; previouslyActive: number; missing: number }[];
    resource?: string;
  } | null;
};

type RunPage = { page: number; limit: number; total: number; runs: CatalogRun[] };
type HistoryState = { status: "loading" | "unavailable" } | { status: "ready"; data: RunPage };
type StartFeedback = "accepted" | "busy" | "unavailable";

export function CatalogImportPanel({ csrfToken, onCatalogChanged }: { csrfToken?: string; onCatalogChanged: () => void }) {
  const { t, i18n } = useTranslation("common");
  const sessionFetch = useSessionFetch();
  const [history, setHistory] = useState<HistoryState>({ status: "loading" });
  const [accessDenied, setAccessDenied] = useState(false);
  const [page, setPage] = useState(1);
  const [attempt, setAttempt] = useState(0);
  const [starting, setStarting] = useState(false);
  const [feedback, setFeedback] = useState<StartFeedback>();
  const latestRun = useRef<string | undefined>(undefined);

  const language = i18n.resolvedLanguage ?? "en";
  const formatDate = (value: string) => new Intl.DateTimeFormat(language, { dateStyle: "medium", timeStyle: "short" }).format(new Date(value));
  const formatNumber = (value: number) => new Intl.NumberFormat(language).format(value);

  useEffect(() => {
    if (accessDenied) return;
    const controller = new AbortController();
    const signal = controller.signal;
    let timer: ReturnType<typeof setTimeout> | undefined;
    setHistory({ status: "loading" });

    async function loadHistory() {
      try {
        const response = await sessionFetch(`/api/v1/admin/catalog/runs?page=${page}&limit=25`, { signal, cache: "no-store" });
        if (signal.aborted) return;
        if (response.status === 401 || response.status === 403) {
          setAccessDenied(true);
          return;
        }
        if (!response.ok) throw new Error("Catalog history unavailable");
        const data: RunPage = await response.json();
        if (signal.aborted) return;
        setHistory({ status: "ready", data });
        if (page === 1 && data.runs.length > 0) {
          const run = data.runs[0]!;
          const key = `${run.id}:${run.status}`;
          if (run.status === "Running") {
            timer = setTimeout(() => void loadHistory(), 2000);
          } else if (latestRun.current !== key) {
            onCatalogChanged();
          }
          latestRun.current = key;
        }
      } catch {
        if (!signal.aborted) setHistory({ status: "unavailable" });
      }
    }

    void loadHistory();
    return () => {
      controller.abort();
      if (timer !== undefined) clearTimeout(timer);
    };
  }, [page, attempt, onCatalogChanged, accessDenied, sessionFetch]);

  async function startImport() {
    if (!csrfToken || starting) return;
    setStarting(true);
    setFeedback(undefined);
    try {
      const response = await sessionFetch("/api/v1/admin/catalog/sync", {
        method: "POST", headers: { "X-CSRF-TOKEN": csrfToken },
      });
      if (response.status === 401 || response.status === 403) {
        setAccessDenied(true);
        return;
      }
      setFeedback(response.status === 202 ? "accepted" : response.status === 409 ? "busy" : "unavailable");
      if (response.status === 202 || response.status === 409) {
        setPage(1);
        setAttempt((value) => value + 1);
      }
    } catch {
      setFeedback("unavailable");
    } finally {
      setStarting(false);
    }
  }

  if (accessDenied) return null;

  return (
    <section className="card mt-6 border border-base-300 bg-base-100 shadow-sm" aria-labelledby="catalog-import-heading">
      <div className="card-body gap-4 p-6 sm:p-10">
        <h2 id="catalog-import-heading" className="text-xl font-semibold">{t("catalogImport.title")}</h2>
        <div className="flex flex-wrap gap-2">
          <button type="button" className="btn btn-primary" disabled={!csrfToken || starting} onClick={() => void startImport()}>
            {starting ? t("catalogImport.starting") : t("catalogImport.start")}
          </button>
          <button type="button" className="btn btn-outline" onClick={() => setAttempt((value) => value + 1)}>
            {t("catalogImport.refresh")}
          </button>
        </div>
        {feedback && <p role={feedback === "unavailable" ? "alert" : "status"}>{t(`catalogImport.feedback.${feedback}`)}</p>}
        <h3 className="font-semibold">{t("catalogImport.history")}</h3>
        {history.status === "loading" && <p role="status">{t("catalogImport.loading")}</p>}
        {history.status === "unavailable" && <p role="alert">{t("catalogImport.unavailable")}</p>}
        {history.status === "ready" && (
          <>
            {history.data.runs.length === 0 && <p className="text-base-content/75">{t("catalogImport.empty")}</p>}
            <ul className="divide-y divide-base-300">
              {history.data.runs.map((run) => (
                <li key={run.id} className="py-4 first:pt-0">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <p className="font-medium">{t(`catalogImport.statuses.${run.status}`)} {run.releaseTag ?? ""}</p>
                    <span className="badge badge-outline">{t(`catalogImport.triggers.${run.trigger}`)}</span>
                  </div>
                  <p className="mt-1 text-sm text-base-content/75">
                    <time dateTime={run.startedAt}>{formatDate(run.startedAt)}</time>
                    {run.completedAt && <> – <time dateTime={run.completedAt}>{formatDate(run.completedAt)}</time></>}
                  </p>
                  {run.status === "Applied" && (
                    <dl className="mt-3 grid grid-cols-2 gap-3 text-sm sm:grid-cols-3">
                      {(["inserted", "updated", "retired", "reactivated", "unchanged", "missingEvidenceSources"] as const).map((field) => (
                        <div key={field}>
                          <dt className="text-base-content/75">{t(`catalogImport.counts.${field}`)}</dt>
                          <dd className="font-medium">{formatNumber(run[field])}</dd>
                        </div>
                      ))}
                    </dl>
                  )}
                  {run.failureCategory && (
                    <div className="mt-2 text-sm text-error">
                      <p>{t(`catalogImport.failures.${run.failureCategory}`)}</p>
                      {run.failureCategory === "RetirementLimit" && run.failureDetails?.groups?.map((group) => (
                        <p key={group.group}>{t("catalogImport.retirementDetails", {
                          group: t(`catalogImport.groups.${group.group}`), missing: formatNumber(group.missing),
                          active: formatNumber(group.previouslyActive), limit: formatNumber(run.failureDetails?.limitPercent ?? 0),
                        })}</p>
                      ))}
                      {run.failureCategory === "IdentityConflict" && run.failureDetails?.resource && (
                        <p>{t("catalogImport.conflictResource", { resource: run.failureDetails.resource })}</p>
                      )}
                    </div>
                  )}
                </li>
              ))}
            </ul>
            {history.data.total > history.data.limit && (
              <nav className="flex flex-wrap items-center gap-2" aria-label={t("catalogImport.pagination")}>
                <button type="button" className="btn btn-sm" disabled={page === 1} onClick={() => setPage((value) => value - 1)}>{t("catalogImport.previous")}</button>
                <span>{t("catalogImport.page", { page, total: Math.ceil(history.data.total / history.data.limit) })}</span>
                <button type="button" className="btn btn-sm" disabled={page * history.data.limit >= history.data.total} onClick={() => setPage((value) => value + 1)}>{t("catalogImport.next")}</button>
              </nav>
            )}
          </>
        )}
      </div>
    </section>
  );
}
