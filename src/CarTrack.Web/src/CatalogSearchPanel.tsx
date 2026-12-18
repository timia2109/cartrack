import { useSessionFetch } from "./api";
import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { CatalogModelDetailsPanel, type CatalogModelSummary } from "./CatalogModelDetailsPanel";

type SearchPage = { page: number; limit: number; total: number; models: CatalogModelSummary[] };
type SearchState = { status: "idle" | "loading" | "unavailable" | "forbidden" | "invalid" } | { status: "ready"; data: SearchPage };

export function CatalogSearchPanel({ refreshKey, onSelectModel }: { refreshKey: number; onSelectModel?: (model: CatalogModelSummary) => void }) {
  const { t } = useTranslation("common");
  const sessionFetch = useSessionFetch();
  const [query, setQuery] = useState("");
  const [year, setYear] = useState("");
  const [manufacturer, setManufacturer] = useState<{ id: string; name: string }>();
  const [page, setPage] = useState(1);
  const [attempt, setAttempt] = useState(0);
  const [selected, setSelected] = useState<string>();
  const [state, setState] = useState<SearchState>({ status: "idle" });

  useEffect(() => {
    const normalized = query.trim();
    if (!normalized && !year && !manufacturer) {
      setState({ status: "idle" });
      return;
    }
    if (year && (!Number.isInteger(Number(year)) || Number(year) < 1 || Number(year) > 9999)) {
      setState({ status: "invalid" });
      return;
    }
    const controller = new AbortController();
    const signal = controller.signal;
    setState({ status: "loading" });
    const params = new URLSearchParams({ q: normalized, page: String(page), limit: "25" });
    if (year) params.set("year", year);
    if (manufacturer) params.set("make", manufacturer.id);

    const timer = setTimeout(async () => {
      try {
        const response = await sessionFetch(`/api/v1/catalog/search?${params}`, { signal, cache: "no-store" });
        if (signal.aborted) return;
        if (response.status === 401 || response.status === 403) {
          setState({ status: "forbidden" });
          setSelected(undefined);
          return;
        }
        if (response.status === 400) {
          setState({ status: "invalid" });
          return;
        }
        if (!response.ok) throw new Error("Catalog search unavailable");
        const data: SearchPage = await response.json();
        if (!signal.aborted) setState({ status: "ready", data });
      } catch {
        if (!signal.aborted) setState({ status: "unavailable" });
      }
    }, 300);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [query, year, manufacturer, page, refreshKey, attempt, sessionFetch]);

  function updateQuery(value: string) {
    setQuery(value);
    setPage(1);
    setSelected(undefined);
  }
  function updateYear(value: string) {
    setYear(value);
    setPage(1);
    setSelected(undefined);
  }
  function filterManufacturer(model: CatalogModelSummary) {
    setManufacturer({ id: model.manufacturerId, name: model.manufacturer });
    setPage(1);
    setSelected(undefined);
  }

  if (state.status === "forbidden") return null;

  return (
    <section className="card mt-6 border border-base-300 bg-base-100 shadow-sm" aria-labelledby="catalog-search-heading">
      <div className="card-body gap-4 p-6 sm:p-10">
        <h2 id="catalog-search-heading" className="text-xl font-semibold">{t("catalogSearch.title")}</h2>
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-[minmax(0,1fr)_8rem]">
          <label className="flex flex-col gap-1 text-sm font-medium">
            {t("catalogSearch.query")}
            <input type="search" className="input input-bordered w-full" value={query} maxLength={240}
              onChange={(event) => updateQuery(event.target.value)} placeholder={t("catalogSearch.placeholder")} />
          </label>
          <label className="flex flex-col gap-1 text-sm font-medium">
            {t("catalogSearch.year")}
            <input type="number" className="input input-bordered w-full" min={1} max={9999} value={year}
              onChange={(event) => updateYear(event.target.value)} />
          </label>
        </div>
        {manufacturer && (
          <div className="flex items-center gap-2 text-sm">
            <span>{t("catalogSearch.manufacturerFilter", { name: manufacturer.name })}</span>
            <button type="button" className="btn btn-ghost btn-sm" onClick={() => { setManufacturer(undefined); setPage(1); }}>{t("catalogSearch.clear")}</button>
          </div>
        )}
        {state.status === "loading" && <p role="status">{t("catalogSearch.loading")}</p>}
        {state.status === "unavailable" && (
          <div><p role="alert">{t("catalogSearch.unavailable")}</p><button type="button" className="btn btn-outline btn-sm mt-2" onClick={() => setAttempt((value) => value + 1)}>{t("retry")}</button></div>
        )}
        {state.status === "invalid" && <p role="alert">{t("catalogSearch.invalid")}</p>}
        {state.status === "ready" && (
          <>
            {state.data.total === 0 ? <p role="status">{t("catalogSearch.noResults")}</p> : <p className="text-sm text-base-content/75">{t("catalogSearch.resultCount", { count: state.data.total })}</p>}
            <ul className="divide-y divide-base-300">
              {state.data.models.map((model) => (
                <li key={model.id} className="flex flex-wrap items-center justify-between gap-2 py-3">
                  <button type="button" className="text-left flex flex-col gap-1 min-h-11 justify-center hover:underline" onClick={() => setSelected(model.id)}>
                    <span className="font-medium">{model.manufacturer} {model.name}</span>
                    <span className="text-sm text-base-content/75">{model.vehicleType}</span>
                  </button>
                  <div className="flex items-center gap-2">{!manufacturer && <button type="button" className="btn btn-ghost btn-sm" onClick={() => filterManufacturer(model)}>{t("catalogSearch.filterMake")}</button>}{onSelectModel && <button type="button" className="btn btn-outline btn-sm" onClick={() => onSelectModel(model)}>{t("catalogSearch.selectModel")}</button>}</div>
                </li>
              ))}
            </ul>
            {state.data.total > state.data.limit && <nav className="flex flex-wrap items-center gap-2" aria-label={t("catalogSearch.pagination")}>
              <button type="button" className="btn btn-sm" disabled={page === 1} onClick={() => setPage((value) => value - 1)}>{t("catalogImport.previous")}</button>
              <span>{t("catalogImport.page", { page, total: Math.ceil(state.data.total / state.data.limit) })}</span>
              <button type="button" className="btn btn-sm" disabled={page * state.data.limit >= state.data.total} onClick={() => setPage((value) => value + 1)}>{t("catalogImport.next")}</button>
            </nav>}
          </>
        )}
        {selected && <CatalogModelDetailsPanel modelId={selected} onClose={() => setSelected(undefined)} />}
      </div>
    </section>
  );
}
