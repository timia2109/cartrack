import { useState } from "react";
import { useForm } from "react-hook-form";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useLocation, useNavigate } from "react-router";
import { useTranslation } from "react-i18next";
import { z } from "zod";
import { CheckCircle, Plus, Search } from "lucide-react";
import { ApiError, useApi, useSession } from "../api";
import { CatalogSearchPanel } from "../CatalogSearchPanel";
import { belongsToGeneration } from "../catalogIdentity";
import { TransitionChoice } from "./HistoryRecordEditors";
import type { CatalogModelSummary, ModelDetails } from "../CatalogModelDetailsPanel";
import { CountrySelect } from "../components/CountrySelect";
import { emptyDate, fromIsoDate, HistoryDateFields, parseDate, type DateDraft } from "../components/HistoryDateFields";
import { ErrorNotice, Loading, PageTitle } from "../components/Shared";
import { dateBounds, formatDate } from "../format";
import { ownershipTypes, usageTypes, type HistoricalDate, type OwnershipEntry, type Plate, type VehicleSummary } from "../types";

const fields = z.object({ manufacturerName: z.string().trim(), modelName: z.string().trim(), vehicleType: z.string().trim(), vin: z.string(), plate: z.string().max(128),
  modelYear: z.string(), buildYear: z.string(), manualDistanceKm: z.string(), startOdometerKm: z.string(), endOdometerKm: z.string(),
  usageType: z.string(), otherDescription: z.string(), notes: z.string(), ownershipStatus: z.enum(["Current", "Ended"]), ownershipType: z.string() });
type Form = z.infer<typeof fields>;
type Candidate = { vehicle: VehicleSummary; plate: Plate; assignmentId?: string; observationId?: string; validFrom?: HistoricalDate; validUntil?: HistoricalDate; date?: HistoricalDate; endDate?: HistoricalDate; exactPlateIdentity?: boolean; confirmedTransitionDay?: boolean };
type Lookup = { vinVehicle: VehicleSummary | null; confirmed: Candidate[]; earlier: Candidate[]; possible: Candidate[]; undated: Candidate[]; observations: Candidate[] };
type CaptureResult = { vehicleId: string; drivingEventId: string | null; ownershipPeriodId: string | null; warnings: string[] };
const categories = ["confirmed", "earlier", "possible", "undated", "observations"] as const;

function optionalNumber(text: string, integer = false): number | null {
  if (!text.trim()) return null;
  const value = Number(text);
  if (!Number.isFinite(value) || value < 0 || integer && (!Number.isInteger(value) || value < 1 || value > 9999)) throw new Error("invalid_number");
  return value;
}

type CaptureNavigation = {
  mode?: "driving" | "ownership";
  existingVehicleId?: string;
  existingVehicle?: { id?: string }; // History entries from older clients may contain a snapshot.
  catalogModel?: CatalogModelSummary;
};

export function CapturePage({ catalogRefresh }: { catalogRefresh: number }) {
  const api = useApi();
  const state = useLocation().state as CaptureNavigation | null;
  const id = state?.existingVehicleId ?? state?.existingVehicle?.id;
  const selected = useQuery({ queryKey: ["capture-vehicle", id], enabled: !!id,
    queryFn: ({ signal }) => api.get<VehicleSummary>(`/api/v1/vehicles/${encodeURIComponent(id!)}`, signal) });
  if (id && selected.isPending) return <Loading/>;
  if (id && selected.isError) return <ErrorNotice error={selected.error} retry={() => void selected.refetch()}/>;
  return <CaptureForm catalogRefresh={catalogRefresh} state={state} initialVehicle={selected.data}/>;
}

function CaptureForm({ catalogRefresh, state, initialVehicle }: { catalogRefresh: number; state: CaptureNavigation | null; initialVehicle?: VehicleSummary }) {
  const { t, i18n } = useTranslation("app");
  const api = useApi();
  const { user, csrfToken } = useSession();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [mode, setMode] = useState(state?.mode ?? "driving");
  const [existing, setExisting] = useState<VehicleSummary | undefined>(initialVehicle);
  const [model, setModel] = useState<CatalogModelSummary | undefined>(state?.catalogModel);
  const [catalogOpen, setCatalogOpen] = useState(false);
  const [date, setDate] = useState<DateDraft>(fromIsoDate(user.today));
  const [endDate, setEndDate] = useState<DateDraft>(emptyDate);
  const [country, setCountry] = useState(user.defaultPlateCountryCode ?? "DE");
  const [plateMode, setPlateMode] = useState<"observation" | "assignment" | "none">(mode === "ownership" ? "assignment" : "observation");
  const [validFrom, setValidFrom] = useState<DateDraft>(emptyDate);
  const [validUntil, setValidUntil] = useState<DateDraft>(emptyDate);
  const [plateId, setPlateId] = useState<string>();
  const [primary, setPrimary] = useState(false);
  const [generation, setGeneration] = useState("");
  const [facelift, setFacelift] = useState("");
  const [catalogYear, setCatalogYear] = useState("");
  const [confirmVin, setConfirmVin] = useState(false);
  const [confirmOverlap, setConfirmOverlap] = useState(false);
  const [confirmDistance, setConfirmDistance] = useState(false);
  const [ownershipTransition, setOwnershipTransition] = useState<"from" | "to" | "">("");
  const [plateTransition, setPlateTransition] = useState<"from" | "to" | "">("");
  const [validationError, setValidationError] = useState<string>();
  const { register, handleSubmit, watch, setValue, getValues } = useForm<Form>({ defaultValues: {
    manufacturerName: model?.manufacturer ?? "", modelName: model?.name ?? "", vehicleType: model?.vehicleType ?? "", vin: "", plate: "", modelYear: "", buildYear: "",
    manualDistanceKm: "", startOdometerKm: "", endOdometerKm: "", usageType: "", otherDescription: "", notes: "", ownershipStatus: "Current", ownershipType: "",
  }});
  const details = useQuery({ queryKey: ["catalog-model", model?.id], enabled: !!model,
    queryFn: ({ signal }) => api.get<ModelDetails>(`/api/v1/catalog/models/${model!.id}`, signal) });
  const ownershipHint = useQuery({ queryKey: ["capture-ownership-hint", existing?.id], enabled: !!existing && mode === "driving",
    queryFn: ({ signal }) => api.get<{ periods: OwnershipEntry[] }>(`/api/v1/vehicles/${existing!.id}/ownership-periods?page=1&limit=100`, signal) });
  const suggestsOwnVehicle = (() => {
    try {
      const start = parseDate(date), end = parseDate(endDate) ?? start;
      if (!start || !end || !ownershipHint.data) return false;
      const [earliest] = dateBounds(start), [,latest] = dateBounds(end);
      const today = parseDate(fromIsoDate(user.today));
      return ownershipHint.data.periods.some(period => {
        if (today && start.year === today.year && start.month === today.month && start.day === today.day && latest === earliest && period.status === "Current") return true;
        return !!period.from && dateBounds(period.from)[1] <= earliest && (period.until ? dateBounds(period.until)[0] >= latest : period.recordedStatus === "Current");
      });
    } catch { return false; }
  })();
  const candidates = useMutation({ mutationFn: async () => {
    const form = getValues();
    return (await api.request<Lookup>("/api/v1/vehicles/lookup", { method: "POST", body: { vin: form.vin || null, plate: form.plate || null, countryCode: country, date: parseDate(date) } })).data;
  }});
  const saved = useMutation({ mutationFn: async (body: unknown) => (await api.request<CaptureResult>("/api/v1/vehicles/capture", { method: "POST", body })).data,
    onSuccess: async result => { await queryClient.invalidateQueries(); navigate(`/vehicles/${result.vehicleId}`, { state: { warnings: result.warnings } }); } });
  const language = i18n.resolvedLanguage ?? "en";
  const normalizedVin = watch("vin").replace(/\s/g, "").toUpperCase();
  const historicalVin = normalizedVin.length > 0 && !/^[A-HJ-NPR-Z0-9]{17}$/.test(normalizedVin);
  const plateValue = watch("plate");
  const selectedBuildYear = watch("buildYear");
  const matchingIdentities = details.data?.identities.filter(identity => identity.isAvailableForSelection && (!selectedBuildYear || !identity.years?.length || identity.years.includes(Number(selectedBuildYear)))) ?? [];
  function selectModel(selected: CatalogModelSummary) {
    setExisting(undefined); setModel(selected); setCatalogOpen(false); setGeneration(""); setFacelift(""); setCatalogYear("");
    setValue("manufacturerName", selected.manufacturer); setValue("modelName", selected.name); setValue("vehicleType", selected.vehicleType);
  }
  function selectExisting(vehicle: VehicleSummary, candidate?: Candidate) {
    setExisting(vehicle); setModel(undefined); setPlateId(candidate?.plate.id); setConfirmOverlap(false); setOwnershipTransition(""); setPlateTransition("");
  }
  function changeMode(value: "driving" | "ownership") { setMode(value); setPlateMode(value === "driving" ? "observation" : "assignment"); setValidationError(undefined); }
  function resetLookup() { setPlateId(undefined); setPlateTransition(""); candidates.reset(); }
  function submit(form: Form) {
    setValidationError(undefined);
    try {
      const parsed = fields.parse(form);
      if (!existing && (!parsed.manufacturerName || !parsed.modelName)) throw new Error("manufacturer_model_required");
      const start = parseDate(date), end = parseDate(endDate);
      const plate = plateValue.trim() ? plateId ? { existingId: plateId } : { countryCode: country, displayValue: plateValue } : null;
      const newVehicle = existing ? null : { manufacturerName: parsed.manufacturerName, modelName: parsed.modelName, vehicleType: parsed.vehicleType || null,
        vin: parsed.vin || null, confirmHistoricalVin: confirmVin, catalogModelId: model?.id ?? null, catalogGenerationId: generation || null, catalogFaceliftId: facelift || null,
        catalogModelYearId: catalogYear || null, modelYear: catalogYear ? details.data?.modelYears.find(year => year.id === catalogYear)?.year : optionalNumber(parsed.modelYear, true), buildYear: optionalNumber(parsed.buildYear, true) };
      const driving = mode === "driving" ? { date: start, endDate: end, startOdometerKm: optionalNumber(parsed.startOdometerKm), endOdometerKm: optionalNumber(parsed.endOdometerKm),
        manualDistanceKm: optionalNumber(parsed.manualDistanceKm), usageType: parsed.usageType || null, otherUsageDescription: parsed.usageType === "Other" ? parsed.otherDescription || null : null, notes: parsed.notes || null,
        confirmOverlap, confirmManualReplacement: confirmDistance } : null;
      const ownership = mode === "ownership" ? { from: start, until: end, status: parsed.ownershipStatus, type: parsed.ownershipType || null,
        otherDescription: parsed.ownershipType === "Other" ? parsed.otherDescription || null : null, confirmTransitionFromPeriodId: ownershipTransition === "from" ? failure?.conflictingPeriodId : null, confirmTransitionToPeriodId: ownershipTransition === "to" ? failure?.conflictingPeriodId : null } : null;
      const assignmentStart = plate && plateMode === "assignment" ? parseDate(validFrom) : null;
      if (plate && plateMode === "assignment" && !assignmentStart) throw new Error("plate_assignment_start_required");
      const assignment = plate && plateMode === "assignment" ? { plate, validFrom: assignmentStart, validUntil: parseDate(validUntil), isPrimary: primary, confirmTransitionFromAssignmentId: plateTransition === "from" ? failure?.conflictingAssignmentId : null, confirmTransitionToAssignmentId: plateTransition === "to" ? failure?.conflictingAssignmentId : null } : null;
      saved.mutate({ existingVehicleId: existing?.id ?? null, newVehicle, driving, ownership, assignment, observation: plateMode === "observation" ? plate : null });
    } catch (error) { setValidationError(error instanceof z.ZodError ? "invalid_vehicle_capture" : error instanceof Error ? error.message : "invalid_vehicle_capture"); }
  }
  const failure = saved.error instanceof ApiError ? saved.error.problem : undefined;
  function label(name: keyof Form, title: string, type = "text") { return <label className="flex flex-col gap-1 text-sm font-medium">{title}<input {...register(name)} className="input input-bordered w-full" type={type} min={type === "number" ? 0 : undefined} step={type === "number" ? "any" : undefined} readOnly={!!model && ["manufacturerName", "modelName", "vehicleType"].includes(name)}/></label>; }
  function select(name: "usageType" | "ownershipType" | "ownershipStatus", title: string, options: readonly string[], prefix: string, nullable = true) { return <label className="flex flex-col gap-1 text-sm font-medium">{title}<select {...register(name)} className="select select-bordered w-full">{nullable && <option value="">{t("unknown")}</option>}{options.map(value => <option value={value} key={value}>{t(`${prefix}.${value}`)}</option>)}</select></label>; }
  return <>
    <PageTitle title={t("capture")}/>
    <form onSubmit={handleSubmit(submit)} className="space-y-5 max-w-4xl">
      <div className="join" role="group" aria-label={t("captureMode")}><button type="button" aria-pressed={mode === "driving"} className={`join-item btn ${mode === "driving" ? "btn-primary" : "btn-ghost border-base-300"}`} onClick={() => changeMode("driving")}>{t("driving")}</button><button type="button" aria-pressed={mode === "ownership"} className={`join-item btn ${mode === "ownership" ? "btn-primary" : "btn-ghost border-base-300"}`} onClick={() => changeMode("ownership")}>{t("ownership")}</button></div>
      <section className="rounded-box border border-base-300 bg-base-100 p-4 sm:p-5 space-y-4">
        <h2 className="text-lg font-semibold">{t("captureWhen")}</h2><div className="grid sm:grid-cols-2 gap-3"><HistoryDateFields label={t(mode === "driving" ? "date" : "from")} value={date} onChange={value => { setDate(value); setConfirmOverlap(false); setOwnershipTransition(""); candidates.reset(); }} today={user.today}/><HistoryDateFields label={t(mode === "driving" ? "endDate" : "until")} value={endDate} onChange={value => { setEndDate(value); setConfirmOverlap(false); setOwnershipTransition(""); }} today={user.today}/></div>
      </section>
      <section className="rounded-box border border-base-300 bg-base-100 p-4 sm:p-5 space-y-4">
        <h2 className="text-lg font-semibold">{t("identifyVehicle")}</h2>
        <div className="grid sm:grid-cols-2 gap-3"><label className="flex flex-col gap-1 text-sm font-medium">{t("vin")}<input {...register("vin", { onChange: resetLookup })} className="input input-bordered w-full uppercase" /></label><CountrySelect value={country} onChange={value => { setCountry(value); resetLookup(); }}/>
          <label className="flex flex-col gap-1 text-sm font-medium">{t("plate")}<input {...register("plate", { onChange: resetLookup })} className="input input-bordered w-full uppercase" maxLength={128}/></label>
          <div className="flex items-end"><button type="button" className="btn btn-outline w-full" disabled={!csrfToken || (!watch("vin").trim() && !plateValue.trim()) || candidates.isPending} onClick={() => candidates.mutate()}><Search size={17}/>{t("findKnownVehicle")}</button></div>
        </div>
        {candidates.isPending && <Loading/>}{candidates.isError && <ErrorNotice error={candidates.error}/>}
        {candidates.data && <div className="space-y-3">
          {candidates.data.vinVehicle && <div className="rounded-lg border border-primary p-3"><p className="text-xs text-primary font-medium">{t("vinMatch")}</p><button className="btn btn-ghost w-full justify-start" type="button" onClick={() => selectExisting(candidates.data!.vinVehicle!)}>{candidates.data.vinVehicle.manufacturerName} {candidates.data.vinVehicle.modelName}</button></div>}
          {categories.map(category => candidates.data![category].length > 0 && <div key={category}><h3 className="text-sm font-semibold">{t(`lookup.${category}`)}</h3><div className="divide-y divide-base-300">{candidates.data![category].map(candidate => <button key={candidate.assignmentId ?? candidate.observationId} type="button" className="block w-full text-left py-2 hover:bg-base-200 rounded" onClick={() => selectExisting(candidate.vehicle, candidate)}><strong>{candidate.vehicle.manufacturerName} {candidate.vehicle.modelName}</strong> · {candidate.plate.displayValue}<span className="block text-sm opacity-75">{formatDate(candidate.validFrom ?? candidate.date, language, t("unknown"))}{candidate.validUntil || candidate.endDate ? ` – ${formatDate(candidate.validUntil ?? candidate.endDate, language, t("unknown"))}` : ""}{candidate.confirmedTransitionDay ? ` · ${t("confirmedTransition")}` : ""}{candidate.exactPlateIdentity === false ? ` · ${t("plateUncertain")}` : ""}</span></button>)}</div></div>)}
          {!candidates.data.vinVehicle && categories.every(category => candidates.data![category].length === 0) && <p>{t("noResults")}</p>}
        </div>}
        {existing ? <div className="flex flex-wrap gap-2 items-center justify-between bg-base-200 rounded-lg p-3"><span className="flex items-center gap-2"><CheckCircle className="text-primary" size={19}/><strong>{existing.manufacturerName} {existing.modelName}</strong></span><button type="button" className="btn btn-sm" onClick={() => { setExisting(undefined); setPlateId(undefined); }}>{t("newVehicle")}</button></div> : <>
          <div className="flex gap-2 flex-wrap"><button type="button" className="btn btn-outline" onClick={() => setCatalogOpen(value => !value)}>{t("catalogSearch")}</button>{model && <button type="button" className="btn btn-ghost" onClick={() => { setModel(undefined); setGeneration(""); setFacelift(""); setCatalogYear(""); }}>{t("manualEntry")}</button>}</div>
          {catalogOpen && <CatalogSearchPanel refreshKey={catalogRefresh} onSelectModel={selectModel}/>}
          <div className="grid sm:grid-cols-2 gap-3">{label("manufacturerName", t("manufacturer"))}{label("modelName", t("model"))}{label("vehicleType", t("vehicleType"))}{label("buildYear", t("buildYear"), "number")}{!catalogYear && label("modelYear", t("modelYear"), "number")}</div>
          {model && details.data && <div className="grid sm:grid-cols-3 gap-3">
            <label className="flex flex-col gap-1 text-sm">{t("catalogYear")}<select className="select select-bordered w-full" value={catalogYear} onChange={event => setCatalogYear(event.target.value)}><option value="">{t("unknown")}</option>{details.data.modelYears.filter(year => year.isActive).map(year => <option value={year.id} key={year.id}>{year.year}</option>)}</select></label>
            <label className="flex flex-col gap-1 text-sm">{t("generation")}<select className="select select-bordered w-full" value={generation} onChange={event => { setGeneration(event.target.value); setFacelift(""); }}><option value="">{t("unknown")}</option>{matchingIdentities.filter(identity => identity.kind === "generation").map(identity => <option value={identity.id} key={identity.id}>{identity.name}</option>)}</select></label>
            <label className="flex flex-col gap-1 text-sm">{t("facelift")}<select className="select select-bordered w-full" value={facelift} onChange={event => setFacelift(event.target.value)}><option value="">{t("unknown")}</option>{matchingIdentities.filter(identity => identity.kind === "visual" && (!generation || belongsToGeneration(details.data!.identities, identity.id, generation))).map(identity => <option value={identity.id} key={identity.id}>{identity.name}</option>)}</select></label>
          </div>}
          {historicalVin && <label className="flex gap-2 items-center text-sm"><input className="checkbox checkbox-primary" type="checkbox" checked={confirmVin} onChange={event => setConfirmVin(event.target.checked)}/>{t("confirmHistoricalVin")}</label>}
        </>}
      </section>
      <section className="rounded-box border border-base-300 bg-base-100 p-4 sm:p-5 space-y-4"><h2 className="text-lg font-semibold">{t(mode === "driving" ? "driving" : "ownership")}</h2>
        <div className="grid sm:grid-cols-2 gap-3">{mode === "driving" ? <>{select("usageType", t("usageType"), usageTypes, "usageTypes")}{label("manualDistanceKm", t("manualDistance"), "number")}{label("startOdometerKm", t("startOdometer"), "number")}{label("endOdometerKm", t("endOdometer"), "number")}</> : <>{select("ownershipStatus", t("ownershipStatus"), ["Current", "Ended"], "status", false)}{select("ownershipType", t("ownershipType"), ownershipTypes, "ownershipTypes")}</>}
          {mode === "driving" && suggestsOwnVehicle && !watch("usageType") && <button className="btn btn-outline btn-sm self-end" type="button" onClick={() => setValue("usageType", "OwnVehicle")}>{t("suggestOwnVehicle")}</button>}{watch(mode === "driving" ? "usageType" : "ownershipType") === "Other" && label("otherDescription", t("otherDescription"))}{mode === "driving" && <label className="flex flex-col gap-1 text-sm sm:col-span-2">{t("notes")}<textarea {...register("notes")} className="textarea textarea-bordered w-full"/></label>}</div>
      </section>
      {plateValue.trim() && <section className="rounded-box border border-base-300 bg-base-100 p-4 sm:p-5 space-y-3"><h2 className="text-lg font-semibold">{t("plate")}</h2><label className="flex flex-col gap-1 text-sm">{t("plateUsage")}<select className="select select-bordered w-full" value={plateMode} onChange={event => setPlateMode(event.target.value as typeof plateMode)}>{mode === "driving" && <option value="observation">{t("plateObservation")}</option>}<option value="assignment">{t("plateAssignment")}</option><option value="none">{t("omitPlate")}</option></select></label>
        {plateMode === "assignment" && <><div className="grid sm:grid-cols-2 gap-3"><HistoryDateFields label={t("validFrom")} value={validFrom} onChange={value => { setValidFrom(value); setPlateTransition(""); }} today={user.today}/><HistoryDateFields label={t("validUntil")} value={validUntil} onChange={value => { setValidUntil(value); setPlateTransition(""); }} today={user.today}/></div><label className="flex gap-2 items-center"><input type="checkbox" className="checkbox" checked={primary} onChange={event => setPrimary(event.target.checked)}/>{t("mainPlate")}</label></>}
      </section>}
      {validationError && <p role="alert" className="alert alert-error">{t(`errors.${validationError}`, { defaultValue: t("error") })}</p>}
      {saved.isError && <ErrorNotice error={saved.error}/>}
      {failure?.existingVehicleId && <button type="button" className="btn btn-outline" onClick={async () => { try { selectExisting(await api.get<VehicleSummary>(`/api/v1/vehicles/${failure.existingVehicleId}`)); saved.reset(); } catch { setValidationError("invalid_vehicle_capture"); } }}>{t("useExistingVehicle")}</button>}
      {failure?.code === "driving_overlap_confirmation_required" && <label className="flex items-center gap-2"><input type="checkbox" className="checkbox" checked={confirmOverlap} onChange={event => setConfirmOverlap(event.target.checked)}/>{t("confirmOverlap")}</label>}
      {failure?.code === "manual_distance_replacement_required" && <label className="flex items-center gap-2"><input type="checkbox" className="checkbox" checked={confirmDistance} onChange={event => setConfirmDistance(event.target.checked)}/>{t("confirmManualReplacement")}</label>}
      {failure?.code === "ownership_transition_confirmation_required" && failure.conflictingPeriodId && <TransitionChoice value={ownershipTransition} setValue={setOwnershipTransition}/>}
      {failure?.code === "plate_transition_confirmation_required" && failure.conflictingAssignmentId && <TransitionChoice value={plateTransition} setValue={setPlateTransition}/>}
      <div className="flex justify-end"><button type="submit" className="btn btn-primary" disabled={!csrfToken || saved.isPending}><Plus size={19}/>{saved.isPending ? t("saving") : t("save")}</button></div>
    </form>
  </>;
}
