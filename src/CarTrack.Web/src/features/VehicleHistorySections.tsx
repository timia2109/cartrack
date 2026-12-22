import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Pencil, Plus } from "lucide-react";
import { useTranslation } from "react-i18next";
import { useApi, useSession } from "../api";
import { DeleteRecordButton } from "../components/DeleteRecordButton";
import { ErrorNotice, Loading, Pagination } from "../components/Shared";
import { dateBounds, formatDate, formatNumber } from "../format";
import type { DrivingEntry, HistoricalDate, OdometerReading, OwnershipEntry, Page, Plate, PlateAssignmentEntry, PlateObservationEntry } from "../types";
import { DrivingEventEditor, OwnershipEditor, PlateAssignmentEditor, PlateObservationEditor, ReadingEditor } from "./HistoryRecordEditors";
import { InviteButton } from "./SharingPage";

type Editor<T> = { record?: T };
function usePlates(vehicleId: string) {
  const api = useApi();
  return useQuery({ queryKey: ["vehicle-plates", vehicleId], queryFn: ({ signal }) => api.get<PlateAssignmentEntry[]>(`/api/v1/vehicles/${vehicleId}/plate-assignments`, signal) });
}
function Warnings({ warnings }: { warnings: string[] }) { const { t } = useTranslation("app"); return warnings.length ? <div role="status" className="alert alert-warning text-sm mb-3"><div>{warnings.map(warning => <p key={warning}>{t(`warnings.${warning}`, { defaultValue: t("savedWithWarnings") })}</p>)}</div></div> : null; }
function Section({ title, children, actions }: { title: string; children: React.ReactNode; actions: React.ReactNode }) { return <section className="rounded-box border border-base-300 bg-base-100 p-4"><div className="flex flex-wrap justify-between items-center gap-2 mb-3"><h2 className="text-lg font-semibold">{title}</h2>{actions}</div>{children}</section>; }
function EditButton({ label, click }: { label: string; click: () => void }) { const { csrfToken } = useSession(); return <button type="button" className="btn btn-outline btn-sm" disabled={!csrfToken} onClick={click}><Pencil size={15}/>{label}</button>; }
function AddButton({ label, click }: { label: string; click: () => void }) { const { csrfToken } = useSession(); return <button type="button" className="btn btn-primary btn-sm" disabled={!csrfToken} onClick={click}><Plus size={16}/>{label}</button>; }

export function PlateHistorySection({ vehicleId, readOnly = false }: { vehicleId: string; readOnly?: boolean }) {
  const { t, i18n } = useTranslation("app"); const { data, isPending, isError, error, refetch } = usePlates(vehicleId);
  const [editor, setEditor] = useState<Editor<PlateAssignmentEntry>>(); const [warnings, setWarnings] = useState<string[]>([]);
  const language = i18n.resolvedLanguage ?? "en";
  const known = [...new Map((data ?? []).map(item => [item.plate.id, item.plate])).values()];
  return <Section title={t("plateHistory")} actions={!readOnly && <AddButton label={t("addAssignment")} click={() => setEditor({})}/>}>
    <Warnings warnings={warnings}/>{editor && !readOnly && <PlateAssignmentEditor vehicleId={vehicleId} record={editor.record} choices={known} onClose={() => setEditor(undefined)} onWarnings={setWarnings}/>}
    {isPending ? <Loading/> : isError ? <ErrorNotice error={error} retry={() => void refetch()}/> : !data.length ? <p className="text-sm opacity-75">{t("noData")}</p> : <ul className="divide-y divide-base-300">{data.map(assignment => <li className="py-3" key={assignment.id}>
      <div className="flex flex-wrap justify-between gap-2"><div><strong>{assignment.plate.countryCode} · {assignment.plate.displayValue}</strong><p className="text-sm opacity-75">{formatDate(assignment.validFrom, language, t("unknown"))} – {assignment.validUntil ? formatDate(assignment.validUntil, language, t("unknown")) : t("openEnded")}</p></div><div className="flex gap-1 items-start">{assignment.isPrimary && <span className="badge badge-primary">{t("mainPlate")}</span>}{assignment.isActive && <span className="badge badge-outline">{t("current")}</span>}</div></div>
      {assignment.transitionOn && <p className="text-sm text-primary">{t("confirmedTransition")}</p>}
      {!readOnly && <div className="flex flex-wrap gap-2 mt-2"><EditButton label={t("editAssignment")} click={() => setEditor({record: assignment})}/><DeleteRecordButton compact vehicleId={vehicleId} kind="PlateAssignment" id={assignment.id} route={`/api/v1/vehicles/${vehicleId}/plate-assignments/${assignment.id}`}/></div>}
    </li>)}</ul>}
  </Section>;
}

export function latestReading(period: OwnershipEntry): OdometerReading | undefined {
  const returned = period.readings.find(reading => reading.kind === "Return");
  if (period.status === "Ended" && returned) return returned;
  const intermediates = period.readings.filter(reading => reading.kind === "Intermediate");
  if (!intermediates.length) return period.readings.find(reading => reading.kind === "Takeover");
  if (intermediates.length === 1) return intermediates[0];
  return intermediates.find(candidate => candidate.date && intermediates.every(other => other.id === candidate.id || other.date && dateBounds(other.date)[1]! < dateBounds(candidate.date!)[0]!));
}

export function OwnershipHistorySection({ vehicleId }: { vehicleId: string }) {
  const { t, i18n } = useTranslation("app"); const api = useApi();
  const [page, setPage] = useState(1), [editor, setEditor] = useState<Editor<OwnershipEntry>>(), [readingEditor, setReadingEditor] = useState<{ periodId: string; record?: OdometerReading }>();
  const [warnings, setWarnings] = useState<string[]>([]);
  const route = `/api/v1/vehicles/${vehicleId}/ownership-periods`;
  const query = useQuery({ queryKey: ["vehicle-ownership", vehicleId, page], queryFn: ({ signal }) => api.get<Page & { periods: OwnershipEntry[] }>(`${route}?page=${page}&limit=25`, signal) });
  const language = i18n.resolvedLanguage ?? "en";
  const date = (value: HistoricalDate | null) => formatDate(value, language, t("unknown"));
  const number = (value: number | null | undefined) => value == null ? t("unknown") : `${formatNumber(value, language, "—")} km`;
  return <Section title={t("ownership")} actions={<AddButton label={t("addOwnership")} click={() => setEditor({})}/>}>
    <Warnings warnings={warnings}/>{editor && <OwnershipEditor vehicleId={vehicleId} record={editor.record} onClose={() => setEditor(undefined)} onWarnings={setWarnings}/>}
    {readingEditor && <ReadingEditor vehicleId={vehicleId} periodId={readingEditor.periodId} record={readingEditor.record} onClose={() => setReadingEditor(undefined)} onWarnings={setWarnings}/>}
    {query.isPending ? <Loading/> : query.isError ? <ErrorNotice error={query.error} retry={() => void query.refetch()}/> : !query.data.periods.length ? <p className="text-sm opacity-75">{t("noData")}</p> : <>
      <ul className="divide-y divide-base-300">{query.data.periods.map(period => <li className="py-4" key={period.id}>
        <div className="flex justify-between gap-2"><strong>{period.type ? t(`ownershipTypes.${period.type}`) : t("ownership")}{period.otherDescription ? ` · ${period.otherDescription}` : ""}</strong><span className="badge badge-outline">{t(`status.${period.status}`)}</span></div>
        <p className="text-sm opacity-75">{date(period.from)} – {period.until ? date(period.until) : period.status === "Current" ? t("today") : t("unknown")}</p>
        {period.transitionOn && <p className="text-sm text-primary">{t("confirmedTransition")}</p>}
        <div className="flex flex-wrap gap-3 mt-2 text-sm"><span>{t("stats.ownershipMileage")}: <strong>{number(period.mileageKm)}</strong></span><span>{t("latestOdometer")}: <strong>{number(latestReading(period)?.kilometers)}</strong></span></div>
        {period.hasReversedReadings && <p className="text-sm text-warning-content bg-warning p-1 rounded mt-2">{t("warnings.reversed_odometer")}</p>}
        <div className="flex flex-wrap gap-2 mt-2"><EditButton label={t("editOwnership")} click={() => setEditor({record: period})}/><DeleteRecordButton compact vehicleId={vehicleId} kind="OwnershipPeriod" id={period.id} route={`${route}/${period.id}`}/></div>
        <div className="mt-3 border border-base-300 rounded-lg p-3"><div className="flex justify-between flex-wrap gap-2 items-center mb-2"><h3 className="font-medium text-sm">{t("odometerHistory")}</h3><AddButton label={t("addReading")} click={() => setReadingEditor({periodId: period.id})}/></div>
          {period.readings.length ? <ul className="divide-y divide-base-300">{period.readings.map(reading => <li className="flex flex-wrap gap-2 justify-between items-center py-2" key={reading.id}><span className="text-sm">{t(`readingKinds.${reading.kind}`)} · {date(reading.date)} · <strong>{number(reading.kilometers)}</strong></span><div className="flex flex-wrap gap-1"><EditButton label={t("editReading")} click={() => setReadingEditor({periodId: period.id, record: reading})}/><DeleteRecordButton compact vehicleId={vehicleId} kind="OdometerReading" id={reading.id} route={`${route}/${period.id}/odometer-readings/${reading.id}`}/></div></li>)}</ul> : <p className="text-sm opacity-75">{t("noData")}</p>}
        </div>
      </li>)}</ul><Pagination data={query.data} onPage={setPage}/></>}
  </Section>;
}

function ObservationSection({ vehicleId, eventId, choices }: { vehicleId: string; eventId: string; choices: Plate[] }) {
  const { t } = useTranslation("app"); const api = useApi();
  const [editor, setEditor] = useState<Editor<PlateObservationEntry>>(), [warnings, setWarnings] = useState<string[]>([]);
  const route = `/api/v1/vehicles/${vehicleId}/driving-events/${eventId}/plate-observations`;
  const query = useQuery({ queryKey: ["plate-observations", vehicleId, eventId], queryFn: ({ signal }) => api.get<PlateObservationEntry[]>(route, signal) });
  const known = [...new Map([...choices, ...(query.data ?? []).map(row => row.plate)].map(plate => [plate.id, plate])).values()];
  return <div className="border border-base-300 rounded-lg p-3 mt-2"><div className="flex flex-wrap justify-between items-center gap-2"><h3 className="font-medium text-sm">{t("lookup.observations")}</h3><AddButton label={t("addObservation")} click={() => setEditor({})}/></div>
    <Warnings warnings={warnings}/>{editor && <PlateObservationEditor vehicleId={vehicleId} eventId={eventId} record={editor.record} choices={known} onClose={() => setEditor(undefined)} onWarnings={setWarnings}/>}
    {query.isPending ? <Loading/> : query.isError ? <ErrorNotice error={query.error} retry={() => void query.refetch()}/> : !query.data.length ? <p className="text-sm opacity-75 mt-2">{t("noData")}</p> : <ul className="divide-y divide-base-300 mt-2">{query.data.map(observation => <li key={observation.id} className="flex flex-wrap gap-2 justify-between items-center py-2"><strong>{observation.plate.countryCode} · {observation.plate.displayValue}</strong><div className="flex gap-1 flex-wrap"><EditButton label={t("editObservation")} click={() => setEditor({record: observation})}/><DeleteRecordButton compact vehicleId={vehicleId} kind="PlateObservation" id={observation.id} route={`${route}/${observation.id}`}/></div></li>)}</ul>}
  </div>;
}

function DrivingRow({ entry, vehicleId, edit, choices }: { entry: DrivingEntry; vehicleId: string; edit: () => void; choices: Plate[] }) {
  const { t, i18n } = useTranslation("app"); const [observations, setObservations] = useState(false);
  const language = i18n.resolvedLanguage ?? "en"; const date = (value: HistoricalDate | null) => formatDate(value, language, t("unknown"));
  const number = (value?: number | null) => value == null ? t("unknown") : `${formatNumber(value, language, "—")} km`;
  return <li className="py-4"><div className="flex flex-wrap justify-between gap-2"><strong>{date(entry.date)}{entry.endDate && ` – ${date(entry.endDate)}`}</strong><strong>{number(entry.distanceKm)}</strong></div>
    {entry.driver && <p className="text-sm font-medium">{t("sharing.driver", { user: entry.driver.displayName ?? entry.driver.userName ?? t("unknown") })}</p>}
    <p className="text-sm opacity-75">{entry.usageType ? t(`usageTypes.${entry.usageType}`) : t("unknownUsage")}{entry.otherUsageDescription ? ` · ${entry.otherUsageDescription}` : ""}</p>
    <div className="text-sm mt-2 flex flex-wrap gap-3">{entry.startOdometerKm != null && <span>{t("startOdometer")}: {number(entry.startOdometerKm)}</span>}{entry.endOdometerKm != null && <span>{t("endOdometer")}: {number(entry.endOdometerKm)}</span>}{entry.manualDistanceKm != null && <span>{t("manualDistance")}: {number(entry.manualDistanceKm)}</span>}</div>
    {entry.notes && <p className="text-sm whitespace-pre-wrap break-words">{entry.notes}</p>}<Warnings warnings={entry.warnings ?? []}/>
    {entry.canEdit !== false && <div className="flex gap-2 flex-wrap mt-2"><EditButton label={t("editDrive")} click={edit}/><DeleteRecordButton compact vehicleId={vehicleId} kind="DrivingEvent" id={entry.id} route={`/api/v1/vehicles/${vehicleId}/driving-events/${entry.id}`}/><InviteButton vehicleId={vehicleId} drivingEventId={entry.id}/><button type="button" className="btn btn-ghost btn-sm" aria-expanded={observations} onClick={() => setObservations(value => !value)}>{t("lookup.observations")}</button></div>}
    {observations && entry.canEdit !== false && <ObservationSection vehicleId={vehicleId} eventId={entry.id} choices={choices}/>}
  </li>;
}

export function DrivingHistorySection({ vehicleId }: { vehicleId: string }) {
  const { t } = useTranslation("app"); const api = useApi();
  const [page, setPage] = useState(1), [editor, setEditor] = useState<Editor<DrivingEntry>>(), [warnings, setWarnings] = useState<string[]>([]);
  const plates = usePlates(vehicleId);
  const choices = [...new Map((plates.data ?? []).map(item => [item.plate.id, item.plate])).values()];
  const query = useQuery({ queryKey: ["vehicle-driving", vehicleId, page], queryFn: ({ signal }) => api.get<Page & { events: DrivingEntry[] }>(`/api/v1/vehicles/${vehicleId}/driving-events?page=${page}&limit=25`, signal) });
  return <Section title={t("driving")} actions={<AddButton label={t("capture")} click={() => setEditor({})}/>}><Warnings warnings={warnings}/>
    {editor && <DrivingEventEditor vehicleId={vehicleId} record={editor.record} onClose={() => setEditor(undefined)} onWarnings={setWarnings}/>}
    {query.isPending ? <Loading/> : query.isError ? <ErrorNotice error={query.error} retry={() => void query.refetch()}/> : !query.data.events.length ? <p className="text-sm opacity-75">{t("noData")}</p> : <><ul className="divide-y divide-base-300">{query.data.events.map(entry => <DrivingRow key={entry.id} entry={entry} vehicleId={vehicleId} edit={() => setEditor({record: entry})} choices={choices}/>)}</ul><Pagination data={query.data} onPage={setPage}/></>}
  </Section>;
}
