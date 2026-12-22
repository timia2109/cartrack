import { useCallback, useEffect, useState, type ReactNode } from "react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { BarChart3, CarFront, History, LayoutDashboard, Menu, PanelLeftClose, PanelLeftOpen, Plus, Settings, ShieldCheck, Trash2, Warehouse, Users } from "lucide-react";
import { BrowserRouter, Link, NavLink, Navigate, Route, Routes, useLocation } from "react-router";
import { useTranslation } from "react-i18next";
import { SessionProvider, type CurrentUser, useSession, ApiError } from "./api";
import { AdminStatusPanel } from "./AdminStatusPanel";
import { CatalogImportPanel } from "./CatalogImportPanel";
import { CatalogStatusPanel } from "./CatalogStatusPanel";
import { CapturePage } from "./features/CapturePage";
import { DashboardPage } from "./features/DashboardPage";
import { GlobalSearch } from "./features/GlobalSearch";
import { GaragePage, HistoryPage, VehicleListPage } from "./features/HistoryPages";
import { RecyclePage } from "./features/RecyclePage";
import { SettingsPage } from "./features/SettingsPage";
import { SharingPage } from "./features/SharingPage";
import { StatisticsPage } from "./features/StatisticsPage";
import { VehicleDetailsPage } from "./features/VehicleDetailsPage";

type Props = { user: CurrentUser; csrfToken?: string; onExpired: () => void; onCountryChanged: (countryCode: string | null) => void; language: ReactNode; theme: ReactNode; logout: ReactNode; footer: ReactNode; notices: ReactNode };
const links = [
  { key: "dashboard", to: "/", icon: LayoutDashboard }, { key: "garage", to: "/garage", icon: Warehouse },
  { key: "vehicles", to: "/vehicles", icon: CarFront }, { key: "history", to: "/history", icon: History },
  { key: "statistics", to: "/statistics", icon: BarChart3 }, { key: "recycle", to: "/recycle-bin", icon: Trash2 },
  { key: "invitations", to: "/invitations", icon: Users },
  { key: "settings", to: "/settings", icon: Settings }, { key: "admin", to: "/admin", icon: ShieldCheck },
] as const;

export function AuthenticatedApp(props: Props) {
  const [client] = useState(() => new QueryClient({ defaultOptions: { queries: { staleTime: 20_000, retry: (count, error) => count < 1 && (!(error instanceof ApiError) || error.status >= 500) }, mutations: { retry: false } } }));
  useEffect(() => () => { void client.cancelQueries(); client.clear(); }, [client]);
  return <SessionProvider value={{ user: props.user, csrfToken: props.csrfToken, onExpired: props.onExpired, onCountryChanged: props.onCountryChanged }}><QueryClientProvider client={client}><BrowserRouter><Shell {...props}/></BrowserRouter></QueryClientProvider></SessionProvider>;
}

function Shell({ language, theme, logout, footer, notices }: Props) {
  const { t } = useTranslation("app");
  const { user, csrfToken } = useSession();
  const location = useLocation();
  const [collapsed, setCollapsed] = useState(false);
  const [menu, setMenu] = useState(false);
  const [catalogRefresh, setCatalogRefresh] = useState(0);
  const [typeRefresh, setTypeRefresh] = useState(0);
  const refreshCatalog = useCallback(() => setCatalogRefresh(value => value + 1), []);
  const refreshTypes = useCallback(() => setTypeRefresh(value => value + 1), []);
  useEffect(() => setMenu(false), [location.pathname]);
  const visible = links.filter(link => link.key !== "admin" || user.isAdmin);
  function sidebarLink(link: typeof links[number], compact: boolean) { const Icon = link.icon; return <NavLink key={link.key} to={link.to} end={link.to === "/"} title={t(`nav.${link.key}`)} className={({ isActive }) => `flex min-h-11 items-center gap-3 rounded-lg px-3 text-sm font-medium ${compact ? "justify-center" : ""} ${isActive ? "bg-primary/10 text-primary" : "text-base-content/80 hover:bg-base-200"}`}><Icon size={20} aria-hidden="true"/><span className={compact ? "sr-only" : ""}>{t(`nav.${link.key}`)}</span></NavLink>; }
  return <div className="app-viewport app-safe-width bg-base-200 font-sans text-base-content flex">
    <aside className={`hidden lg:flex flex-col sticky top-0 h-screen border-r border-base-300 bg-base-100 shrink-0 transition-[width] ${collapsed ? "w-[76px]" : "w-[238px]"}`}>
      <Link to="/" aria-label="CarTrack" className={`flex gap-3 items-center min-h-16 ${collapsed ? "justify-center" : "px-5"}`}><img src="/brand/cartrack.svg" width="38" height="38" alt="" />{!collapsed && <span className="font-bold text-[21px] tracking-tight">CarTrack</span>}</Link>
      <nav className="flex-1 px-2 space-y-1 mt-2" aria-label={t("navigation")}>{visible.map(link => sidebarLink(link, collapsed))}</nav>
      <button type="button" className="btn btn-ghost mx-2 mb-3 justify-center gap-2" onClick={() => setCollapsed(value => !value)} aria-label={t(collapsed ? "expandSidebar" : "collapseSidebar")} title={t(collapsed ? "expandSidebar" : "collapseSidebar")}>{collapsed ? <PanelLeftOpen size={21}/> : <><PanelLeftClose size={21}/>{t("collapseSidebar")}</>}</button>
    </aside>
    <div className="min-w-0 flex-1 flex flex-col">
      <header className="app-safe-header sticky top-0 z-30 bg-base-100 border-b border-base-300 px-3 sm:px-5 lg:px-7 min-h-16 flex flex-wrap items-center gap-2 sm:gap-4 py-2">
        <Link to="/" className="lg:hidden" aria-label="CarTrack"><img src="/brand/cartrack.svg" width="30" height="30" alt="" /></Link>
        <div className="min-w-0 grow"><GlobalSearch/></div>
        <Link to="/capture" className="btn btn-primary hidden md:flex shrink-0"><Plus size={19}/>{t("capture")}</Link>
        <div className="flex gap-1 items-center shrink-0">{language}<div className="hidden sm:block text-xs max-w-28 truncate" title={user.displayName ?? undefined}>{user.displayName}</div>{logout}</div>
      </header>
      <main className="w-full max-w-[1550px] mx-auto px-3 sm:px-5 lg:px-7 py-5 flex-1 pb-24 lg:pb-6">
        {notices}
        <Routes>
          <Route path="/" element={<DashboardPage catalogRefresh={catalogRefresh}/>}/>
          <Route path="/garage" element={<GaragePage/>}/><Route path="/vehicles" element={<VehicleListPage/>}/>
          <Route path="/vehicles/:id" element={<VehicleDetailsPage key={location.pathname}/>}/>
          <Route path="/capture" element={<CapturePage key={location.key} catalogRefresh={catalogRefresh + typeRefresh}/>}/>
          <Route path="/history" element={<HistoryPage/>}/><Route path="/statistics" element={<StatisticsPage/>}/>
          <Route path="/recycle-bin" element={<RecyclePage/>}/>
          <Route path="/settings" element={<SettingsPage theme={theme} catalogRefresh={catalogRefresh} typeRefresh={typeRefresh} onTypesChanged={refreshTypes}/>}/>
          <Route path="/invitations" element={<SharingPage/>}/>
          <Route path="/admin" element={user.isAdmin ? <><h1 className="text-3xl font-semibold mb-5">{t("nav.admin")}</h1><AdminStatusPanel/><CatalogImportPanel csrfToken={csrfToken} onCatalogChanged={refreshCatalog}/><CatalogStatusPanel refreshKey={catalogRefresh}/></> : <Navigate to="/" replace/>}/>
          <Route path="*" element={<Navigate to="/" replace/>}/>
        </Routes>
      </main>
      <div className="app-nav-footer lg:pb-0">{footer}</div>
    </div>
    {menu && <div className="app-mobile-menu lg:hidden fixed z-40 inset-x-0 bg-base-100 border-t border-base-300 rounded-t-box p-3 shadow-xl"><nav aria-label={t("moreNavigation")} className="grid grid-cols-2 gap-1">{visible.filter(link => !["dashboard","garage","history"].includes(link.key)).map(link => sidebarLink(link, false))}</nav></div>}
    <nav aria-label={t("mobileNavigation")} className="app-mobile-nav lg:hidden fixed z-40 bottom-0 inset-x-0 bg-base-100 border-t border-base-300 grid grid-cols-5">
      {[links[0], links[1]].map(link => <NavLink to={link.to} end={link.to === "/"} key={link.key} className={({ isActive }) => `flex flex-col items-center justify-center gap-1 text-[11px] ${isActive ? "text-primary font-semibold" : "text-base-content/70"}`}><link.icon size={22}/>{t(`nav.${link.key}`)}</NavLink>)}
      <NavLink to="/capture" className="flex flex-col items-center justify-center gap-1 text-[11px] font-semibold text-primary"><span className="rounded-lg bg-primary text-primary-content p-1"><Plus size={23}/></span>{t("nav.capture")}</NavLink>
      <NavLink to="/history" className={({ isActive }) => `flex flex-col items-center justify-center gap-1 text-[11px] ${isActive ? "text-primary font-semibold" : "text-base-content/70"}`}><History size={22}/>{t("nav.history")}</NavLink>
      <button type="button" className={`flex flex-col items-center justify-center gap-1 text-[11px] ${menu ? "text-primary font-semibold" : "text-base-content/70"}`} aria-expanded={menu} onClick={() => setMenu(value => !value)}><Menu size={22}/>{t("nav.menu")}</button>
    </nav>
  </div>;
}
