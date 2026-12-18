import { useSessionFetch } from "./api";
import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";

export type CatalogModelSummary = {
  id: string; manufacturerId: string; manufacturer: string; vehicleTypeId: string; vehicleType: string; name: string; isActive: boolean;
};

type Source = { id: string; externalId: string; name: string; url: string; license: string; licenseUrl: string | null; isActive: boolean };
export type ModelDetails = {
  model: CatalogModelSummary;
  modelYears: { id: string; year: number; isActive: boolean; sources: { source: Source; isActive: boolean }[] }[];
  identities: { id: string; kind: string; name: string; parentId: string | null; isActive: boolean; isAvailableForSelection: boolean;
    appearanceRevision: string | null; bodyStyle: string | null; codes: string[] | null; years: number[] | null; yearBasis: string | null }[];
  evidence: { id: string; externalSourceId: string; url: string; hasSourceMetadata: boolean; source: Source | null }[];
};

type DetailState = { status: "loading" | "unavailable" | "forbidden" } | { status: "ready"; data: ModelDetails };

function SafeSourceLink({ url, label }: { url: string; label: string }) {
  try {
    const parsed = new URL(url);
    if (parsed.protocol === "https:" || parsed.protocol === "http:") return <a className="link break-words" href={url} rel="noreferrer">{label}</a>;
  } catch { /* The original source label remains visible if its URL is unavailable. */ }
  return <span className="break-words">{label}</span>;
}

export function CatalogModelDetailsPanel({ modelId, onClose }: { modelId: string; onClose: () => void }) {
  const { t } = useTranslation("common");
  const sessionFetch = useSessionFetch();
  const [state, setState] = useState<DetailState>({ status: "loading" });

  useEffect(() => {
    const controller = new AbortController();
    const signal = controller.signal;
    setState({ status: "loading" });
    async function load() {
      try {
        const response = await sessionFetch(`/api/v1/catalog/models/${encodeURIComponent(modelId)}`, { signal, cache: "no-store" });
        if (signal.aborted) return;
        if (response.status === 401 || response.status === 403) {
          setState({ status: "forbidden" });
          return;
        }
        if (!response.ok) throw new Error("Catalog model unavailable");
        const data: ModelDetails = await response.json();
        if (!signal.aborted) setState({ status: "ready", data });
      } catch {
        if (!signal.aborted) setState({ status: "unavailable" });
      }
    }
    void load();
    return () => controller.abort();
  }, [modelId, sessionFetch]);

  if (state.status === "forbidden") return null;

  const sources = state.status === "ready" ? [...new Map(state.data.modelYears.flatMap((year) => year.sources)
    .map(({ source }) => [source.id, source])).values()] : [];
  return (
    <section className="rounded-box border border-base-300 p-4" aria-label={t("catalogSearch.detailTitle")}>
      <div className="flex items-start justify-between gap-3">
        <h3 className="font-semibold">{state.status === "ready" ? `${state.data.model.manufacturer} ${state.data.model.name}` : t("catalogSearch.detailTitle")}</h3>
        <button type="button" className="btn btn-ghost btn-sm" onClick={onClose}>{t("catalogSearch.close")}</button>
      </div>
      {state.status === "loading" && <p role="status">{t("catalogSearch.detailLoading")}</p>}
      {state.status === "unavailable" && <p role="alert">{t("catalogSearch.detailUnavailable")}</p>}
      {state.status === "ready" && (
        <div className="mt-3 space-y-4">
          <div>
            <h4 className="text-sm font-semibold">{t("catalogSearch.modelYears")}</h4>
            <p className="text-sm">{state.data.modelYears.filter((year) => year.isActive).map((year) => year.year).join(", ") || t("catalogSearch.unknown")}</p>
          </div>
          <div>
            <h4 className="text-sm font-semibold">{t("catalogSearch.identities")}</h4>
            {state.data.identities.filter((identity) => identity.isAvailableForSelection && (identity.kind === "generation" || identity.kind === "visual")).length === 0 && <p className="text-sm">{t("catalogSearch.unknown")}</p>}
            <ul className="space-y-2">
              {state.data.identities.filter((identity) => identity.isAvailableForSelection && (identity.kind === "generation" || identity.kind === "visual")).map((identity) => (
                <li key={identity.id} className="text-sm">
                  <span className="font-medium">{identity.name}</span>
                  {Array.isArray(identity.codes) && identity.codes.length ? <span> · {identity.codes.join(", ")}</span> : null}
                  {Array.isArray(identity.years) && identity.years.length ? <p className="text-base-content/75">{identity.years.join(", ")} {identity.yearBasis && `(${t(`catalogSearch.yearBases.${identity.yearBasis}`, { defaultValue: identity.yearBasis })})`}</p> : null}
                </li>
              ))}
            </ul>
          </div>
          {(sources.length > 0 || state.data.evidence.length > 0) && (
            <div className="space-y-2 text-sm">
              <h4 className="font-semibold">{t("catalogSearch.sources")}</h4>
              <ul className="space-y-2">
                {sources.map((source) => <li key={source.id}><SafeSourceLink url={source.url} label={source.name} /> · {source.licenseUrl ? <SafeSourceLink url={source.licenseUrl} label={source.license} /> : source.license}</li>)}
                {state.data.evidence.map((evidence) => (
                  <li key={evidence.id}>
                    <SafeSourceLink url={evidence.url} label={evidence.source?.name ?? evidence.externalSourceId} />
                    {evidence.source ? <> · {evidence.source.licenseUrl ? <SafeSourceLink url={evidence.source.licenseUrl} label={evidence.source.license} /> : evidence.source.license}</> : <span> · {t("catalogSearch.missingSourceMetadata")}</span>}
                  </li>
                ))}
              </ul>
            </div>
          )}
        </div>
      )}
    </section>
  );
}
