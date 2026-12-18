import { useSessionFetch } from "./api";
import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";

type AdminStatus = {
  version: string;
  commit: string | null;
  databaseStatus: "Healthy" | "Degraded" | "Unhealthy";
};

type StatusState =
  | { status: "loading" | "unavailable" | "forbidden" }
  | { status: "ready"; data: AdminStatus };

export function AdminStatusPanel() {
  const { t } = useTranslation("common");
  const sessionFetch = useSessionFetch();
  const [state, setState] = useState<StatusState>({ status: "loading" });
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    const signal = controller.signal;
    setState({ status: "loading" });

    async function loadStatus() {
      try {
        const response = await sessionFetch("/api/v1/admin/status", { signal, cache: "no-store" });
        if (signal.aborted) return;
        if (response.status === 401 || response.status === 403) {
          setState({ status: "forbidden" });
          return;
        }
        if (!response.ok) throw new Error("Admin status unavailable");
        const data: AdminStatus = await response.json();
        if (!signal.aborted) setState({ status: "ready", data });
      } catch {
        if (!signal.aborted) setState({ status: "unavailable" });
      }
    }

    void loadStatus();
    return () => controller.abort();
  }, [attempt, sessionFetch]);

  if (state.status === "forbidden") return null;

  return (
    <section className="card mt-6 border border-base-300 bg-base-100 shadow-sm" aria-labelledby="admin-status-heading">
      <div className="card-body gap-4 p-6 sm:p-10">
        <h2 id="admin-status-heading" className="text-xl font-semibold">{t("adminStatus.title")}</h2>
        {state.status === "loading" && <p role="status">{t("adminStatus.loading")}</p>}
        {state.status === "unavailable" && <p role="alert">{t("adminStatus.unavailable")}</p>}
        {state.status === "ready" && (
          <dl className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <dt className="text-sm text-base-content/75">{t("adminStatus.version")}</dt>
              <dd className="font-medium">{state.data.version}</dd>
            </div>
            <div>
              <dt className="text-sm text-base-content/75">{t("adminStatus.database")}</dt>
              <dd className="font-medium">{t(`adminStatus.databaseStates.${state.data.databaseStatus}`)}</dd>
            </div>
            <div className="sm:col-span-2">
              <dt className="text-sm text-base-content/75">{t("adminStatus.commit")}</dt>
              <dd className="break-all font-mono text-sm">{state.data.commit ?? t("adminStatus.unknownCommit")}</dd>
            </div>
          </dl>
        )}
        {state.status !== "loading" && (
          <div className="card-actions">
            <button type="button" className="btn btn-outline" onClick={() => setAttempt((value) => value + 1)}>
              {state.status === "unavailable" ? t("retry") : t("adminStatus.refresh")}
            </button>
          </div>
        )}
      </div>
    </section>
  );
}
