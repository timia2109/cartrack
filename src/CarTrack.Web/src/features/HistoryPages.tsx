import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { CarFront, CalendarDays, KeyRound, Plus } from "lucide-react";
import { Link } from "react-router";
import { useTranslation } from "react-i18next";
import { useApi } from "../api";
import { EmptyState, ErrorNotice, Loading, PageTitle, Pagination, PlateBadge, VehicleCard } from "../components/Shared";
import { PrivateVehicleImage } from "../components/PrivateVehicleImage";
import { formatDate, formatNumber } from "../format";
import { ownershipTypes, usageTypes, type GarageVehicle, type TimelineItem, type TimelinePage, type VehiclePage } from "../types";
import { VehicleImportButton } from "./VehicleProfileExchange";

export function VehicleListPage() {
  const { t } = useTranslation("app");
  const api = useApi();
  const [page, setPage] = useState(1);
  const query = useQuery({ queryKey: ["vehicles", page], queryFn: ({ signal }) => api.get<VehiclePage>(`/api/v1/vehicles?page=${page}&limit=24`, signal) });
  return <>
    <PageTitle title={t("nav.vehicles")}><div className="flex flex-wrap gap-2"><VehicleImportButton/><Link to="/capture" className="btn btn-primary"><Plus size={18} />{t("capture")}</Link></div></PageTitle>
    {query.isPending ? <Loading /> : query.isError ? <ErrorNotice error={query.error} retry={() => void query.refetch()} /> : query.data.total === 0 ?
      <EmptyState text={t("emptyVehicles")} action={<Link to="/capture" className="btn btn-primary">{t("capture")}</Link>} /> : <>
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 2xl:grid-cols-3">{query.data.vehicles.map(vehicle => <VehicleCard key={vehicle.id} vehicle={vehicle} />)}</div>
        <Pagination data={query.data} onPage={setPage} />
      </>}
  </>;
}

export function GaragePage() {
  const { t, i18n } = useTranslation("app");
  const api = useApi();
  const [current, setCurrent] = useState(true);
  const [type, setType] = useState("");
  const [page, setPage] = useState(1);
  const params = new URLSearchParams({ current: String(current), page: String(page), limit: "24" });
  if (type) params.set("type", type);
  const query = useQuery({ queryKey: ["garage", current, type, page], queryFn: ({ signal }) => api.get<VehiclePage<GarageVehicle>>(`/api/v1/garage?${params}`, signal) });
  const language = i18n.resolvedLanguage ?? "en";
  return <>
    <PageTitle title={t("nav.garage")}><Link to="/capture" state={{ mode: "ownership" }} className="btn btn-primary"><Plus size={18} />{t("addOwnership")}</Link></PageTitle>
    <div className="flex flex-wrap justify-between gap-3 mb-4">
      <div role="group" aria-label={t("ownershipStatus")} className="join">
        <button type="button" aria-pressed={current} className={`join-item btn ${current ? "btn-primary" : "btn-ghost border-base-300"}`} onClick={() => { setCurrent(true); setPage(1); }}>{t("current")}</button>
        <button type="button" aria-pressed={!current} className={`join-item btn ${!current ? "btn-primary" : "btn-ghost border-base-300"}`} onClick={() => { setCurrent(false); setPage(1); }}>{t("former")}</button>
      </div>
      <label className="flex items-center gap-2 text-sm">{t("ownershipType")}<select className="select select-bordered" value={type} onChange={event => { setType(event.target.value); setPage(1); }}>
        <option value="">{t("all")}</option>{ownershipTypes.map(value => <option key={value} value={value}>{t(`ownershipTypes.${value}`)}</option>)}
      </select></label>
    </div>
    {query.isPending ? <Loading /> : query.isError ? <ErrorNotice error={query.error} retry={() => void query.refetch()} /> : query.data.total === 0 ?
      <EmptyState text={t(current ? "emptyCurrentGarage" : "emptyFormerGarage")} /> : <>
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 2xl:grid-cols-3">{query.data.vehicles.map(vehicle => <VehicleCard key={vehicle.id} vehicle={vehicle}>
          {vehicle.periods.filter(period => current ? period.current : !period.current).map(period => <div key={period.id} className="flex flex-wrap items-center justify-between gap-2 text-sm py-1">
            <span className={period.current ? "badge badge-primary" : "badge badge-outline"}>{period.current ? t("current") : t("former")}</span>
            <span>{period.type ? t(`ownershipTypes.${period.type}`) : t("unknown")}{period.otherDescription ? ` · ${period.otherDescription}` : ""}</span>
            <span className="text-base-content/70 w-full">{formatDate(period.from, language, t("unknown"))} – {period.current && !period.until ? t("today") : formatDate(period.until, language, t("unknown"))}</span>
          </div>)}
        </VehicleCard>)}</div><Pagination data={query.data} onPage={setPage} />
      </>}
  </>;
}

export function Timeline({ entries }: { entries: TimelineItem[] }) {
  const { t, i18n } = useTranslation("app");
  const language = i18n.resolvedLanguage ?? "en";
  return <ol className="border-l-2 border-base-300 ml-3 pl-5 space-y-4">
    {entries.map(item => <li key={item.id} className="relative"><span className="absolute -left-[30px] top-5 rounded-full border-2 border-base-100 bg-primary text-primary-content w-6 h-6 flex items-center justify-center">
      {item.kind === "driving" ? <CarFront size={14} /> : <KeyRound size={14} />}</span>
      <Link to={`/vehicles/${item.vehicleId}`} className="flex items-start gap-3 rounded-box border border-base-300 bg-base-100 p-4 hover:border-primary focus-visible:outline-2 focus-visible:outline-primary">
        <PrivateVehicleImage vehicleId={item.vehicleId} imageId={item.mainImageId} className="w-16 sm:w-24 aspect-[4/3] shrink-0 rounded-lg"/>
        <div className="min-w-0 flex-1"><div className="flex flex-wrap justify-between gap-2 text-sm"><span className="text-base-content/75 flex items-center gap-1"><CalendarDays size={15} />
          {formatDate(item.start, language, t("unknown"))}{item.end ? ` – ${formatDate(item.end, language, t("unknown"))}` : ""}</span>
          <span className="badge badge-outline">{t(item.kind === "driving" ? "driving" : "ownership")}</span></div>
        <h3 className="text-base font-semibold mt-2">{item.manufacturerName} {item.modelName}</h3>{item.nickname && <p className="text-sm opacity-75">{item.nickname}</p>}
        {item.plate && <div className="mt-2"><PlateBadge plate={item.plate}/></div>}
        <div className="flex flex-wrap items-center justify-between gap-2 mt-2 text-sm">
          <span>{item.kind === "driving" ? item.usageType ? t(`usageTypes.${item.usageType}`) : t("unknownUsage") :
            [item.ownershipType ? t(`ownershipTypes.${item.ownershipType}`) : t("ownership"), item.ownershipStatus === "Current" ? t("current") : t("former")].join(" · ")}
            {item.otherDescription ? ` · ${item.otherDescription}` : ""}</span>
          {item.kind === "driving" && <strong>{item.distanceKm == null ? t("unknownDistance") : `${formatNumber(item.distanceKm, language, t("unknown"))} km`}</strong>}
          {item.transitionOn && <span className="text-primary">{t("confirmedTransition")}</span>}
        </div></div>
      </Link>
    </li>)}
  </ol>;
}

export function HistoryPage() {
  const { t } = useTranslation("app");
  const api = useApi();
  const [dated, setDated] = useState(true);
  const [usage, setUsage] = useState("");
  const [page, setPage] = useState(1);
  const params = new URLSearchParams({ dated: String(dated), page: String(page), limit: "25" });
  if (usage) params.set("usageType", usage);
  const query = useQuery({ queryKey: ["history", dated, usage, page], queryFn: ({ signal }) => api.get<TimelinePage>(`/api/v1/history?${params}`, signal) });
  return <>
    <PageTitle title={t("nav.history")}><Link to="/capture" className="btn btn-primary"><Plus size={18} />{t("capture")}</Link></PageTitle>
    <div className="flex flex-wrap justify-between gap-3 mb-5"><div className="join" role="group" aria-label={t("dateFilter")}>
      <button type="button" aria-pressed={dated} className={`join-item btn ${dated ? "btn-primary" : "btn-ghost border-base-300"}`} onClick={() => { setDated(true); setPage(1); }}>{t("dated")}</button>
      <button type="button" aria-pressed={!dated} className={`join-item btn ${!dated ? "btn-primary" : "btn-ghost border-base-300"}`} onClick={() => { setDated(false); setPage(1); }}>{t("undated")}</button>
    </div><label className="flex items-center gap-2 text-sm">{t("usageType")}<select className="select select-bordered max-w-56" value={usage} onChange={event => { setUsage(event.target.value); setPage(1); }}>
      <option value="">{t("all")}</option>{usageTypes.map(value => <option key={value} value={value}>{t(`usageTypes.${value}`)}</option>)}
    </select></label></div>
    {query.isPending ? <Loading /> : query.isError ? <ErrorNotice error={query.error} retry={() => void query.refetch()} /> : query.data.total === 0 ?
      <EmptyState text={t(dated ? "emptyHistory" : "emptyUndated")} /> : <><Timeline entries={query.data.entries} /><Pagination data={query.data} onPage={setPage} /></>}
  </>;
}
