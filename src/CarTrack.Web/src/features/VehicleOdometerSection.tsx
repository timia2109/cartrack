import { useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useTranslation } from "react-i18next";
import { useApi, useSession } from "../api";
import { Modal } from "../components/Modal";
import { ErrorNotice, Loading } from "../components/Shared";
import { formatDate, formatNumber } from "../format";
import type { HistoricalDate } from "../types";

type VehicleReading = { id: string; kilometers: number; measuredAt: string | null; date: HistoricalDate | null; kind: string };
type VehicleOdometer = { kilometers: number | null; ambiguous: boolean; readings: VehicleReading[]; warnings?: string[] };
type NewReading = { requestId: string; kilometers: number; measuredAt?: string };

export function VehicleOdometerSection({ vehicleId, readOnly = false }: { vehicleId: string; readOnly?: boolean }) {
  const { t, i18n } = useTranslation("app");
  const api = useApi();
  const { csrfToken } = useSession();
  const client = useQueryClient();
  const key = ["vehicle-odometer", vehicleId];
  const route = `/api/v1/vehicles/${encodeURIComponent(vehicleId)}/odometer`;
  const query = useQuery({ queryKey: key, queryFn: ({ signal }) => api.get<VehicleOdometer>(route, signal) });
  const [dialog, setDialog] = useState(false);
  const [kilometers, setKilometers] = useState("");
  const [dateTime, setDateTime] = useState("");
  const [warnings, setWarnings] = useState<string[]>([]);
  const attempt = useRef<NewReading | undefined>(undefined);
  const save = useMutation({
    mutationFn: async (body: NewReading) => (await api.request<VehicleOdometer>(route, { method: "POST", body })).data,
    onSuccess: async result => {
      client.setQueryData(key, result);
      setWarnings((result.warnings ?? []).filter(warning => warning !== "ambiguous_odometer_order"));
      attempt.current = undefined;
      setKilometers("");
      setDateTime("");
      setDialog(false);
      await client.invalidateQueries();
    },
  });
  const language = i18n.resolvedLanguage ?? "en";
  const number = (value: number | null) => value === null ? t("unknown") : `${formatNumber(value, language, "—")} km`;
  return <section className="rounded-box border border-base-300 bg-base-100 p-4">
    <div className="flex items-center justify-between flex-wrap gap-2 mb-3">
      <h2 className="text-lg font-semibold">{t("vehicleOdometer.title")}</h2>
      {!readOnly && <button className="btn btn-primary btn-sm" type="button" disabled={!csrfToken || query.isError || query.isPending}
        onClick={() => { save.reset(); setDialog(true); }}><Plus size={16}/>{t("vehicleOdometer.add")}</button>}
    </div>
    {query.isPending ? <Loading/> : query.isError ? <ErrorNotice error={query.error} retry={() => void query.refetch()}/> : <>
      <p className="text-sm">{t("latestOdometer")} <strong className="text-lg ms-1">{number(query.data.kilometers)}</strong></p>
      {query.data.ambiguous && <p role="status" className="mt-2 text-sm">{t("vehicleOdometer.ambiguous")}</p>}
      {warnings.map(warning => <p role="status" className="alert alert-warning mt-2" key={warning}>{t(`warnings.${warning}`, { defaultValue: t("savedWithWarnings") })}</p>)}
      {query.data.readings.length > 0 && <ul className="divide-y divide-base-300 mt-3">{query.data.readings.map(reading => <li key={reading.id} className="py-2 flex justify-between gap-2 text-sm">
        <span>{reading.measuredAt ? new Date(reading.measuredAt).toLocaleString(language) : formatDate(reading.date, language, t("unknown"))} · {t(`readingKinds.${reading.kind}`, { defaultValue: t("vehicleOdometer.measurement") })}</span>
        <strong>{number(reading.kilometers)}</strong>
      </li>)}</ul>}
    </>}
    {dialog && !readOnly && <Modal title={t("vehicleOdometer.add")} pending={save.isPending} onClose={() => setDialog(false)}>
      <form className="space-y-4" onSubmit={event => {
        event.preventDefault();
        const value = Number(kilometers);
        if (!kilometers.trim() || !Number.isFinite(value) || value < 0) return;
        const measuredAt = dateTime ? new Date(dateTime).toISOString() : undefined;
        if (!attempt.current || attempt.current.kilometers !== value || attempt.current.measuredAt !== measuredAt) {
          attempt.current = { requestId: crypto.randomUUID(), kilometers: value, measuredAt };
        }
        save.mutate(attempt.current);
      }}>
        <label className="flex flex-col gap-1">{t("odometer")}
          <input required type="number" step="any" min="0" className="input input-bordered w-full" value={kilometers} onChange={event => setKilometers(event.target.value)} />
        </label>
        <label className="flex flex-col gap-1">{t("vehicleOdometer.measuredAt")}
          <input type="datetime-local" className="input input-bordered w-full" value={dateTime} onChange={event => setDateTime(event.target.value)} />
        </label>
        {save.isError && <ErrorNotice error={save.error}/>}
        <button className="btn btn-primary" type="submit" disabled={!csrfToken || save.isPending}>{t("save")}</button>
      </form>
    </Modal>}
  </section>;
}
