import { CarFront, ChevronLeft, ChevronRight } from "lucide-react";
import { Link } from "react-router";
import { useTranslation } from "react-i18next";
import { ApiError } from "../api";
import type { ReactNode } from "react";
import { PrivateVehicleImage } from "./PrivateVehicleImage";
import type { CurrentPlate, Page, VehicleSummary } from "../types";

export function PageTitle({ title, children }: { title: string; children?: ReactNode }) {
  return <div className="flex flex-wrap items-center justify-between gap-3 mb-5"><h1 className="text-2xl sm:text-3xl font-semibold tracking-tight">{title}</h1>{children}</div>;
}

export function Loading() { const { t } = useTranslation("app"); return <p role="status" className="flex items-center gap-2 py-6"><span className="loading loading-spinner loading-sm" />{t("loading")}</p>; }

export function ErrorNotice({ error, retry }: { error: unknown; retry?: () => void }) {
  const { t } = useTranslation("app");
  const code = error instanceof ApiError ? error.problem.code : undefined;
  return <div className="alert alert-error" role="alert"><span>{code ? t(`errors.${code}`, { defaultValue: t("error") }) : t("error")}</span>
    {retry && <button className="btn btn-sm" type="button" onClick={retry}>{t("retry")}</button>}</div>;
}

export function EmptyState({ text, action }: { text: string; action?: ReactNode }) {
  return <div className="rounded-box border border-dashed border-base-300 bg-base-100 p-8 text-center space-y-3"><CarFront className="mx-auto w-9 h-9 opacity-50" aria-hidden="true" />
    <p>{text}</p>{action}</div>;
}

export function Pagination({ data, onPage }: { data: Page; onPage: (page: number) => void }) {
  const { t } = useTranslation("app");
  if (data.total <= data.limit) return null;
  return <nav className="flex items-center justify-between gap-2 py-4" aria-label={t("pagination")}>
    <button className="btn btn-sm" type="button" disabled={data.page <= 1} onClick={() => onPage(data.page - 1)}><ChevronLeft size={17} />{t("previous")}</button>
    <span className="text-sm">{t("page", { page: data.page, total: Math.ceil(data.total / data.limit) })}</span>
    <button className="btn btn-sm" type="button" disabled={data.page * data.limit >= data.total} onClick={() => onPage(data.page + 1)}>{t("next")}<ChevronRight size={17} /></button>
  </nav>;
}

export function PlateBadge({ plate }: { plate: CurrentPlate }) {
  const { t } = useTranslation("app");
  return <span className="inline-flex items-center gap-2 rounded-md border border-base-300 bg-base-200 px-2 py-1 font-mono text-sm tracking-tight"
    title={plate.confirmedForToday ? undefined : t("plateUncertain")}>
    <span className="sr-only">{t("plate")} </span><span className="text-xs font-sans font-medium text-base-content/65">{plate.countryCode}</span>{plate.displayValue}
  </span>;
}

export function VehicleCard({ vehicle, children }: { vehicle: VehicleSummary; children?: ReactNode }) {
  const { t } = useTranslation("app");
  return <article className="rounded-box overflow-hidden border border-base-300 bg-base-100 shadow-sm">
    <Link to={`/vehicles/${vehicle.id}`} className="flex flex-col focus-visible:outline-2 focus-visible:outline-primary">
      <PrivateVehicleImage vehicleId={vehicle.id} imageId={vehicle.mainImageId} className="aspect-[16/7]" />
      <div className="px-4 pt-4 flex flex-wrap items-start justify-between gap-3">
        <div><h2 className="font-semibold text-lg leading-tight">{vehicle.manufacturerName} {vehicle.modelName}</h2>
          {vehicle.nickname && <p className="text-sm text-base-content/70">{vehicle.nickname}</p>}
          {(vehicle.buildYear || vehicle.modelYear || vehicle.vehicleType) && <p className="text-xs text-base-content/70 mt-1">{[vehicle.buildYear ?? vehicle.modelYear, vehicle.vehicleType].filter(Boolean).join(" · ")}</p>}
        </div>
        {vehicle.plate && <PlateBadge plate={vehicle.plate}/>}
      </div>
      <p className="px-4 pt-2 pb-3 text-sm text-primary font-medium">{t("openVehicle")}</p>
    </Link>
    {children && <div className="px-4 pb-4 border-t border-base-200 pt-3">{children}</div>}
  </article>;
}
