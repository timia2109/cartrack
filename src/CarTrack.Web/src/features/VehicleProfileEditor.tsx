import { useState } from "react";
import { useForm } from "react-hook-form";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { z } from "zod";
import { useTranslation } from "react-i18next";
import { ApiError, useApi, useSession } from "../api";
import { CatalogSearchPanel } from "../CatalogSearchPanel";
import { belongsToGeneration } from "../catalogIdentity";
import type { CatalogModelSummary, ModelDetails } from "../CatalogModelDetailsPanel";
import { HistoryDateFields, parseDate, toDateDraft } from "../components/HistoryDateFields";
import { ErrorNotice } from "../components/Shared";
import { Modal } from "../components/Modal";
import type { VehicleDetail } from "../types";

const texts = ["manufacturerName", "modelName", "vehicleType", "nickname", "generationName", "faceliftName", "seriesCode", "trim", "color", "vin", "hsn", "tsn", "notes"] as const;
const fields = [...texts, "buildYear", "modelYear"] as const;
type Field = typeof fields[number];
type Form = Record<Field,string>;
const requiredNames = z.object({ manufacturerName: z.string().trim().min(1), modelName: z.string().trim().min(1) });
const nullableYear = (text: string) => {
  if (!text.trim()) return null;
  const value = Number(text);
  if (!Number.isInteger(value) || value < 1 || value > 9999) throw new Error("invalid_number");
  return value;
};

export function VehicleProfileEditor({ vehicle, onClose, onSaved, personalOnly = false }: { vehicle: VehicleDetail; onClose: () => void; onSaved: (warnings: string[]) => void; personalOnly?: boolean }) {
  const { t } = useTranslation("app");
  const api = useApi();
  const { user, csrfToken } = useSession();
  const client = useQueryClient();
  const [date, setDate] = useState(toDateDraft(vehicle.firstRegistration));
  const [catalog, setCatalog] = useState(vehicle.catalogModelId ?? "");
  const [generation, setGeneration] = useState(vehicle.catalogGenerationId ?? "");
  const [facelift, setFacelift] = useState(vehicle.catalogFaceliftId ?? "");
  const [year, setYear] = useState(vehicle.catalogModelYearId ?? "");
  const [catalogOpen, setCatalogOpen] = useState(false);
  const [confirmVin, setConfirmVin] = useState(false);
  const [error, setError] = useState<string>();
  const { register, watch, setValue, handleSubmit } = useForm<Form>({ defaultValues: Object.fromEntries(fields.map(field => [field, vehicle[field] == null ? "" : String(vehicle[field])])) as Form });
  const model = useQuery({ queryKey: ["catalog-model", catalog], enabled: !!catalog && !personalOnly, queryFn: ({ signal }) => api.get<ModelDetails>(`/api/v1/catalog/models/${catalog}`, signal) });
  const write = useMutation({ mutationFn: async (body: unknown) => (await api.request<VehicleDetail>(`/api/v1/vehicles/${vehicle.id}`, { method: "PUT", body, version: `"${vehicle.version}"` })).data,
    onSuccess: async result => { client.setQueryData(["vehicle", vehicle.id], result); await client.invalidateQueries(); onSaved(result.warnings); onClose(); } });
  function choose(selected: CatalogModelSummary) {
    setCatalog(selected.id); setGeneration(""); setFacelift(""); setYear(""); setCatalogOpen(false);
    setValue("manufacturerName", selected.manufacturer); setValue("modelName", selected.name); setValue("vehicleType", selected.vehicleType);
  }
  function submit(form: Form) {
    setError(undefined);
    try {
      if (personalOnly) {
        write.mutate({
          ...Object.fromEntries(texts.map(field => [field, vehicle[field] ?? null])),
          nickname: form.nickname.trim() || null, notes: form.notes.trim() || null,
          firstRegistration: vehicle.firstRegistration, buildYear: vehicle.buildYear, modelYear: vehicle.modelYear,
          catalogModelId: vehicle.catalogModelId, catalogGenerationId: vehicle.catalogGenerationId,
          catalogFaceliftId: vehicle.catalogFaceliftId, catalogModelYearId: vehicle.catalogModelYearId,
        });
        return;
      }
      const names = requiredNames.parse(form);
      const profile = Object.fromEntries(texts.map(field => [field, form[field].trim() || null]));
      const modelYear = year ? model.data?.modelYears.find(item => item.id === year)?.year ?? nullableYear(form.modelYear) : nullableYear(form.modelYear);
      write.mutate({ ...profile, ...names, firstRegistration: parseDate(date), buildYear: nullableYear(form.buildYear), modelYear,
        catalogModelId: catalog || null, catalogGenerationId: generation || null, catalogFaceliftId: facelift || null, catalogModelYearId: year || null, confirmHistoricalVin: confirmVin });
    } catch (issue) { setError(issue instanceof z.ZodError ? "manufacturer_model_required" : issue instanceof Error ? issue.message : "invalid_vehicle"); }
  }
  const vin = watch("vin").replace(/\s/g, "").toUpperCase();
  const historicalVin = vin !== (vehicle.vin ?? "") && vin !== "" && !/^[A-HJ-NPR-Z0-9]{17}$/.test(vin);
  const labels: Partial<Record<Field,string>> = { manufacturerName: "manufacturer", modelName: "model", generationName: "generation", faceliftName: "facelift" };
  function input(field: Field) { return <label className="flex flex-col gap-1 text-sm font-medium" key={field}>{t(labels[field] ?? field)}<input {...register(field)} className="input input-bordered w-full" type={field === "buildYear" || field === "modelYear" ? "number" : "text"}/></label>; }
  return <Modal title={t(personalOnly ? "sharing.personalProfile" : "editProfile")} onClose={onClose} pending={write.isPending} wide>
    <form onSubmit={handleSubmit(submit)} className="space-y-4">
      {personalOnly ? input("nickname") : <>
      <div className="flex flex-wrap gap-2"><button className="btn btn-outline btn-sm" type="button" onClick={() => setCatalogOpen(value => !value)}>{t("catalogSearch")}</button>{catalog && <button className="btn btn-ghost btn-sm" type="button" onClick={() => { setCatalog(""); setGeneration(""); setFacelift(""); setYear(""); }}>{t("unlinkCatalog")}</button>}</div>
      {catalogOpen && <CatalogSearchPanel refreshKey={0} onSelectModel={choose}/>}
      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">{fields.filter(field => field !== "notes" && (field !== "modelYear" || !year)).map(input)}</div>
      {catalog && model.data && <div className="grid sm:grid-cols-3 gap-3">
        <label className="text-sm">{t("catalogYear")}<select className="select select-bordered w-full" value={year} onChange={event => setYear(event.target.value)}><option value="">{t("unknown")}</option>{model.data.modelYears.filter(item => item.isActive || item.id === year).map(item => <option value={item.id} key={item.id}>{item.year}</option>)}</select></label>
        <label className="text-sm">{t("generation")}<select className="select select-bordered w-full" value={generation} onChange={event => { setGeneration(event.target.value); setFacelift(""); }}><option value="">{t("unknown")}</option>{model.data.identities.filter(item => item.kind === "generation" && (item.isAvailableForSelection || item.id === generation)).map(item => <option value={item.id} key={item.id}>{item.name}</option>)}</select></label>
        <label className="text-sm">{t("facelift")}<select className="select select-bordered w-full" value={facelift} onChange={event => setFacelift(event.target.value)}><option value="">{t("unknown")}</option>{model.data.identities.filter(item => item.kind === "visual" && (item.isAvailableForSelection || item.id === facelift) && (!generation || belongsToGeneration(model.data!.identities, item.id, generation) || item.id === facelift)).map(item => <option value={item.id} key={item.id}>{item.name}</option>)}</select></label>
      </div>}
      <HistoryDateFields label={t("firstRegistration")} value={date} onChange={setDate} today={user.today}/>
      </>}
      <label className="flex flex-col gap-1 text-sm">{t("notes")}<textarea {...register("notes")} className="textarea textarea-bordered w-full"/></label>
      {!personalOnly && historicalVin && <label className="flex items-center gap-2"><input type="checkbox" className="checkbox" checked={confirmVin} onChange={event => setConfirmVin(event.target.checked)}/>{t("confirmHistoricalVin")}</label>}
      {error && <p className="alert alert-error" role="alert">{t(`errors.${error}`, { defaultValue: t("error") })}</p>}{write.isError && <ErrorNotice error={write.error}/>}
      {write.error instanceof ApiError && write.error.problem.existingVehicleId && <a className="link link-primary" href={`/vehicles/${write.error.problem.existingVehicleId}`}>{t("useExistingVehicle")}</a>}
      <div className="flex justify-end gap-2"><button className="btn" type="button" disabled={write.isPending} onClick={onClose}>{t("cancel")}</button><button className="btn btn-primary" type="submit" disabled={!csrfToken || write.isPending}>{t("save")}</button></div>
    </form>
  </Modal>;
}
