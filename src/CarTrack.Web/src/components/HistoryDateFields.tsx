import { useTranslation } from "react-i18next";
import type { HistoricalDate } from "../types";

export type DateDraft = { year: string; month: string; day: string };
export const emptyDate: DateDraft = { year: "", month: "", day: "" };

export function toDateDraft(date: HistoricalDate | null | undefined): DateDraft {
  return date ? { year: String(date.year), month: date.month == null ? "" : String(date.month), day: date.day == null ? "" : String(date.day) } : emptyDate;
}

export function fromIsoDate(date: string | undefined): DateDraft {
  const [year, month, day] = date?.split("-") ?? [];
  return year && month && day ? { year, month: String(Number(month)), day: String(Number(day)) } : emptyDate;
}

export function parseDate(draft: DateDraft): HistoricalDate | null {
  if (!draft.year.trim() && !draft.month.trim() && !draft.day.trim()) return null;
  const year = Number(draft.year), month = draft.month === "" ? null : Number(draft.month), day = draft.day === "" ? null : Number(draft.day);
  if (!Number.isInteger(year) || year < 1 || year > 9999 || month != null && (!Number.isInteger(month) || month < 1 || month > 12) || day != null && month == null)
    throw new Error("invalid_date");
  if (day != null && month != null) {
    const calendar = new Date(0);
    calendar.setUTCFullYear(year, month, 0);
    if (!Number.isInteger(day) || day < 1 || day > calendar.getUTCDate()) throw new Error("invalid_date");
  }
  return { year, month, day };
}

export function HistoryDateFields({ label, value, onChange, today }: { label: string; value: DateDraft; onChange: (value: DateDraft) => void; today?: string }) {
  const { t } = useTranslation("app");
  return <fieldset className="space-y-2"><legend className="text-sm font-medium mb-1">{label}</legend>
    <div className="grid grid-cols-3 gap-2">
      <label className="text-xs opacity-85">{t("year")}<input aria-label={`${label} ${t("year")}`} type="number" min="1" max="9999" className="input input-bordered w-full mt-1" value={value.year} onChange={event => onChange(event.target.value ? { ...value, year: event.target.value } : emptyDate)} /></label>
      <label className="text-xs opacity-85">{t("month")}<input aria-label={`${label} ${t("month")}`} type="number" min="1" max="12" className="input input-bordered w-full mt-1" value={value.month} disabled={!value.year} onChange={event => onChange({ ...value, month: event.target.value, day: event.target.value ? value.day : "" })} /></label>
      <label className="text-xs opacity-85">{t("day")}<input aria-label={`${label} ${t("day")}`} type="number" min="1" max="31" className="input input-bordered w-full mt-1" value={value.day} disabled={!value.month} onChange={event => onChange({ ...value, day: event.target.value })} /></label>
    </div>
    <div className="flex gap-2">{today && <button className="btn btn-xs btn-ghost" type="button" onClick={() => onChange(fromIsoDate(today))}>{t("today")}</button>}<button type="button" className="btn btn-xs btn-ghost" onClick={() => onChange(emptyDate)}>{t("unknown")}</button></div>
  </fieldset>;
}
