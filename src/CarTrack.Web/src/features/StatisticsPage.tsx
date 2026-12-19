import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Bar, BarChart, CartesianGrid, LabelList, Legend, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { Link } from "react-router";
import { useTranslation } from "react-i18next";
import { useApi, useSession } from "../api";
import { ErrorNotice, Loading, PageTitle } from "../components/Shared";
import { formatNumber } from "../format";
import { usageTypes, type Statistics } from "../types";

export function StatisticCard({ label, value, note }: { label: string; value: string; note?: string }) {
  return <section className="rounded-box border border-base-300 bg-base-100 p-4 shadow-sm"><p className="text-sm font-medium text-base-content/75">{label}</p>
    <p className="text-3xl font-semibold mt-2 tracking-tight tabular-nums">{value}</p>{note && <p className="text-xs opacity-70 mt-2">{note}</p>}</section>;
}

export function OverviewCards({ totals }: { totals: Statistics["totals"] }) {
  const { t, i18n } = useTranslation("app");
  const language = i18n.resolvedLanguage ?? "en";
  const number = (value: number | null, estimated = false, km = false) => `${estimated && value != null ? "≈ " : ""}${formatNumber(value, language, "—")}${km && value != null ? " km" : ""}`;
  return <div className="grid grid-cols-1 min-[360px]:grid-cols-2 lg:grid-cols-4 gap-3">
    <StatisticCard label={t("stats.drivenVehicles")} value={number(totals.drivenVehicles)} />
    <StatisticCard label={t("stats.drivingEvents")} value={number(totals.drivingEvents)} />
    <StatisticCard label={t("stats.personalDistance")} value={number(totals.personalDistanceKm, totals.personalDistanceEstimated, true)} note={t("stats.knownEvents", { count: totals.knownDistanceEvents })} />
    <StatisticCard label={t("stats.ownershipMileage")} value={number(totals.ownershipMileageKm, totals.ownershipMileageEstimated, true)} note={t("stats.knownPeriods", { count: totals.knownMileagePeriods })} />
  </div>;
}

export function StatisticsPage() {
  const { t, i18n } = useTranslation("app");
  const api = useApi();
  const { csrfToken } = useSession();
  const [filter, setFilter] = useState({ fromYear: "", untilYear: "", manufacturer: "", vehicleType: "", usageType: "", ownershipScope: "All" });
  const filtered = Object.entries(filter).some(([key, value]) => key === "ownershipScope" ? value !== "All" : value !== "");
  const body = { fromYear: filter.fromYear ? Number(filter.fromYear) : null, untilYear: filter.untilYear ? Number(filter.untilYear) : null,
    manufacturer: filter.manufacturer || null, vehicleType: filter.vehicleType || null, usageType: filter.usageType || null, ownershipScope: filter.ownershipScope };
  const invalidYears = (body.fromYear != null && (!Number.isInteger(body.fromYear) || body.fromYear < 1 || body.fromYear > 9999)) ||
    (body.untilYear != null && (!Number.isInteger(body.untilYear) || body.untilYear < 1 || body.untilYear > 9999)) ||
    (body.fromYear != null && body.untilYear != null && body.fromYear > body.untilYear);
  const base = useQuery({ queryKey: ["statistics"], queryFn: ({ signal }) => api.get<Statistics>("/api/v1/statistics", signal) });
  const query = useQuery({ queryKey: ["statistics", body], enabled: filtered && !!csrfToken && !invalidYears,
    queryFn: async ({ signal }) => (await api.request<Statistics>("/api/v1/statistics/query", { method: "POST", body, signal })).data });
  const result = filtered ? query : base;
  const options = base.data?.options;
  const annualChartData = result.data?.years.map(year => ({
    ...year,
    personalEstimateLabel: year.personalDistanceEstimated && year.personalDistanceKm != null ? "≈" : "",
    mileageEstimateLabel: year.ownershipMileageEstimated && year.ownershipMileageKm != null ? "≈" : "",
  })) ?? [];
  const language = i18n.resolvedLanguage ?? "en";
  const number = (value: number | null, suffix = "") => value == null ? "—" : `${formatNumber(value, language, "—")}${suffix}`;
  const suffixes: Partial<Record<keyof Statistics["records"], string>> = { mostPowerful: " kW", highestTopSpeed: " km/h", longestOwnership: ` ${t("stats.days")}`, highestPersonalDistance: " km", highestOwnershipMileage: " km" };
  function update(name: keyof typeof filter, value: string) { setFilter(current => ({ ...current, [name]: value })); }
  return <>
    <PageTitle title={t("nav.statistics")} />
    <div className="border border-base-300 rounded-box bg-base-100 p-4 mb-5 grid grid-cols-2 md:grid-cols-3 2xl:grid-cols-6 gap-3">
      <label className="flex flex-col gap-1 text-sm">{t("stats.fromYear")}<input className="input input-bordered w-full" type="number" min={1} max={9999} value={filter.fromYear} onChange={event => update("fromYear", event.target.value)} /></label>
      <label className="flex flex-col gap-1 text-sm">{t("stats.untilYear")}<input className="input input-bordered w-full" type="number" min={1} max={9999} value={filter.untilYear} onChange={event => update("untilYear", event.target.value)} /></label>
      <label className="flex flex-col gap-1 text-sm">{t("manufacturer")}<select className="select select-bordered w-full" value={filter.manufacturer} onChange={event => update("manufacturer", event.target.value)}><option value="">{t("all")}</option>{options?.manufacturers.map(value => <option key={value}>{value}</option>)}</select></label>
      <label className="flex flex-col gap-1 text-sm">{t("vehicleType")}<select className="select select-bordered w-full" value={filter.vehicleType} onChange={event => update("vehicleType", event.target.value)}><option value="">{t("all")}</option>{options?.vehicleTypes.map(value => <option key={value}>{value}</option>)}</select></label>
      <label className="flex flex-col gap-1 text-sm">{t("usageType")}<select className="select select-bordered w-full" value={filter.usageType} onChange={event => update("usageType", event.target.value)}><option value="">{t("all")}</option>{usageTypes.map(value => <option key={value} value={value}>{t(`usageTypes.${value}`)}</option>)}</select></label>
      <label className="flex flex-col gap-1 text-sm">{t("stats.scope")}<select className="select select-bordered w-full" value={filter.ownershipScope} onChange={event => update("ownershipScope", event.target.value)}>{["All", "Owned", "Other"].map(value => <option key={value} value={value}>{t(`stats.scopes.${value}`)}</option>)}</select></label>
    </div>
    {filter.usageType && <p className="text-sm mb-3 opacity-75">{t("stats.usageNote")}</p>}
    {invalidYears ? <p role="alert" className="alert alert-error">{t("errors.invalid_statistics_filter")}</p> : filtered && !csrfToken ? <Loading /> : result.isPending ? <Loading /> : result.isError ? <ErrorNotice error={result.error} retry={() => void result.refetch()} /> : result.data && <div className="space-y-5">
      <OverviewCards totals={result.data.totals} />
      <div className="grid grid-cols-2 md:grid-cols-3 xl:grid-cols-4 gap-3">
        <StatisticCard label={t("stats.vehicles")} value={number(result.data.totals.vehicles)} />
        <StatisticCard label={t("stats.manufacturers")} value={number(result.data.totals.manufacturers)} />
        <StatisticCard label={t("stats.models")} value={number(result.data.totals.models)} />
        <StatisticCard label={t("current")} value={number(result.data.totals.currentVehicles)} />
        <StatisticCard label={t("former")} value={number(result.data.totals.formerVehicles)} />
        <StatisticCard label={t("stats.totalOwnership")} value={number(result.data.totals.totalOwnershipDays, ` ${t("stats.days")}`)} />
        <StatisticCard label={t("stats.averageOwnership")} value={number(result.data.totals.averageOwnershipDays, ` ${t("stats.days")}`)} note={t("stats.knownPeriods", { count: result.data.totals.knownDurationPeriods })}/>
      </div>
      {result.data.years.length > 0 && <section className="rounded-box border border-base-300 bg-base-100 p-4 space-y-4">
        <h2 className="text-xl font-semibold">{t("stats.annual")}</h2>
        <ResponsiveContainer width="100%" height={240}><BarChart data={result.data.years}><CartesianGrid strokeDasharray="3 3" stroke="var(--color-base-300)" /><XAxis dataKey="year"/><YAxis allowDecimals={false}/><Tooltip/><Legend/>
          <Bar dataKey="drivenVehicles" name={t("stats.drivenVehicles")} fill="#2563eb" radius={[4,4,0,0]} isAnimationActive={false}/>
          <Bar dataKey="ownedVehicles" name={t("stats.ownedVehicles")} fill="#6366f1" radius={[4,4,0,0]} isAnimationActive={false}/>
          <Bar dataKey="drivingEvents" name={t("stats.drivingEvents")} fill="#0891b2" radius={[4,4,0,0]} isAnimationActive={false}/></BarChart></ResponsiveContainer>
        <ResponsiveContainer width="100%" height={240}><BarChart data={annualChartData} margin={{ top: 16 }}><CartesianGrid strokeDasharray="3 3" stroke="var(--color-base-300)"/><XAxis dataKey="year"/><YAxis/><Tooltip formatter={(value, name, item) => {
          const estimated = item.dataKey === "personalDistanceKm" ? item.payload.personalDistanceEstimated : item.payload.ownershipMileageEstimated;
          return [typeof value === "number" ? `${estimated ? "≈ " : ""}${number(value, " km")}` : value, name];
        }}/><Legend/>
          <Bar dataKey="personalDistanceKm" name={t("stats.personalDistance")} fill="#2563eb" radius={[4,4,0,0]} isAnimationActive={false}>
            <LabelList dataKey="personalEstimateLabel" position="top" fill="var(--color-base-content)"/>
          </Bar>
          <Bar dataKey="ownershipMileageKm" name={t("stats.ownershipMileage")} fill="#0891b2" radius={[4,4,0,0]} isAnimationActive={false}>
            <LabelList dataKey="mileageEstimateLabel" position="top" fill="var(--color-base-content)"/>
          </Bar></BarChart></ResponsiveContainer>
        <p className="text-sm text-base-content/75">{t("stats.annualNote")}</p>
        <div className="overflow-x-auto"><table className="table table-sm"><thead><tr><th>{t("year")}</th><th>{t("stats.drivenVehicles")}</th><th>{t("stats.ownedVehicles")}</th><th>{t("stats.drivingEvents")}</th><th>{t("stats.personalDistance")}</th><th>{t("stats.ownershipMileage")}</th></tr></thead><tbody>
          {result.data.years.map(year => <tr key={year.year}><th>{year.year}</th><td>{year.drivenVehicles}</td><td>{year.ownedVehicles}</td><td>{year.drivingEvents}</td>
            <td>{year.personalDistanceEstimated ? "≈ " : ""}{number(year.personalDistanceKm, " km")}{year.unallocatedDrivingEvents > 0 && <span className="block text-xs opacity-70">{t("stats.gap", { count: year.unallocatedDrivingEvents })}</span>}</td>
            <td>{year.ownershipMileageEstimated ? "≈ " : ""}{number(year.ownershipMileageKm, " km")}{year.unallocatedOwnershipPeriods > 0 && <span className="block text-xs opacity-70">{t("stats.gap", { count: year.unallocatedOwnershipPeriods })}</span>}</td></tr>)}
        </tbody></table></div>
      </section>}
      <section className="rounded-box border border-base-300 bg-base-100 p-4"><h2 className="text-xl font-semibold mb-3">{t("stats.records")}</h2>
        <dl className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3">{Object.entries(result.data.records).map(([key, record]) => <div key={key} className="rounded-lg bg-base-200 p-3"><dt className="text-sm opacity-75">{t(`stats.record.${key}`)}</dt>
          <dd className="font-semibold text-lg mt-1">{key === "oldest" || key === "newest" ? record?.value ?? "—" : number(record?.value ?? null, suffixes[key as keyof Statistics["records"]] ?? "")}</dd>
          {record && <Link className="link link-primary text-sm" to={`/vehicles/${record.vehicle.id}`}>{record.vehicle.manufacturerName} {record.vehicle.modelName}</Link>}</div>)}</dl></section>
      <section><h2 className="text-xl font-semibold mb-3">{t("stats.distributions")}</h2><div className="grid md:grid-cols-2 xl:grid-cols-3 gap-3">
        {Object.entries(result.data.distributions).map(([key, rows]) => <section key={key} className="rounded-box border border-base-300 bg-base-100 p-4"><h3 className="font-semibold">{t(`stats.distribution.${key}`)}</h3>
          {rows.length ? <ResponsiveContainer width="100%" height={Math.max(150, rows.length * 39 + 36)}><BarChart layout="vertical" data={rows.map(row => ({ name: row.value == null ? t("unknown") : t(`stats.category.${row.value}`, { defaultValue: row.value }), count: row.count }))} margin={{ left: 10 }}>
            <XAxis type="number" allowDecimals={false}/><YAxis type="category" dataKey="name" width={115} tick={{ fontSize: 11 }}/><Tooltip/><Bar dataKey="count" name={t("stats.vehicles")} fill="#2563eb" radius={[0,4,4,0]} isAnimationActive={false}/>
          </BarChart></ResponsiveContainer> : <p className="text-sm opacity-70 mt-3">{t("noData")}</p>}
          {key === "energySources" && <p className="text-xs opacity-70">{t("stats.multipleEnergy")}</p>}
        </section>)}
      </div></section>
    </div>}
  </>;
}
