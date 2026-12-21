import { useQuery } from "@tanstack/react-query";
import { Plus, ChevronRight } from "lucide-react";
import { Link } from "react-router";
import { useTranslation } from "react-i18next";
import { useApi, useSession } from "../api";
import { CatalogStatusPanel } from "../CatalogStatusPanel";
import { EmptyState, ErrorNotice, Loading, PageTitle, VehicleCard } from "../components/Shared";
import type { GarageVehicle, Statistics, TimelinePage, VehiclePage } from "../types";
import { Timeline } from "./HistoryPages";
import { OverviewCards } from "./StatisticsPage";

export function DashboardPage({ catalogRefresh }: { catalogRefresh: number }) {
  const { t } = useTranslation("app");
  const api = useApi();
  const { user } = useSession();
  const statistics = useQuery({ queryKey: ["statistics"], queryFn: ({ signal }) => api.get<Statistics>("/api/v1/statistics", signal) });
  const history = useQuery({ queryKey: ["dashboard-history"], queryFn: ({ signal }) => api.get<TimelinePage>("/api/v1/history?page=1&limit=5", signal) });
  const garage = useQuery({ queryKey: ["garage", true, "", 1], queryFn: ({ signal }) => api.get<VehiclePage<GarageVehicle>>("/api/v1/garage?current=true&page=1&limit=24", signal) });
  return <div className="space-y-5">
    <PageTitle title={user.displayName ? t("welcome", { name: user.displayName }) : t("nav.dashboard")}>
      <Link to="/capture" className="btn btn-primary"><Plus size={19} />{t("capture")}</Link></PageTitle>
    {statistics.isPending ? <Loading /> : statistics.isError ? <ErrorNotice error={statistics.error} retry={() => void statistics.refetch()} /> : <>
      <OverviewCards totals={statistics.data.totals}/><div className="flex justify-end"><Link to="/statistics" className="btn btn-ghost btn-sm">{t("nav.statistics")}<ChevronRight size={17}/></Link></div>
    </>}
    {garage.isError ? <ErrorNotice error={garage.error} retry={() => void garage.refetch()}/> : garage.data && garage.data.vehicles.length > 0 && <section>
      <div className="flex items-center justify-between mb-3"><h2 className="text-xl font-semibold">{t("nav.garage")}</h2><Link to="/garage" className="btn btn-ghost btn-sm">{t("all")}<ChevronRight size={17}/></Link></div>
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 2xl:grid-cols-3">{garage.data.vehicles.map(vehicle => <VehicleCard key={vehicle.id} vehicle={vehicle}/>)}</div>
    </section>}
    <section><div className="flex items-center justify-between mb-3"><h2 className="text-xl font-semibold">{t("recentActivity")}</h2><Link to="/history" className="btn btn-ghost btn-sm">{t("nav.history")}<ChevronRight size={17}/></Link></div>
      {history.isPending ? <Loading/> : history.isError ? <ErrorNotice error={history.error} retry={() => void history.refetch()}/> : history.data.entries.length ? <Timeline entries={history.data.entries}/> :
        <EmptyState text={t("emptyHistory")} action={<Link className="btn btn-primary" to="/capture">{t("capture")}</Link>} />}
    </section>
    <CatalogStatusPanel refreshKey={catalogRefresh} />
  </div>;
}
