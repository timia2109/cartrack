import { useSessionFetch } from "./api";
import { useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";

type VehicleTypePreference = { id: string; externalId: number; name: string; enabled: boolean };
type PreferencesState = { status: "loading" | "unavailable" | "forbidden" } | { status: "ready"; types: VehicleTypePreference[] };

export function CatalogTypePreferencesPanel({ csrfToken, refreshKey, onChanged }: { csrfToken?: string; refreshKey: number; onChanged: () => void }) {
  const { t } = useTranslation("common");
  const sessionFetch = useSessionFetch();
  const [state, setState] = useState<PreferencesState>({ status: "loading" });
  const [attempt, setAttempt] = useState(0);
  const [pending, setPending] = useState<ReadonlySet<string>>(new Set());
  const [saveError, setSaveError] = useState(false);
  const controllerRef = useRef<AbortController | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    controllerRef.current = controller;
    const signal = controller.signal;
    setState({ status: "loading" });
    setPending(new Set());
    setSaveError(false);

    async function loadTypes() {
      try {
        const response = await sessionFetch("/api/v1/me/preferences/vehicle-types", { signal, cache: "no-store" });
        if (signal.aborted) return;
        if (response.status === 401 || response.status === 403) {
          setState({ status: "forbidden" });
          return;
        }
        if (!response.ok) throw new Error("Vehicle type preferences unavailable");
        const types: VehicleTypePreference[] = await response.json();
        if (!signal.aborted) setState({ status: "ready", types });
      } catch {
        if (!signal.aborted) setState({ status: "unavailable" });
      }
    }

    void loadTypes();
    return () => controller.abort();
  }, [attempt, refreshKey, sessionFetch]);

  async function changeType(id: string, enabled: boolean) {
    const signal = controllerRef.current?.signal;
    if (!csrfToken || !signal || signal.aborted || pending.has(id)) return;
    setPending((current) => new Set([...current, id]));
    setSaveError(false);
    try {
      const response = await sessionFetch(`/api/v1/me/preferences/vehicle-types/${id}`, {
        method: "PUT", headers: { "Content-Type": "application/json", "X-CSRF-TOKEN": csrfToken },
        body: JSON.stringify({ enabled }), signal,
      });
      if (signal.aborted) return;
      if (response.status === 401 || response.status === 403) {
        setState({ status: "forbidden" });
        return;
      }
      if (response.status === 404) {
        setAttempt((value) => value + 1);
        onChanged();
        return;
      }
      if (!response.ok) throw new Error("Could not save vehicle type preference");
      setState((current) => current.status === "ready" ? { status: "ready", types: current.types.map((type) =>
        type.id === id ? { ...type, enabled } : type) } : current);
      onChanged();
    } catch {
      if (!signal.aborted) setSaveError(true);
    } finally {
      if (!signal.aborted) setPending((current) => {
        const remaining = new Set(current);
        remaining.delete(id);
        return remaining;
      });
    }
  }

  if (state.status === "forbidden") return null;

  return (
    <section className="card mt-6 border border-base-300 bg-base-100 shadow-sm" aria-labelledby="catalog-types-heading">
      <div className="card-body gap-4 p-6 sm:p-10">
        <h2 id="catalog-types-heading" className="text-xl font-semibold">{t("catalogTypes.title")}</h2>
        {state.status === "loading" && <p role="status">{t("catalogTypes.loading")}</p>}
        {state.status === "unavailable" && <p role="alert">{t("catalogTypes.unavailable")}</p>}
        {state.status === "ready" && (
          <>
            {state.types.length === 0 && <p className="text-base-content/75">{t("catalogTypes.empty")}</p>}
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
              {state.types.map((type) => (
                <label key={type.id} className="flex items-center gap-3 min-h-11 cursor-pointer">
                  <input type="checkbox" className="checkbox checkbox-primary" checked={type.enabled} disabled={!csrfToken || pending.has(type.id)}
                    onChange={(event) => void changeType(type.id, event.target.checked)} />
                  <span>{t(`catalogTypes.names.${type.externalId}`, { defaultValue: type.name })}</span>
                </label>
              ))}
            </div>
            {state.types.length > 0 && !state.types.some((type) => type.enabled) && <p role="status">{t("catalogTypes.noneSelected")}</p>}
          </>
        )}
        {saveError && <p role="alert">{t("catalogTypes.saveFailed")}</p>}
        {state.status === "unavailable" && (
          <div className="card-actions">
            <button type="button" className="btn btn-outline" onClick={() => setAttempt((value) => value + 1)}>{t("catalogTypes.refresh")}</button>
          </div>
        )}
      </div>
    </section>
  );
}
