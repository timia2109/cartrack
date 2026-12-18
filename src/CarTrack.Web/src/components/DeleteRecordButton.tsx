import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Trash2 } from "lucide-react";
import { useTranslation } from "react-i18next";
import { useApi, useSession } from "../api";
import { ErrorNotice, Loading } from "./Shared";
import { Modal } from "./Modal";

export function DeleteRecordButton({ vehicleId, kind = "Vehicle", id = vehicleId, route, onDeleted, compact = false }: {
  vehicleId: string; kind?: string; id?: string; route: string; onDeleted?: () => void; compact?: boolean;
}) {
  const { t } = useTranslation("app");
  const { csrfToken } = useSession();
  const api = useApi();
  const client = useQueryClient();
  const [open, setOpen] = useState(false);
  const preview = useQuery({ queryKey: ["deletion-preview", vehicleId, kind, id], enabled: open, staleTime: 0,
    queryFn: ({ signal }) => api.request<{ counts: Record<string, number> }>(`/api/v1/vehicles/${vehicleId}/deletion-preview?kind=${kind}&id=${id}`, { signal }) });
  const remove = useMutation({ mutationFn: async () => api.request(route, { method: "DELETE", version: preview.data?.version ?? undefined }),
    onSuccess: async () => { setOpen(false); await client.invalidateQueries(); onDeleted?.(); } });
  return <>
    <button className={`btn btn-error btn-outline ${compact ? "btn-sm" : ""}`} type="button" disabled={!csrfToken} onClick={() => { remove.reset(); setOpen(true); }}><Trash2 size={16}/>{t("moveToRecycle")}</button>
    {open && <Modal title={t("moveToRecycle")} onClose={() => setOpen(false)} pending={remove.isPending}>
      {preview.isPending ? <Loading/> : preview.isError ? <ErrorNotice error={preview.error} retry={() => void preview.refetch()}/> : <><p className="mb-3">{t("deleteDescription")}</p><ul className="space-y-1">{Object.entries(preview.data.data.counts).filter(([,count]) => count > 0).map(([field,count]) => <li key={field}>{t(`counts.${field}`)}: {count}</li>)}</ul></>}
      {remove.isError && <div className="mt-3"><ErrorNotice error={remove.error} retry={() => { remove.reset(); void preview.refetch(); }}/></div>}
      <div className="flex justify-end gap-2 mt-4"><button type="button" className="btn" disabled={remove.isPending} onClick={() => setOpen(false)}>{t("cancel")}</button><button type="button" className="btn btn-error" disabled={remove.isPending || !preview.data?.version || preview.isFetching} onClick={() => remove.mutate()}>{t("moveToRecycle")}</button></div>
    </Modal>}
  </>;
}
