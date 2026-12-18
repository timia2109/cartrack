import { useEffect, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Search, X } from "lucide-react";
import { useNavigate } from "react-router";
import { useTranslation } from "react-i18next";
import { useApi, useSession } from "../api";
import { PrivateVehicleImage } from "../components/PrivateVehicleImage";
import { ErrorNotice, Loading, Pagination } from "../components/Shared";
import type { CatalogModelSummary } from "../CatalogModelDetailsPanel";
import type { Page, VehiclePage } from "../types";

export function GlobalSearch() {
  const { t } = useTranslation("app");
  const api = useApi();
  const { csrfToken } = useSession();
  const navigate = useNavigate();
  const [input, setInput] = useState("");
  const [text, setText] = useState("");
  const [privatePage, setPrivatePage] = useState(1);
  const [catalogPage, setCatalogPage] = useState(1);
  useEffect(() => {
    const timer = setTimeout(() => { setText(input.trim()); setPrivatePage(1); setCatalogPage(1); }, 300);
    return () => clearTimeout(timer);
  }, [input]);
  const query = useQuery({ queryKey: ["global-search", text, privatePage, catalogPage], enabled: !!text && !!csrfToken,
    queryFn: async ({ signal }) => (await api.request<{ private: VehiclePage; catalog: Page & { models: CatalogModelSummary[] } }>("/api/v1/search", {
      method: "POST", body: { text, privatePage, catalogPage, limit: 6 }, signal,
    })).data });
  function clear() { setInput(""); setText(""); }
  return <div className="relative w-full max-w-[36rem]">
    <label className="input input-bordered flex items-center gap-2 w-full bg-base-200"><Search size={19} aria-hidden="true"/>
      <input type="search" className="grow min-w-0" aria-label={t("globalSearch")} placeholder={t("globalSearchPlaceholder")} value={input} maxLength={240}
        onChange={event => setInput(event.target.value)} onKeyDown={event => { if (event.key === "Escape") clear(); }}/>
      {input && <button type="button" className="btn btn-ghost btn-xs btn-square" aria-label={t("close")} onClick={clear}><X size={17}/></button>}
    </label>
    {input.trim() && <div className="absolute left-0 right-0 top-full z-30 mt-2 rounded-box shadow-xl border border-base-300 bg-base-100 p-3 max-h-[70vh] overflow-y-auto">
      {text !== input.trim() || query.isPending ? <Loading/> : query.isError ? <ErrorNotice error={query.error}/> : query.data && <>
        <h2 className="text-sm font-semibold px-2 mb-1">{t("privateResults")}</h2>
        {query.data.private.vehicles.length === 0 && <p className="text-sm opacity-75 p-2">{t("noResults")}</p>}
        {query.data.private.vehicles.map(vehicle => <button key={vehicle.id} type="button" className="flex gap-2 items-center text-left w-full rounded-lg p-2 hover:bg-base-200" onClick={() => { navigate(`/vehicles/${vehicle.id}`); clear(); }}><PrivateVehicleImage vehicleId={vehicle.id} imageId={vehicle.mainImageId} className="w-12 aspect-[4/3] shrink-0 rounded"/><span><strong>{vehicle.manufacturerName} {vehicle.modelName}</strong>{vehicle.nickname && <span className="block text-xs opacity-75">{vehicle.nickname}</span>}</span></button>)}
        <Pagination data={query.data.private} onPage={setPrivatePage}/>
        <h2 className="text-sm font-semibold border-t border-base-300 px-2 pt-3 mb-1">{t("catalogResults")}</h2>
        {query.data.catalog.models.length === 0 && <p className="text-sm opacity-75 p-2">{t("noResults")}</p>}
        {query.data.catalog.models.map(model => <button key={model.id} type="button" className="block text-left w-full rounded-lg p-2 hover:bg-base-200" onClick={() => { navigate("/capture", { state: { catalogModel: model } }); clear(); }}><strong>{model.manufacturer} {model.name}</strong><span className="block text-xs opacity-75">{model.vehicleType}</span></button>)}
        <Pagination data={query.data.catalog} onPage={setCatalogPage}/>
      </>}
    </div>}
  </div>;
}
