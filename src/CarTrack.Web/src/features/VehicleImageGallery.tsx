import { useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ImagePlus, Search, Star, Trash2 } from "lucide-react";
import { useTranslation } from "react-i18next";
import { useApi, useSession } from "../api";
import { ErrorNotice, Loading } from "../components/Shared";
import { Modal } from "../components/Modal";
import { PrivateVehicleImage } from "../components/PrivateVehicleImage";

type Attribution = { title?: string; sourceTitle?: string; sourceUrl: string | null; author: string | null; licenseName: string | null; licenseUrl: string | null; credit: string | null; changes: string | null };
type ImageInfo = Attribution & { id: string; vehicleId: string; version: string; source: "Upload" | "Wikimedia"; isPrimary: boolean; width: number; height: number };
export type ImageGallery = { enabled: boolean; maxUploadBytes: number; maxImages: number; mainImageId: string | null; images: ImageInfo[] };
type Candidate = { token: string; attribution: Attribution; previewDataUrl: string | null };

function AttributionDetails({ item }: { item: Attribution }) {
  const { t } = useTranslation("app");
  return <div className="text-xs space-y-1 break-words">
    {item.sourceUrl && <a className="link" href={item.sourceUrl} target="_blank" rel="noreferrer">{item.sourceTitle ?? item.title ?? t("images.source")}</a>}
    {item.author && <p>{t("images.author", { author: item.author })}</p>}
    {item.licenseUrl && <a className="link" href={item.licenseUrl} target="_blank" rel="noreferrer">{item.licenseName}</a>}
    {item.credit && <p>{item.credit}</p>}
    {item.changes && <p>{t("images.changes", { changes: item.changes })}</p>}
  </div>;
}

export function VehicleImageGallery({ vehicleId, catalogModelId, readOnly = false }: { vehicleId: string; catalogModelId?: string | null; readOnly?: boolean }) {
  const { t, i18n } = useTranslation("app");
  const { csrfToken } = useSession();
  const api = useApi();
  const client = useQueryClient();
  const input = useRef<HTMLInputElement>(null);
  const [selected, setSelected] = useState<string | null>(null);
  const [deleting, setDeleting] = useState<ImageInfo | null>(null);
  const [searchOpen, setSearchOpen] = useState(false);
  const [uploadError, setUploadError] = useState<string | null>(null);
  const route = `/api/v1/vehicles/${vehicleId}/images`;
  const gallery = useQuery({ queryKey: ["vehicle-images", vehicleId], queryFn: ({ signal }) => api.get<ImageGallery>(route, signal) });
  const refresh = async () => { await client.invalidateQueries(); };
  const upload = useMutation({ mutationFn: async (files: File[]) => {
    for (const file of files) await api.request(`${route}/upload`, { method: "POST", raw: file });
  }, onSettled: refresh });
  const primary = useMutation({ mutationFn: async (image: ImageInfo) => api.request(`${route}/${image.id}/primary`, {
    method: "PUT", version: `"${image.version}"`, body: { isPrimary: !image.isPrimary },
  }), onSettled: refresh });
  const remove = useMutation({ mutationFn: async (image: ImageInfo) => api.request(`${route}/${image.id}`, { method: "DELETE", version: `"${image.version}"` }),
    onSuccess: async () => { setDeleting(null); setSelected(null); await refresh(); } });
  const search = useMutation({ mutationFn: async () => (await api.request<Candidate[]>(`${route}/wikimedia/search`, { method: "POST" })).data });
  const add = useMutation({ mutationFn: async (candidate: Candidate) => api.request(`${route}/wikimedia/import`, { method: "POST", body: { token: candidate.token } }),
    onSuccess: async () => { setSearchOpen(false); search.reset(); await refresh(); } });
  if (gallery.isPending) return <Loading/>;
  if (gallery.isError) return <ErrorNotice error={gallery.error} retry={() => void gallery.refetch()}/>;
  const data = gallery.data;
  const main = data.images.find(image => image.id === data.mainImageId);
  const active = data.images.find(image => image.id === selected) ?? main;
  const canAdd = Boolean(csrfToken && data.enabled && data.images.length < data.maxImages && !upload.isPending);
  const size = new Intl.NumberFormat(i18n.resolvedLanguage, { maximumFractionDigits: 1 }).format(data.maxUploadBytes / 1_000_000);
  return <section className="rounded-box border border-base-300 bg-base-100 p-4 space-y-4">
    <div className="flex items-center justify-between flex-wrap gap-2"><h2 className="text-lg font-semibold">{t("images.title")}</h2><span className="text-sm opacity-70">{data.images.length} / {data.maxImages}</span></div>
    <PrivateVehicleImage vehicleId={vehicleId} imageId={active?.id} thumbnail={false} alt={active?.sourceTitle ?? t("images.vehicleImage")} className="h-52 sm:h-80 rounded-box"/>
    {active && <div className="flex flex-wrap gap-2 justify-between items-start">
      <div className="min-w-0 flex-1">{active.source === "Wikimedia" ? <AttributionDetails item={active}/> : <p className="text-sm opacity-75">{t("images.private")}</p>}</div>
      {!readOnly && <><button type="button" className="btn btn-sm" disabled={!csrfToken || primary.isPending} onClick={() => primary.mutate(active)}><Star size={16} fill={active.isPrimary ? "currentColor" : "none"}/>{t(active.isPrimary ? "images.clearPrimary" : "images.setPrimary")}</button>
      <button type="button" className="btn btn-sm btn-error btn-outline" disabled={!csrfToken || remove.isPending} onClick={() => { remove.reset(); setDeleting(active); }}><Trash2 size={16}/>{t("images.delete")}</button></>}
    </div>}
    {data.images.length > 1 && <div className="grid grid-cols-3 sm:grid-cols-5 gap-2">{data.images.map(image => <button key={image.id} type="button" className={`relative rounded-box overflow-hidden border-2 ${active?.id === image.id ? "border-primary" : "border-transparent"}`} onClick={() => setSelected(image.id)} aria-label={image.sourceTitle ?? t("images.vehicleImage")} aria-pressed={active?.id === image.id}>
      <PrivateVehicleImage vehicleId={vehicleId} imageId={image.id} className="aspect-[4/3]"/>
      {image.id === data.mainImageId && <Star size={16} className="absolute top-1 end-1 text-warning drop-shadow" fill="currentColor"/>}
    </button>)}</div>}
    {primary.isError && <ErrorNotice error={primary.error}/>}
    {upload.isError && <ErrorNotice error={upload.error}/>}
    {uploadError && <p role="alert" className="text-error text-sm">{uploadError}</p>}
    {!readOnly && <><div className="flex flex-wrap gap-2">
      <input ref={input} type="file" accept=".jpeg,.jpg,.png,.webp,.heic,.heif,image/jpeg,image/png,image/webp,image/heic,image/heif" multiple className="sr-only" tabIndex={-1} aria-label={t("images.upload")} onChange={event => {
        const files = Array.from(event.target.files ?? []);
        event.target.value = "";
        setUploadError(null);
        if (!files.length) return;
        if (files.length > data.maxImages - data.images.length) { setUploadError(t("errors.image_count_limit")); return; }
        if (files.some(file => !file.size || file.size > data.maxUploadBytes)) { setUploadError(t("errors.image_size_limit")); return; }
        upload.mutate(files);
      }}/>
      <button type="button" className="btn btn-primary" disabled={!canAdd} onClick={() => input.current?.click()}><ImagePlus size={18}/>{upload.isPending ? t("images.uploading") : t("images.upload")}</button>
      <button type="button" className="btn btn-outline" disabled={!canAdd || !catalogModelId} onClick={() => { setSearchOpen(true); add.reset(); search.mutate(); }}><Search size={18}/>{t("images.search")}</button>
    </div>
    <p className="text-xs opacity-70">{t(data.enabled ? "images.formats" : "errors.images_disabled", { size })}{data.enabled && !catalogModelId && ` · ${t("errors.wikimedia_catalog_required")}`}</p></>}
    {deleting && !readOnly && <Modal title={t("images.delete")} onClose={() => setDeleting(null)} pending={remove.isPending}>
      <p>{t("images.confirmDelete")}</p>{remove.isError && <ErrorNotice error={remove.error}/>}
      <div className="flex justify-end gap-2 mt-4"><button className="btn" type="button" disabled={remove.isPending} onClick={() => setDeleting(null)}>{t("cancel")}</button><button type="button" className="btn btn-error" disabled={remove.isPending} onClick={() => remove.mutate(deleting)}>{t("images.delete")}</button></div>
    </Modal>}
    {searchOpen && !readOnly && <Modal title={t("images.search")} onClose={() => setSearchOpen(false)} pending={add.isPending}>
      {search.isPending ? <Loading/> : search.isError ? <ErrorNotice error={search.error} retry={() => search.mutate()}/> : search.data?.length ? <div className="space-y-3">
        {search.data.map(candidate => <article key={candidate.token} className="border border-base-300 rounded-box p-3 space-y-2">
          {candidate.previewDataUrl ? <img className="w-full h-40 object-contain bg-base-200 rounded-box" src={candidate.previewDataUrl} alt={candidate.attribution.title ?? t("images.vehicleImage")}/> : <p className="text-sm opacity-70">{t("images.noPreview")}</p>}
          <AttributionDetails item={candidate.attribution}/><button type="button" className="btn btn-sm btn-primary" disabled={add.isPending} onClick={() => add.mutate(candidate)}>{t("images.select")}</button>
        </article>)}</div> : <p>{t("images.noResults")}</p>}
      {add.isError && <ErrorNotice error={add.error}/>}
      <div className="flex justify-end mt-4"><button type="button" className="btn" disabled={add.isPending} onClick={() => setSearchOpen(false)}>{t("cancel")}</button></div>
    </Modal>}
  </section>;
}
