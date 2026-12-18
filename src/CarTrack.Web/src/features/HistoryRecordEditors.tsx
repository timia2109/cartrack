import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useForm } from "react-hook-form";
import { useTranslation } from "react-i18next";
import { z } from "zod";
import { ApiError, useApi, useSession } from "../api";
import { CountrySelect } from "../components/CountrySelect";
import { HistoryDateFields, parseDate, toDateDraft } from "../components/HistoryDateFields";
import { Modal } from "../components/Modal";
import { ErrorNotice } from "../components/Shared";
import { ownershipTypes, usageTypes, type DrivingEntry, type OdometerReading, type OwnershipEntry, type Plate, type PlateAssignmentEntry, type PlateObservationEntry } from "../types";

type EditorProps<T> = { vehicleId: string; record?: T; onClose: () => void; onWarnings: (warnings: string[]) => void };
type WriteResponse = { warnings?: string[]; hasReversedReadings?: boolean };
const optionalDecimal = z.string().transform(value => value.trim() === "" ? null : Number(value)).refine(value => value === null || Number.isFinite(value) && value >= 0);
const readingKinds = ["Takeover", "Intermediate", "Return"];

function useRecordWrite(route: string, version: string | undefined, close: () => void, warnings: (values: string[]) => void) {
  const api = useApi();
  const client = useQueryClient();
  return useMutation({ mutationFn: async (body: unknown) => (await api.request<WriteResponse>(route, { method: version ? "PUT" : "POST", version: version ? `"${version}"` : undefined, body })).data,
    onSuccess: async result => { warnings([...(result.warnings ?? []), ...(result.hasReversedReadings ? ["reversed_odometer"] : [])]); await client.invalidateQueries(); close(); } });
}

function FormActions({ onClose, pending }: { onClose: () => void; pending: boolean }) {
  const { t } = useTranslation("app"); const { csrfToken } = useSession();
  return <div className="flex justify-end gap-2 mt-4"><button type="button" className="btn" disabled={pending} onClick={onClose}>{t("cancel")}</button><button type="submit" className="btn btn-primary" disabled={pending || !csrfToken}>{t("save")}</button></div>;
}

export function TransitionChoice({ value, setValue }: { value: "from" | "to" | ""; setValue: (value: "from" | "to" | "") => void }) {
  const { t } = useTranslation("app");
  return <fieldset className="rounded-lg border border-warning p-3"><legend className="font-medium text-sm">{t("confirmTransition")}</legend>
    <label className="flex items-center gap-2 mb-2"><input type="radio" className="radio radio-sm" checked={value === "from"} onChange={() => setValue("from")}/>{t("confirmPreviousTransition")}</label>
    <label className="flex items-center gap-2"><input type="radio" className="radio radio-sm" checked={value === "to"} onChange={() => setValue("to")}/>{t("confirmFollowingTransition")}</label>
  </fieldset>;
}

export function DrivingEventEditor({ vehicleId, record, onClose, onWarnings }: EditorProps<DrivingEntry>) {
  const { t } = useTranslation("app"); const { user } = useSession();
  const route = `/api/v1/vehicles/${vehicleId}/driving-events${record ? `/${record.id}` : ""}`;
  const write = useRecordWrite(route, record?.version, onClose, onWarnings);
  const [date, setDate] = useState(toDateDraft(record?.date)), [end, setEnd] = useState(toDateDraft(record?.endDate));
  const [overlap, setOverlap] = useState(false), [replacement, setReplacement] = useState(false), [error, setError] = useState<string>();
  const { register, watch, handleSubmit } = useForm({ defaultValues: { startOdometerKm: record?.startOdometerKm == null ? "" : String(record.startOdometerKm), endOdometerKm: record?.endOdometerKm == null ? "" : String(record.endOdometerKm),
    manualDistanceKm: record?.manualDistanceKm == null ? "" : String(record.manualDistanceKm), usageType: record?.usageType ?? "", otherUsageDescription: record?.otherUsageDescription ?? "", notes: record?.notes ?? "" } });
  const failure = write.error instanceof ApiError ? write.error.problem : undefined;
  const submit = handleSubmit(form => {
    setError(undefined);
    try { write.mutate({ date: parseDate(date), endDate: parseDate(end), startOdometerKm: optionalDecimal.parse(form.startOdometerKm), endOdometerKm: optionalDecimal.parse(form.endOdometerKm), manualDistanceKm: optionalDecimal.parse(form.manualDistanceKm), usageType: form.usageType || null, otherUsageDescription: form.usageType === "Other" ? form.otherUsageDescription || null : null, notes: form.notes || null, confirmOverlap: overlap, confirmManualReplacement: replacement }); }
    catch (issue) { setError(issue instanceof z.ZodError ? "invalid_number" : "invalid_date"); }
  });
  return <Modal title={t(record ? "editDrive" : "capture")} onClose={onClose} pending={write.isPending} wide><form className="space-y-3" onSubmit={submit}>
    <div className="grid sm:grid-cols-2 gap-3"><HistoryDateFields label={t("date")} value={date} onChange={value => { setDate(value); setOverlap(false); }} today={user.today}/><HistoryDateFields label={t("endDate")} value={end} onChange={value => { setEnd(value); setOverlap(false); }} today={user.today}/></div>
    <label className="flex flex-col gap-1 text-sm">{t("usageType")}<select {...register("usageType")} className="select select-bordered w-full"><option value="">{t("unknown")}</option>{usageTypes.map(value => <option key={value} value={value}>{t(`usageTypes.${value}`)}</option>)}</select></label>
    {watch("usageType") === "Other" && <label className="flex flex-col gap-1 text-sm">{t("otherDescription")}<input {...register("otherUsageDescription")} className="input input-bordered w-full"/></label>}
    <div className="grid sm:grid-cols-3 gap-3">{([['startOdometerKm','startOdometer'],['endOdometerKm','endOdometer'],['manualDistanceKm','manualDistance']] as const).map(([field,label]) => <label key={field} className="text-sm">{t(label)}<input {...register(field)} className="input input-bordered w-full mt-1" type="number" min="0" step="any"/></label>)}</div>
    <label className="flex flex-col gap-1 text-sm">{t("notes")}<textarea {...register("notes")} className="textarea textarea-bordered w-full"/></label>
    {error && <p className="alert alert-error" role="alert">{t(`errors.${error}`)}</p>}{write.isError && <ErrorNotice error={write.error}/>}
    {failure?.code === "driving_overlap_confirmation_required" && <label className="flex items-center gap-2"><input type="checkbox" className="checkbox" checked={overlap} onChange={event => setOverlap(event.target.checked)}/>{t("confirmOverlap")}</label>}
    {failure?.code === "manual_distance_replacement_required" && <label className="flex items-center gap-2"><input type="checkbox" className="checkbox" checked={replacement} onChange={event => setReplacement(event.target.checked)}/>{t("confirmManualReplacement")}</label>}
    <FormActions onClose={onClose} pending={write.isPending}/>
  </form></Modal>;
}

export function OwnershipEditor({ vehicleId, record, onClose, onWarnings }: EditorProps<OwnershipEntry>) {
  const { t } = useTranslation("app"); const { user } = useSession();
  const route = `/api/v1/vehicles/${vehicleId}/ownership-periods${record ? `/${record.id}` : ""}`;
  const write = useRecordWrite(route, record?.version, onClose, onWarnings);
  const [from, setFrom] = useState(toDateDraft(record?.from)), [until, setUntil] = useState(toDateDraft(record?.until));
  const [transition, setTransition] = useState<"from" | "to" | "">("");
  const [error, setError] = useState(false);
  const { register, watch, handleSubmit } = useForm({ defaultValues: { status: record?.recordedStatus ?? record?.status ?? "Current", type: record?.type ?? "", otherDescription: record?.otherDescription ?? "" } });
  const failure = write.error instanceof ApiError ? write.error.problem : undefined;
  const submit = handleSubmit(form => { setError(false); try { write.mutate({ from: parseDate(from), until: parseDate(until), status: form.status, type: form.type || null, otherDescription: form.type === "Other" ? form.otherDescription || null : null,
    confirmTransitionFromPeriodId: transition === "from" ? failure?.conflictingPeriodId : null, confirmTransitionToPeriodId: transition === "to" ? failure?.conflictingPeriodId : null }); } catch { setError(true); } });
  return <Modal title={t(record ? "editOwnership" : "addOwnership")} onClose={onClose} pending={write.isPending} wide><form onSubmit={submit} className="space-y-3">
    <div className="grid sm:grid-cols-2 gap-3"><HistoryDateFields label={t("from")} value={from} onChange={value => { setFrom(value); setTransition(""); }} today={user.today}/><HistoryDateFields label={t("until")} value={until} onChange={value => { setUntil(value); setTransition(""); }} today={user.today}/></div>
    <div className="grid sm:grid-cols-2 gap-3"><label className="text-sm">{t("ownershipStatus")}<select {...register("status")} className="select select-bordered w-full mt-1"><option value="Current">{t("status.Current")}</option><option value="Ended">{t("status.Ended")}</option></select></label>
      <label className="text-sm">{t("ownershipType")}<select {...register("type")} className="select select-bordered w-full mt-1"><option value="">{t("unknown")}</option>{ownershipTypes.map(value => <option key={value} value={value}>{t(`ownershipTypes.${value}`)}</option>)}</select></label></div>
    {watch("type") === "Other" && <label className="flex flex-col gap-1 text-sm">{t("otherDescription")}<input {...register("otherDescription")} className="input input-bordered w-full"/></label>}
    {error && <p className="alert alert-error" role="alert">{t("errors.invalid_date")}</p>}{write.isError && <ErrorNotice error={write.error}/>}
    {failure?.code === "ownership_transition_confirmation_required" && <TransitionChoice value={transition} setValue={setTransition}/>}
    <FormActions onClose={onClose} pending={write.isPending}/>
  </form></Modal>;
}

export function ReadingEditor({ vehicleId, periodId, record, onClose, onWarnings }: EditorProps<OdometerReading> & { periodId: string }) {
  const { t } = useTranslation("app"); const { user } = useSession();
  const route = `/api/v1/vehicles/${vehicleId}/ownership-periods/${periodId}/odometer-readings${record ? `/${record.id}` : ""}`;
  const write = useRecordWrite(route, record?.version, onClose, onWarnings);
  const [date, setDate] = useState(toDateDraft(record?.date)); const [error, setError] = useState<string>();
  const { register, handleSubmit } = useForm({ defaultValues: { kilometers: record == null ? "" : String(record.kilometers), kind: record?.kind ?? "Intermediate" } });
  const submit = handleSubmit(form => { setError(undefined); try { const kilometers = optionalDecimal.parse(form.kilometers); if (kilometers === null) throw new Error("invalid_number"); write.mutate({ kilometers, kind: form.kind, date: parseDate(date) }); } catch (issue) { setError(issue instanceof z.ZodError ? "invalid_number" : issue instanceof Error ? issue.message : "invalid_number"); } });
  return <Modal title={t(record ? "editReading" : "addReading")} onClose={onClose} pending={write.isPending}><form className="space-y-3" onSubmit={submit}>
    <label className="flex flex-col gap-1 text-sm">{t("odometer")}<input type="number" min="0" step="any" required className="input input-bordered w-full" {...register("kilometers")}/></label>
    <label className="flex flex-col gap-1 text-sm">{t("readingKind")}<select {...register("kind")} className="select select-bordered w-full">{readingKinds.map(value => <option key={value} value={value}>{t(`readingKinds.${value}`)}</option>)}</select></label><HistoryDateFields label={t("date")} value={date} onChange={setDate} today={user.today}/>
    {error && <p role="alert" className="alert alert-error">{t(`errors.${error}`)}</p>}{write.isError && <ErrorNotice error={write.error}/>}
    <FormActions onClose={onClose} pending={write.isPending}/>
  </form></Modal>;
}

type PlateDraft = { country: string; value: string; existingId?: string };
function makePlateDraft(plate: Plate | undefined, defaultCountry: string): PlateDraft { return { country: plate?.countryCode ?? defaultCountry, value: plate?.displayValue ?? "", existingId: plate?.id }; }
function plateInput(plate: PlateDraft) { if (!plate.value.trim()) throw new Error("plate_required"); return plate.existingId ? { existingId: plate.existingId } : { countryCode: plate.country, displayValue: plate.value }; }
function PlateEditorFields({ draft, setDraft, choices = [] }: { draft: PlateDraft; setDraft: (value: PlateDraft) => void; choices?: Plate[] }) {
  const { t } = useTranslation("app");
  return <div className="space-y-3">{choices.length > 0 && <label className="flex flex-col gap-1 text-sm">{t("chooseKnownPlate")}<select className="select select-bordered w-full" value={draft.existingId ?? ""} onChange={event => { const selected = choices.find(plate => plate.id === event.target.value); setDraft(selected ? makePlateDraft(selected, draft.country) : { ...draft, existingId: undefined }); }}><option value="">{t("newPlate")}</option>{choices.map(plate => <option key={plate.id} value={plate.id}>{plate.countryCode} · {plate.displayValue}</option>)}</select></label>}
    <div className="grid sm:grid-cols-2 gap-3"><CountrySelect value={draft.country} onChange={country => setDraft({ ...draft, country, existingId: undefined })}/><label className="flex flex-col gap-1 text-sm">{t("plate")}<input className="input input-bordered w-full uppercase" required maxLength={128} value={draft.value} onChange={event => setDraft({ ...draft, value: event.target.value, existingId: undefined })}/></label></div>
  </div>;
}

export function PlateAssignmentEditor({ vehicleId, record, onClose, onWarnings, choices }: EditorProps<PlateAssignmentEntry> & { choices: Plate[] }) {
  const { t } = useTranslation("app"); const { user } = useSession();
  const route = `/api/v1/vehicles/${vehicleId}/plate-assignments${record ? `/${record.id}` : ""}`;
  const write = useRecordWrite(route, record?.version, onClose, onWarnings);
  const [plate, setPlate] = useState(makePlateDraft(record?.plate, user.defaultPlateCountryCode ?? "DE"));
  const [from, setFrom] = useState(toDateDraft(record?.validFrom)), [until, setUntil] = useState(toDateDraft(record?.validUntil));
  const [primary, setPrimary] = useState(record?.isPrimary ?? false), [transition, setTransition] = useState<"from" | "to" | "">("");
  const [error, setError] = useState<string>();
  const failure = write.error instanceof ApiError ? write.error.problem : undefined;
  return <Modal title={t(record ? "editAssignment" : "addAssignment")} onClose={onClose} pending={write.isPending} wide><form className="space-y-3" onSubmit={event => {
    event.preventDefault(); setError(undefined); try { const start = parseDate(from); if (!start) throw new Error("plate_assignment_start_required"); write.mutate({ plate: plateInput(plate), validFrom: start, validUntil: parseDate(until), isPrimary: primary, confirmTransitionFromAssignmentId: transition === "from" ? failure?.conflictingAssignmentId : null, confirmTransitionToAssignmentId: transition === "to" ? failure?.conflictingAssignmentId : null }); } catch (issue) { setError(issue instanceof Error ? issue.message : "invalid_date"); }
  }}>
    <PlateEditorFields draft={plate} setDraft={value => { setPlate(value); setTransition(""); }} choices={choices}/><div className="grid sm:grid-cols-2 gap-3"><HistoryDateFields label={t("validFrom")} value={from} onChange={value => { setFrom(value); setTransition(""); }} today={user.today}/><HistoryDateFields label={t("validUntil")} value={until} onChange={value => { setUntil(value); setTransition(""); }} today={user.today}/></div>
    <label className="flex gap-2 items-center"><input type="checkbox" className="checkbox" checked={primary} onChange={event => setPrimary(event.target.checked)}/>{t("mainPlate")}</label>
    {error && <p role="alert" className="alert alert-error">{t(`errors.${error}`, { defaultValue: t("error") })}</p>}{write.isError && <ErrorNotice error={write.error}/>}
    {failure?.code === "plate_transition_confirmation_required" && <TransitionChoice value={transition} setValue={setTransition}/>}
    <FormActions onClose={onClose} pending={write.isPending}/>
  </form></Modal>;
}

export function PlateObservationEditor({ vehicleId, eventId, record, choices, onClose, onWarnings }: EditorProps<PlateObservationEntry> & { eventId: string; choices: Plate[] }) {
  const { t } = useTranslation("app"); const { user } = useSession();
  const route = `/api/v1/vehicles/${vehicleId}/driving-events/${eventId}/plate-observations${record ? `/${record.id}` : ""}`;
  const write = useRecordWrite(route, record?.version, onClose, onWarnings);
  const [plate, setPlate] = useState(makePlateDraft(record?.plate, user.defaultPlateCountryCode ?? "DE"));
  const [error, setError] = useState<string>();
  return <Modal title={t(record ? "editObservation" : "addObservation")} onClose={onClose} pending={write.isPending}><form className="space-y-3" onSubmit={event => { event.preventDefault(); setError(undefined); try { write.mutate(plateInput(plate)); } catch (issue) { setError(issue instanceof Error ? issue.message : "plate_required"); } }}>
    <PlateEditorFields draft={plate} setDraft={setPlate} choices={choices}/>{error && <p role="alert" className="alert alert-error">{t(`errors.${error}`)}</p>}{write.isError && <ErrorNotice error={write.error}/>}
    <FormActions onClose={onClose} pending={write.isPending}/>
  </form></Modal>;
}
