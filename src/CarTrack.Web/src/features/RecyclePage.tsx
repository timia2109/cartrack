import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { RotateCcw, Trash2 } from "lucide-react";
import { useTranslation } from "react-i18next";
import { useApi, useSession } from "../api";
import { EmptyState, ErrorNotice, Loading, PageTitle, Pagination } from "../components/Shared";
import { formatDate } from "../format";
import type { HistoricalDate, Page } from "../types";
import { Modal } from "../components/Modal";
import { RestorationDialog } from "./RestorationDialog";

export type RecycleEntry = { vehicleId: string; id: string; kind: string; version: string; operationId: string; deletedAt: string; expiresAt: string;
  manufacturerName: string; modelName: string; nickname: string | null; date: HistoricalDate | null; blockedByKind: string | null; blockedById: string | null; counts: Record<string, number> };
export function RecyclePage() {
  const { t, i18n } = useTranslation("app");
  const api = useApi();
  const { csrfToken } = useSession();
  const queryClient = useQueryClient();
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState<{ entry: RecycleEntry; mode: "restore" | "purge" }>();
  const route = selected ? `/api/v1/recycle-bin/${selected.entry.vehicleId}/${selected.entry.kind}/${selected.entry.id}` : "";
  const query = useQuery({ queryKey: ["recycle-bin", page], queryFn: ({ signal }) => api.get<Page & { entries: RecycleEntry[] }>(`/api/v1/recycle-bin?page=${page}&limit=25`, signal) });
  const preview = useQuery({ queryKey: ["purge-preview", route], queryFn: ({ signal }) => api.request<{ counts: Record<string, number> }>(route + "/purge-preview", { signal }), enabled: selected?.mode === "purge" });
  const write = useMutation({ mutationFn: async () => {
    if (!selected) return;
    await api.request(route + "/purge", { method: "POST", version: preview.data?.version ?? undefined, body: { confirmPermanentDeletion: true } });
  }, onSuccess: async () => { setSelected(undefined); await queryClient.invalidateQueries(); } });
  const language = i18n.resolvedLanguage ?? "en";
  const localizedDate = (value: string) => new Intl.DateTimeFormat(language, { dateStyle: "medium" }).format(new Date(value));
  return <>
    <PageTitle title={t("nav.recycle")}/>
    {query.isPending ? <Loading/> : query.isError ? <ErrorNotice error={query.error} retry={() => void query.refetch()}/> : query.data.total === 0 ? <EmptyState text={t("emptyRecycle")}/> : <>
      <div className="space-y-3">{query.data.entries.map(entry => <article key={entry.id} className="rounded-box border border-base-300 bg-base-100 p-4"><div className="flex flex-wrap justify-between gap-3">
        <div><p className="text-xs opacity-75">{t(`recycleKinds.${entry.kind}`)} · {formatDate(entry.date, language, t("unknown"))}</p><h2 className="font-semibold text-lg">{entry.manufacturerName} {entry.modelName}</h2><p className="text-sm opacity-75">{t("expiresOn", { date: localizedDate(entry.expiresAt) })}</p>
          {entry.blockedById && <p className="text-sm text-warning-content bg-warning rounded p-1 mt-1">{t("restoreParentFirst")}</p>}</div>
        <div className="flex flex-wrap items-center gap-2"><button className="btn btn-outline btn-sm" type="button" disabled={!csrfToken || !!entry.blockedById} onClick={() => { write.reset(); setSelected({ entry, mode: "restore" }); }}><RotateCcw size={16}/>{t("restore")}</button>
          <button className="btn btn-error btn-outline btn-sm" type="button" disabled={!csrfToken} onClick={() => { write.reset(); setSelected({ entry, mode: "purge" }); }}><Trash2 size={16}/>{t("purge")}</button></div>
      </div></article>)}</div><Pagination data={query.data} onPage={setPage}/>
    </>}
    {selected?.mode === "restore" && <RestorationDialog entry={selected.entry} onClose={() => setSelected(undefined)}/>}
    {selected?.mode === "purge" && <Modal title={t("purge")} onClose={() => setSelected(undefined)} pending={write.isPending}>
      <div className="space-y-4"><p>{selected.entry.manufacturerName} {selected.entry.modelName}</p>
      {preview.isPending ? <Loading/> : preview.isError ? <ErrorNotice error={preview.error} retry={() => void preview.refetch()}/> : <><p className="text-error font-medium">{t("purgeWarning")}</p><ul>{Object.entries(preview.data.data.counts).filter(([,value]) => value > 0).map(([key,value]) => <li key={key}>{t(`counts.${key}`)}: {value}</li>)}</ul></>}
      {write.isError && <ErrorNotice error={write.error} retry={() => { write.reset(); void preview.refetch(); }}/>}
      <div className="flex flex-wrap justify-end gap-2"><button className="btn" type="button" onClick={() => setSelected(undefined)} disabled={write.isPending}>{t("cancel")}</button><button type="button" className="btn btn-error" disabled={write.isPending || !preview.data?.version || preview.isFetching} onClick={() => write.mutate()}>{t("confirmPurge")}</button></div></div>
    </Modal>}
  </>;
}
