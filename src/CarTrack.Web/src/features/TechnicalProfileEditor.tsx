import { useState } from "react";
import { useForm } from "react-hook-form";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { z } from "zod";
import { useApi, useSession } from "../api";
import { Modal } from "../components/Modal";
import { ErrorNotice } from "../components/Shared";
import { formatNumber } from "../format";

export type TechnicalDetails = { version: string; profile: Record<string, unknown> };
const categories = {
  powertrainType: ["combustion", "batteryElectric", "mildHybrid", "fullHybrid", "plugInHybrid", "rangeExtender", "fuelCell", "other"],
  transmission: ["manual", "automatic", "dualClutch", "automatedManual", "continuouslyVariable", "singleSpeed", "other"],
  driveType: ["frontWheelDrive", "rearWheelDrive", "allWheelDrive", "partTimeFourWheelDrive", "other"],
  energySources: ["gasoline", "diesel", "electricity", "lpg", "cng", "hydrogen", "ethanol", "other"],
} as const;
const counts = ["cylinders", "gearCount", "doorCount", "seatCount"] as const;
const measurements = ["displacementCc", "powerKw", "torqueNm", "batteryCapacityKWh", "electricRangeKm", "chargingPowerKw", "topSpeedKmh", "acceleration0To100KmhSeconds", "lengthMm", "widthMm", "heightMm", "wheelbaseMm", "curbWeightKg", "grossVehicleWeightRatingKg"] as const;
const textFields = ["engineCode", "bodyStyle", "otherPowertrainDescription", "otherTransmissionDescription", "otherDriveDescription", "otherEnergySourceDescription"] as const;
const allFields = [...counts, ...measurements, ...textFields, "powertrainType", "transmission", "driveType"] as const;
type Field = typeof allFields[number];
type Form = Record<Field,string> & { energySources: string[] };
const optionalDecimal = z.string().transform(value => value.trim() === "" ? null : Number(value)).refine(value => value === null || Number.isFinite(value) && value >= 0);
const optionalCount = optionalDecimal.refine(value => value === null || Number.isInteger(value));
const PS_TO_KW = 0.73549875;

export function categoryName(value: string) { return value ? value[0]!.toUpperCase() + value.slice(1) : value; }
export function convertedMetric(field: string, value: number, language: string) {
  if (field === "powerKw") return `${formatNumber(value, language, "—")} kW / ${formatNumber(value / PS_TO_KW, language, "—")} PS`;
  if (field === "displacementCc") return `${formatNumber(value, language, "—")} cm³ / ${formatNumber(value / 1000, language, "—", 3)} l`;
  return formatNumber(value, language, "—");
}

function MetricField({ field, value, onChange }: { field: "powerKw" | "displacementCc"; value: string; onChange: (value: string) => void }) {
  const { t, i18n } = useTranslation("app");
  const [unit, setUnit] = useState("base");
  const [input, setInput] = useState(value);
  const factor = field === "powerKw" ? PS_TO_KW : 1000;
  const baseUnit = field === "powerKw" ? "kW" : "cm³";
  const alternativeUnit = field === "powerKw" ? "PS" : "l";
  const label = t(field === "powerKw" ? "power" : "displacement");
  return <div><label className="text-sm font-medium" htmlFor={field}>{label}</label><div className="join w-full mt-1">
    <input id={field} className="input input-bordered join-item min-w-0 flex-1" type="number" min="0" step="any" value={input} onChange={event => {
      const text = event.target.value; setInput(text); onChange(text.trim() && unit === "alternate" ? String(Number(text) * factor) : text);
    }}/>
    <select aria-label={`${label} ${t("unit")}`} className="select select-bordered join-item w-auto" value={unit} onChange={event => {
      const selected = event.target.value; setUnit(selected); setInput(value.trim() && selected === "alternate" ? String(Number(value) / factor) : value);
    }}><option value="base">{baseUnit}</option><option value="alternate">{alternativeUnit}</option></select>
  </div>{value && Number.isFinite(Number(value)) && <p className="text-xs opacity-70 mt-1">{convertedMetric(field, Number(value), i18n.resolvedLanguage ?? "en")}</p>}</div>;
}

export function TechnicalProfileEditor({ vehicleId, details, onClose }: { vehicleId: string; details: TechnicalDetails | null; onClose: () => void }) {
  const { t } = useTranslation("app");
  const api = useApi();
  const { csrfToken } = useSession();
  const client = useQueryClient();
  const [error, setError] = useState(false);
  const defaults = Object.fromEntries(allFields.map(field => [field, details?.profile[field] == null ? "" : String(details.profile[field])])) as Record<Field,string>;
  const { register, watch, setValue, handleSubmit } = useForm<Form>({ defaultValues: { ...defaults, energySources: Array.isArray(details?.profile.energySources) ? details!.profile.energySources as string[] : [] } });
  const write = useMutation({ mutationFn: async (body: unknown) => (await api.request<TechnicalDetails>(`/api/v1/vehicles/${vehicleId}/technical-details`, {
    method: details ? "PUT" : "POST", version: details ? `"${details.version}"` : undefined, body,
  })).data, onSuccess: async result => { client.setQueryData(["vehicle-technical", vehicleId], result); await client.invalidateQueries(); onClose(); } });
  function input(field: Field, numeric = false) { return <label key={field} className="flex flex-col gap-1 text-sm font-medium">{t(`technical.${field}`)}<input {...register(field)} className="input input-bordered w-full" type={numeric ? "number" : "text"} min={numeric ? "0" : undefined} step={numeric && counts.includes(field as typeof counts[number]) ? "1" : "any"}/></label>; }
  function category(field: "powertrainType" | "transmission" | "driveType", other: Field) { return <div className="space-y-2"><label className="flex flex-col gap-1 text-sm font-medium">{t(`technical.${field}`)}<select {...register(field)} className="select select-bordered w-full"><option value="">{t("unknown")}</option>{categories[field].map(value => <option key={value} value={value}>{t(`stats.category.${categoryName(value)}`)}</option>)}</select></label>{watch(field) === "other" && input(other)}</div>; }
  function submit(form: Form) {
    setError(false);
    try {
      const payload: Record<string, unknown> = {};
      for (const field of measurements) payload[field] = optionalDecimal.parse(form[field]);
      for (const field of counts) payload[field] = optionalCount.parse(form[field]);
      for (const field of textFields) payload[field] = form[field].trim() || null;
      for (const field of ["powertrainType", "transmission", "driveType"] as const) payload[field] = form[field] || null;
      payload.energySources = form.energySources;
      if (form.powertrainType !== "other") payload.otherPowertrainDescription = null;
      if (form.transmission !== "other") payload.otherTransmissionDescription = null;
      if (form.driveType !== "other") payload.otherDriveDescription = null;
      if (!form.energySources.includes("other")) payload.otherEnergySourceDescription = null;
      write.mutate(payload);
    } catch { setError(true); }
  }
  const selectedEnergy = watch("energySources");
  function group(key: string, children: React.ReactNode, expanded = false) { return <details className="collapse collapse-arrow bg-base-200 border border-base-300" open={expanded || undefined}><summary className="collapse-title font-semibold">{t(`technicalGroups.${key}`)}</summary><div className="collapse-content"><div className="grid sm:grid-cols-2 gap-3">{children}</div></div></details>; }
  return <Modal title={t("editTechnical")} onClose={onClose} pending={write.isPending} wide><form className="space-y-3" onSubmit={handleSubmit(submit)}>
    {group("engine", <>{input("engineCode")}<MetricField field="displacementCc" value={watch("displacementCc")} onChange={value => setValue("displacementCc", value)}/>{input("cylinders", true)}<MetricField field="powerKw" value={watch("powerKw")} onChange={value => setValue("powerKw", value)}/>{input("torqueNm", true)}</>, true)}
    {group("powertrain", <>{category("powertrainType", "otherPowertrainDescription")}{category("driveType", "otherDriveDescription")}{category("transmission", "otherTransmissionDescription")}{input("gearCount", true)}<fieldset className="sm:col-span-2"><legend className="text-sm font-medium mb-2">{t("technical.energySources")}</legend><div className="grid grid-cols-2 sm:grid-cols-4 gap-2">{categories.energySources.map(source => <label key={source} className="flex items-center gap-2 text-sm"><input type="checkbox" className="checkbox checkbox-sm" checked={selectedEnergy.includes(source)} onChange={event => setValue("energySources", event.target.checked ? [...selectedEnergy, source] : selectedEnergy.filter(value => value !== source))}/>{t(`stats.category.${categoryName(source)}`)}</label>)}</div>{selectedEnergy.includes("other") && <div className="mt-2">{input("otherEnergySourceDescription")}</div>}</fieldset></>)}
    {group("electric", <>{input("batteryCapacityKWh", true)}{input("electricRangeKm", true)}{input("chargingPowerKw", true)}</>)}
    {group("performance", <>{input("topSpeedKmh", true)}{input("acceleration0To100KmhSeconds", true)}</>)}
    {group("dimensions", <>{input("lengthMm", true)}{input("widthMm", true)}{input("heightMm", true)}{input("wheelbaseMm", true)}</>)}
    {group("weight", <>{input("curbWeightKg", true)}{input("grossVehicleWeightRatingKg", true)}</>)}
    {group("body", <>{input("bodyStyle")}{input("doorCount", true)}{input("seatCount", true)}</>)}
    {error && <p className="alert alert-error" role="alert">{t("errors.invalid_number")}</p>}{write.isError && <ErrorNotice error={write.error}/>}
    <div className="flex justify-end gap-2"><button className="btn" type="button" disabled={write.isPending} onClick={onClose}>{t("cancel")}</button><button className="btn btn-primary" type="submit" disabled={!csrfToken || write.isPending}>{t("save")}</button></div>
  </form></Modal>;
}
