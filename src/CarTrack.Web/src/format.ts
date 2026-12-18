import type { HistoricalDate } from "./types";

export function formatDate(date: HistoricalDate | undefined | null, language: string, unknown: string): string {
  if (!date) return unknown;
  if (!date.month) return String(date.year);
  const value = new Date(0);
  value.setUTCFullYear(date.year, date.month - 1, date.day ?? 1);
  return new Intl.DateTimeFormat(language, { year: "numeric", month: "long", ...(date.day ? { day: "numeric" } : {}), timeZone: "UTC" }).format(value);
}

export function formatNumber(value: number | null | undefined, language: string, unknown: string, digits = 2): string {
  return value == null ? unknown : new Intl.NumberFormat(language, { maximumFractionDigits: digits }).format(value);
}

export function dateBounds(date: HistoricalDate): [number, number] {
  const start = new Date(0), end = new Date(0);
  start.setUTCFullYear(date.year, (date.month ?? 1) - 1, date.day ?? 1);
  end.setUTCFullYear(date.year, date.month ?? 12, 0);
  if (date.day) end.setUTCFullYear(date.year, date.month! - 1, date.day);
  return [start.valueOf(), end.valueOf()];
}
