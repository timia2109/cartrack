import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { ApiError, useApi, useSession } from "../api";
import { CountrySelect } from "../components/CountrySelect";
import { HistoryDateFields, parseDate, toDateDraft, type DateDraft } from "../components/HistoryDateFields";
import { Modal } from "../components/Modal";
import { ErrorNotice, Loading } from "../components/Shared";
import { ownershipTypes, type HistoricalDate, type Plate } from "../types";
import { TransitionChoice } from "./HistoryRecordEditors";
import type { RecycleEntry } from "./RecyclePage";

type GroupRecord = { id: string; kind: string; parentId: string | null; profile: Record<string, unknown> };
type Group = { version: string; records: GroupRecord[]; blockedById: string | null };
type PlateDraft = { country: string; value: string; original?: Plate };
type Draft = { id: string; kind: string; original: Record<string, unknown>; vin: string; confirmVin: boolean;
  from: DateDraft; until: DateDraft; status: string; type: string; description: string; plate: PlateDraft; primary: boolean;
  confirmOverlap: boolean; confirmManualReplacement: boolean; transition: "from" | "to" | ""; conflictingId?: string; kilometers: string; readingKind: string };
type Conflict = NonNullable<ApiError["problem"]["conflicts"]>[number];

function initialDraft(record: GroupRecord, conflict: Conflict): Draft {
  const profile = record.profile;
  const plate = profile.plate as Plate | undefined;
  return { id: record.id, kind: record.kind, original: profile, vin: String(profile.vin ?? ""), confirmVin: false,
    from: toDateDraft((profile.from ?? profile.validFrom ?? profile.date) as HistoricalDate | undefined),
    until: toDateDraft((profile.until ?? profile.validUntil ?? profile.endDate) as HistoricalDate | undefined), status: String(profile.status ?? "Current"),
    type: String(profile.type ?? ""), description: String(profile.otherDescription ?? ""), plate: { country: plate?.countryCode ?? "DE", value: plate?.displayValue ?? "", original: plate },
    primary: profile.isPrimary === true, confirmOverlap: false, confirmManualReplacement: false, transition: "", conflictingId: conflict.conflictingId,
    kilometers: String(profile.kilometers ?? ""), readingKind: String(profile.kind ?? "Intermediate") };
}
function plateSelection(draft: PlateDraft) {
  if (!draft.value.trim()) throw new Error("plate_required");
  return draft.original && draft.original.countryCode === draft.country && draft.original.displayValue === draft.value ? { existingId: draft.original.id } : { countryCode: draft.country, displayValue: draft.value };
}
function corrections(drafts: Draft[]) {
  const body: { vin?: unknown; driving: unknown[]; ownership: unknown[]; readings: unknown[]; assignments: unknown[]; observations: unknown[] } = { driving: [], ownership: [], readings: [], assignments: [], observations: [] };
  for (const draft of drafts) {
    const { id, kind, original } = draft;
    switch (kind) {
      case "Vehicle": body.vin = { vin: draft.vin || null, confirmHistoricalVin: draft.confirmVin }; break;
      case "DrivingEvent": body.driving.push({ id, value: { date: parseDate(draft.from), endDate: parseDate(draft.until), startOdometerKm: original.startOdometerKm ?? null, endOdometerKm: original.endOdometerKm ?? null, manualDistanceKm: original.manualDistanceKm ?? null, usageType: original.usageType ?? null, otherUsageDescription: original.otherUsageDescription ?? null, notes: original.notes ?? null, confirmOverlap: draft.confirmOverlap, confirmManualReplacement: draft.confirmManualReplacement } }); break;
      case "OwnershipPeriod": body.ownership.push({ id, value: { from: parseDate(draft.from), until: parseDate(draft.until), status: draft.status, type: draft.type || null, otherDescription: draft.type === "Other" ? draft.description || null : null, confirmTransitionFromPeriodId: draft.transition === "from" ? draft.conflictingId : null, confirmTransitionToPeriodId: draft.transition === "to" ? draft.conflictingId : null } }); break;
      case "OdometerReading": {
        const kilometers = Number(draft.kilometers); if (!draft.kilometers.trim() || !Number.isFinite(kilometers) || kilometers < 0) throw new Error("invalid_number");
        body.readings.push({ id, value: { kilometers, kind: draft.readingKind, date: parseDate(draft.from) } }); break;
      }
      case "PlateAssignment": {
        const from = parseDate(draft.from); if (!from) throw new Error("plate_assignment_start_required");
        body.assignments.push({ id, value: { plate: plateSelection(draft.plate), validFrom: from, validUntil: parseDate(draft.until), isPrimary: draft.primary, confirmTransitionFromAssignmentId: draft.transition === "from" ? draft.conflictingId : null, confirmTransitionToAssignmentId: draft.transition === "to" ? draft.conflictingId : null } }); break;
      }
      case "PlateObservation": body.observations.push({ id, value: plateSelection(draft.plate) }); break;
    }
  }
  return body;
}

function CorrectionFields({ draft, conflicts, onChange }: { draft: Draft; conflicts: Conflict[]; onChange: (draft: Draft) => void }) {
  const { t } = useTranslation("app"); const { user } = useSession();
  const patch = (change: Partial<Draft>) => onChange({ ...draft, ...change });
  const hasTransition = conflicts.some(conflict => conflict.code.endsWith("transition_confirmation_required"));
  const dateFields = (fromLabel: string, untilLabel?: string) => <div className="grid sm:grid-cols-2 gap-3"><HistoryDateFields label={fromLabel} value={draft.from} onChange={from => patch({ from, transition: "", confirmOverlap: false })} today={user.today}/>{untilLabel && <HistoryDateFields label={untilLabel} value={draft.until} onChange={until => patch({ until, transition: "", confirmOverlap: false })} today={user.today}/>}</div>;
  const plateFields = <div className="grid sm:grid-cols-2 gap-3"><CountrySelect value={draft.plate.country} onChange={country => patch({ plate: { ...draft.plate, country }, transition: "" })}/><label className="flex flex-col gap-1 text-sm">{t("plate")}<input className="input input-bordered w-full" value={draft.plate.value} onChange={event => patch({ plate: { ...draft.plate, value: event.target.value }, transition: "" })} maxLength={128}/></label></div>;
  return <section className="rounded-lg border border-base-300 p-3 space-y-3"><h3 className="font-semibold">{t(`recycleKinds.${draft.kind}`)}</h3>
    {conflicts.map((item,index) => <p key={`${item.code}-${index}`} className="text-sm text-error">{t(`errors.${item.code}`, { defaultValue: t("error") })}</p>)}
    {draft.kind === "Vehicle" && <><label className="flex flex-col gap-1 text-sm">{t("vin")}<input className="input input-bordered w-full" value={draft.vin} onChange={event => patch({ vin: event.target.value, confirmVin: false })}/></label><p className="text-xs opacity-70">{t("vinCorrectionHint")}</p>{draft.vin.trim() && <label className="flex items-center gap-2 text-sm"><input type="checkbox" className="checkbox" checked={draft.confirmVin} onChange={event => patch({ confirmVin: event.target.checked })}/>{t("confirmHistoricalVin")}</label>}</>}
    {draft.kind === "DrivingEvent" && <>{dateFields(t("date"), t("endDate"))}<label className="flex gap-2 items-center"><input type="checkbox" className="checkbox" checked={draft.confirmOverlap} onChange={event => patch({ confirmOverlap: event.target.checked })}/>{t("confirmOverlap")}</label><label className="flex gap-2 items-center"><input type="checkbox" className="checkbox" checked={draft.confirmManualReplacement} onChange={event => patch({ confirmManualReplacement: event.target.checked })}/>{t("confirmManualReplacement")}</label></>}
    {draft.kind === "OwnershipPeriod" && <>{dateFields(t("from"), t("until"))}<div className="grid sm:grid-cols-2 gap-3"><label className="text-sm">{t("ownershipStatus")}<select className="select select-bordered w-full" value={draft.status} onChange={event => patch({status:event.target.value})}><option value="Current">{t("status.Current")}</option><option value="Ended">{t("status.Ended")}</option></select></label><label className="text-sm">{t("ownershipType")}<select className="select select-bordered w-full" value={draft.type} onChange={event => patch({type:event.target.value})}><option value="">{t("unknown")}</option>{ownershipTypes.map(value => <option key={value} value={value}>{t(`ownershipTypes.${value}`)}</option>)}</select></label></div>{draft.type === "Other" && <label className="text-sm">{t("otherDescription")}<input className="input input-bordered w-full" value={draft.description} onChange={event => patch({description:event.target.value})}/></label>}</>}
    {draft.kind === "OdometerReading" && <>{dateFields(t("date"))}<label className="flex flex-col text-sm">{t("odometer")}<input type="number" min="0" className="input input-bordered w-full" value={draft.kilometers} onChange={event => patch({kilometers:event.target.value})}/></label><label className="text-sm">{t("readingKind")}<select className="select select-bordered w-full" value={draft.readingKind} onChange={event => patch({readingKind:event.target.value})}>{["Takeover","Intermediate","Return"].map(value => <option value={value} key={value}>{t(`readingKinds.${value}`)}</option>)}</select></label></>}
    {draft.kind === "PlateAssignment" && <>{plateFields}{dateFields(t("validFrom"), t("validUntil"))}<label className="flex items-center gap-2"><input className="checkbox" type="checkbox" checked={draft.primary} onChange={event => patch({primary:event.target.checked})}/>{t("mainPlate")}</label></>}
    {draft.kind === "PlateObservation" && plateFields}
    {hasTransition && <TransitionChoice value={draft.transition} setValue={transition => patch({ transition })}/>}
  </section>;
}

export function RestorationDialog({ entry, onClose }: { entry: RecycleEntry; onClose: () => void }) {
  const { t } = useTranslation("app"); const api = useApi(); const client = useQueryClient();
  const route = `/api/v1/recycle-bin/${entry.vehicleId}/${entry.kind}/${entry.id}`;
  const [drafts, setDrafts] = useState<Draft[]>([]), [validation, setValidation] = useState<string>();
  const details = useQuery({ queryKey: ["restore-details", entry.id], queryFn: ({ signal }) => api.request<Group>(route, { signal }), staleTime: 0 });
  const write = useMutation({ mutationFn: async (body: unknown) => api.request(route + "/restore", { method: "POST", version: details.data?.version ?? undefined, body }),
    onSuccess: async () => { await client.invalidateQueries(); onClose(); }, onError: error => {
      if (!(error instanceof ApiError) || !error.problem.conflicts) return;
      setDrafts(current => {
        const next = [...current];
        for (const conflict of error.problem.conflicts!) {
          if (conflict.code === "restore_parent_first" || conflict.kind === "VehicleImage") continue;
          const previous = next.findIndex(draft => draft.id === conflict.id);
          if (previous >= 0) {
            if (next[previous]!.conflictingId !== conflict.conflictingId) next[previous] = { ...next[previous]!, conflictingId: conflict.conflictingId, transition: "" };
          } else {
            const record = details.data?.data.records.find(row => row.id === conflict.id && row.kind === conflict.kind);
            if (record) next.push(initialDraft(record, conflict));
          }
        }
        return next;
      });
    } });
  const conflicts = write.error instanceof ApiError ? write.error.problem.conflicts ?? [] : [];
  return <Modal title={t("restore")} onClose={onClose} pending={write.isPending} wide><form className="space-y-4" onSubmit={event => {
    event.preventDefault(); setValidation(undefined); try { write.mutate(corrections(drafts)); } catch (issue) { setValidation(issue instanceof Error ? issue.message : "invalid_restore_correction"); }
  }}>
    <p>{entry.manufacturerName} {entry.modelName}</p><p>{t("restoreDescription")}</p>
    {details.isPending ? <Loading/> : details.isError ? <ErrorNotice error={details.error} retry={() => void details.refetch()}/> : <ul className="text-sm space-y-1">{Object.entries(entry.counts).filter(([,count]) => count > 0).map(([field,count]) => <li key={field}>{t(`counts.${field}`)}: {count}</li>)}</ul>}
    {validation && <p role="alert" className="alert alert-error">{t(`errors.${validation}`, { defaultValue: t("error") })}</p>}
    {write.isError && <ErrorNotice error={write.error}/>}
    {drafts.map(draft => <CorrectionFields key={draft.id} draft={draft} conflicts={conflicts.filter(conflict => conflict.id === draft.id)} onChange={value => setDrafts(current => current.map(item => item.id === value.id ? value : item))}/>)}
    {conflicts.filter(conflict => !drafts.some(draft => draft.id === conflict.id)).map((conflict,index) => <p key={index} className="text-sm text-error">{t(`errors.${conflict.code}`, {defaultValue:t("error")})}</p>)}
    <div className="flex justify-end gap-2"><button className="btn" type="button" disabled={write.isPending} onClick={onClose}>{t("cancel")}</button><button type="submit" className="btn btn-primary" disabled={write.isPending || !details.data?.version || !!details.data?.data.blockedById}>{t("restore")}</button></div>
  </form></Modal>;
}
