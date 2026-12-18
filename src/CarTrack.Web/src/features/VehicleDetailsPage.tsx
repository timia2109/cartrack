import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { CarFront, KeyRound, Plus, Pencil } from "lucide-react";
import { Link, useLocation, useParams, useNavigate } from "react-router";
import { useTranslation } from "react-i18next";
import { ApiError, useApi, useSession } from "../api";
import { ErrorNotice, Loading, PageTitle } from "../components/Shared";
import { formatDate, formatNumber } from "../format";
import type { HistoricalDate, Plate, VehicleDetail } from "../types";
import { VehicleProfileEditor } from "./VehicleProfileEditor";
import { TechnicalProfileEditor, categoryName, convertedMetric, type TechnicalDetails } from "./TechnicalProfileEditor";
import { DeleteRecordButton } from "../components/DeleteRecordButton";

type DrivingEntry = { id: string; version: string; date: HistoricalDate | null; endDate: HistoricalDate | null; distanceKm: number | null; usageType: string | null; notes: string | null };
type OwnershipEntry = { id: string; version: string; from: HistoricalDate | null; until: HistoricalDate | null; status: string; type: string | null; mileageKm: number | null; readings: { id: string; kind: string; kilometers: number; date: HistoricalDate | null }[] };
type Assignment = { id: string; version: string; plate: Plate; validFrom: HistoricalDate; validUntil: HistoricalDate | null; isPrimary: boolean; isActive: boolean };

export function VehicleDetailsPage() {
  const { t, i18n } = useTranslation("app");
  const api = useApi();
  const { id = "" } = useParams();
  const initialWarnings = (useLocation().state as { warnings?: string[] } | null)?.warnings ?? [];
  const [warnings, setWarnings] = useState(initialWarnings);
  const [editProfile, setEditProfile] = useState(false);
  const [editTechnical, setEditTechnical] = useState(false);
  const { csrfToken } = useSession();
  const navigate = useNavigate();
  const route = `/api/v1/vehicles/${encodeURIComponent(id)}`;
  const vehicle = useQuery({ queryKey: ["vehicle", id], queryFn: ({ signal }) => api.get<VehicleDetail>(route, signal) });
  const driving = useQuery({ queryKey: ["vehicle-driving", id], queryFn: ({ signal }) => api.get<{ events: DrivingEntry[] }>(`${route}/driving-events?limit=100`, signal), enabled: !!vehicle.data });
  const ownership = useQuery({ queryKey: ["vehicle-ownership", id], queryFn: ({ signal }) => api.get<{ periods: OwnershipEntry[] }>(`${route}/ownership-periods?limit=100`, signal), enabled: !!vehicle.data });
  const plates = useQuery({ queryKey: ["vehicle-plates", id], queryFn: ({ signal }) => api.get<Assignment[]>(`${route}/plate-assignments`, signal), enabled: !!vehicle.data });
  const details = useQuery({ queryKey: ["vehicle-technical", id], queryFn: async ({ signal }) => {
    try { return await api.get<TechnicalDetails>(`${route}/technical-details`, signal); } catch (error) { if (error instanceof ApiError && error.status === 404) return null; throw error; }
  }, enabled: !!vehicle.data });
  if (vehicle.isPending) return <Loading/>;
  if (vehicle.isError) return <ErrorNotice error={vehicle.error} retry={() => void vehicle.refetch()}/>;
  const item = vehicle.data;
  const language = i18n.resolvedLanguage ?? "en";
  const date = (value: HistoricalDate | null) => formatDate(value, language, t("unknown"));
  const number = (value: number | null) => value == null ? t("unknownDistance") : `${formatNumber(value, language, "—")} km`;
  return <div className="space-y-5">
    <PageTitle title={`${item.manufacturerName} ${item.modelName}`}><div className="flex gap-2 flex-wrap"><Link to="/capture" state={{ existingVehicle: item, mode: "driving" }} className="btn btn-primary"><Plus size={18}/>{t("capture")}</Link><Link to="/capture" state={{ existingVehicle: item, mode: "ownership" }} className="btn btn-outline"><KeyRound size={18}/>{t("addOwnership")}</Link></div></PageTitle>
    <div className="flex flex-wrap gap-2"><button className="btn btn-outline" type="button" disabled={!csrfToken} onClick={() => setEditProfile(true)}><Pencil size={17}/>{t("editProfile")}</button><DeleteRecordButton vehicleId={id} route={route} onDeleted={() => navigate("/vehicles")}/></div>
    {editProfile && <VehicleProfileEditor vehicle={item} onClose={() => setEditProfile(false)} onSaved={setWarnings}/>}
    {warnings.length > 0 && <div role="status" className="alert alert-warning">{warnings.map(warning => <p key={warning}>{t(`warnings.${warning}`, { defaultValue: t("savedWithWarnings") })}</p>)}</div>}
    <section className="grid lg:grid-cols-[minmax(0,1fr)_minmax(0,1fr)] overflow-hidden rounded-box border border-base-300 bg-base-100">
      <div className="min-h-44 bg-base-200 flex items-center justify-center"><CarFront size={100} strokeWidth={1} className="opacity-30" aria-hidden="true"/></div>
      <dl className="grid grid-cols-2 gap-3 p-5">{([['nickname',item.nickname],['vehicleType',item.vehicleType],['generation',item.generationName],['facelift',item.faceliftName],['seriesCode',item.seriesCode],['trim',item.trim],['buildYear',item.buildYear],['modelYear',item.modelYear],['firstRegistration',item.firstRegistration ? date(item.firstRegistration) : null],['color',item.color],['vin',item.vin],['hsn',item.hsn],['tsn',item.tsn]] as const).map(([field,value]) => value != null && value !== "" && <div key={field}><dt className="text-xs opacity-70">{t(field)}</dt><dd className="font-medium break-words">{value}</dd></div>)}{item.notes && <div className="col-span-2"><dt className="text-xs opacity-70">{t("notes")}</dt><dd className="whitespace-pre-wrap break-words">{item.notes}</dd></div>}</dl>
    </section>
    <section className="rounded-box border border-base-300 bg-base-100 p-4"><div className="flex flex-wrap items-center justify-between gap-2 mb-3"><h2 className="text-lg font-semibold">{t("technicalDetails")}</h2><button className="btn btn-sm btn-outline" type="button" disabled={!csrfToken || details.isPending || details.isError} onClick={() => setEditTechnical(true)}><Pencil size={16}/>{t("editTechnical")}</button></div>
      {editTechnical && <TechnicalProfileEditor vehicleId={id} details={details.data ?? null} onClose={() => setEditTechnical(false)}/>}
      {details.isPending ? <Loading/> : details.isError ? <ErrorNotice error={details.error}/> : details.data ? <dl className="grid grid-cols-2 lg:grid-cols-4 gap-3">{Object.entries(details.data.profile).filter(([,value]) => value != null && (!Array.isArray(value) || value.length > 0)).map(([key,value]) => <div key={key}><dt className="text-xs opacity-75">{t(`technical.${key}`, { defaultValue: key })}</dt><dd className="font-medium">{Array.isArray(value) ? value.map(item => t(`stats.category.${categoryName(String(item))}`, { defaultValue: String(item) })).join(", ") : typeof value === "number" ? convertedMetric(key, value, language) : t(`stats.category.${categoryName(String(value))}`, { defaultValue: String(value) })}</dd></div>)}</dl> : <p className="text-sm opacity-75">{t("noData")}</p>}
    </section>
    <section className="rounded-box border border-base-300 bg-base-100 p-4"><h2 className="text-lg font-semibold mb-3">{t("plateHistory")}</h2>
      {plates.isPending ? <Loading/> : plates.isError ? <ErrorNotice error={plates.error}/> : plates.data.length === 0 ? <p className="text-sm opacity-75">{t("noData")}</p> : <ul className="divide-y divide-base-300">{plates.data.map(assignment => <li className="py-3 flex justify-between gap-2 flex-wrap" key={assignment.id}><div><strong>{assignment.plate.countryCode} · {assignment.plate.displayValue}</strong><p className="text-sm opacity-75">{date(assignment.validFrom)} – {assignment.validUntil ? date(assignment.validUntil) : t("openEnded")}</p></div><div className="flex gap-1 items-start">{assignment.isPrimary && <span className="badge badge-primary">{t("mainPlate")}</span>}{assignment.isActive && <span className="badge badge-outline">{t("current")}</span>}</div></li>)}</ul>}
    </section>
    <section className="rounded-box border border-base-300 bg-base-100 p-4"><h2 className="text-lg font-semibold mb-3">{t("ownership")}</h2>
      {ownership.isPending ? <Loading/> : ownership.isError ? <ErrorNotice error={ownership.error}/> : ownership.data.periods.length === 0 ? <p className="text-sm opacity-75">{t("noData")}</p> : <ul className="divide-y divide-base-300">{ownership.data.periods.map(period => <li className="py-3" key={period.id}><div className="flex justify-between gap-2"><strong>{period.type ? t(`ownershipTypes.${period.type}`) : t("ownership")}</strong><span className="badge badge-outline">{t(`status.${period.status}`)}</span></div><p className="text-sm opacity-75">{date(period.from)} – {period.until ? date(period.until) : period.status === "Current" ? t("today") : t("unknown")}</p><p className="font-medium mt-1">{t("stats.ownershipMileage")}: {number(period.mileageKm)}</p>
        <ul className="text-sm mt-2 space-y-1">{period.readings.map(reading => <li key={reading.id}>{t(`readingKinds.${reading.kind}`)} · {date(reading.date)} · {number(reading.kilometers)}</li>)}</ul></li>)}</ul>}
    </section>
    <section className="rounded-box border border-base-300 bg-base-100 p-4"><h2 className="text-lg font-semibold mb-3">{t("driving")}</h2>
      {driving.isPending ? <Loading/> : driving.isError ? <ErrorNotice error={driving.error}/> : driving.data.events.length === 0 ? <p className="text-sm opacity-75">{t("noData")}</p> : <ul className="divide-y divide-base-300">{driving.data.events.map(entry => <li className="py-3" key={entry.id}><div className="flex justify-between gap-2"><strong>{date(entry.date)}{entry.endDate && ` – ${date(entry.endDate)}`}</strong><span>{number(entry.distanceKm)}</span></div><p className="text-sm opacity-75">{entry.usageType ? t(`usageTypes.${entry.usageType}`) : t("unknownUsage")}</p>{entry.notes && <p className="text-sm whitespace-pre-wrap">{entry.notes}</p>}</li>)}</ul>}
    </section>
  </div>;
}
