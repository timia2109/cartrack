import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { useApi, useSession } from "../api";
import { ErrorNotice, Loading } from "../components/Shared";

type KeyMetadata = { id: string; name: string; createdAt: string; expiresAt: string | null; revokedAt: string | null };
type CreatedKey = { key: KeyMetadata; secret: string };
const path = "/api/v1/me/api-keys";

export function ApiKeysPanel() {
  const { t, i18n } = useTranslation("app");
  const api = useApi();
  const { csrfToken } = useSession();
  const client = useQueryClient();
  const [name, setName] = useState("");
  const [expiry, setExpiry] = useState("");
  const [secret, setSecret] = useState<string>();
  const keys = useQuery({ queryKey: ["api-keys"], queryFn: ({ signal }) => api.get<KeyMetadata[]>(path, signal) });
  const refresh = () => client.invalidateQueries({ queryKey: ["api-keys"] });
  const create = useMutation({ gcTime: 0, mutationFn: async () => {
    const result = await api.request<CreatedKey>(path, { method: "POST", body: { name, expiresAt: expiry ? new Date(expiry).toISOString() : null } });
    return result.data.secret;
  }, onSuccess: newSecret => { setSecret(newSecret); setName(""); setExpiry(""); void refresh(); } });
  const revoke = useMutation({ mutationFn: (id: string) => api.request(`${path}/${id}`, { method: "DELETE" }), onSuccess: refresh });
  const formatDate = (date: string) => new Date(date).toLocaleString(i18n.language);

  return <section className="rounded-box border border-base-300 bg-base-100 p-4 sm:p-5 space-y-4">
    <h2 className="font-semibold text-lg">{t("apiKeys.title")}</h2>
    <p className="text-sm">{t("apiKeys.description")} <a className="link link-primary" href="/scalar" target="_blank" rel="noreferrer">{t("apiKeys.reference")}</a></p>
    <form className="flex gap-3 flex-wrap items-end" onSubmit={event => { event.preventDefault(); create.mutate(); }}>
      <label className="form-control flex flex-col gap-1"><span>{t("apiKeys.name")}</span><input className="input" required maxLength={100} value={name} onChange={event => setName(event.target.value)} /></label>
      <label className="form-control flex flex-col gap-1"><span>{t("apiKeys.expiry")}</span><input className="input" type="datetime-local" value={expiry} onChange={event => setExpiry(event.target.value)} /></label>
      <button className="btn btn-primary" type="submit" disabled={!csrfToken || !name.trim() || create.isPending || !!secret}>{t("apiKeys.create")}</button>
    </form>
    {create.isError && <ErrorNotice error={create.error} />}
    {secret && <div className="alert flex flex-col items-start" role="status">
      <p>{t("apiKeys.once")}</p>
      <textarea className="textarea w-full font-mono" rows={2} aria-label={t("apiKeys.secret")} readOnly value={secret} />
      <button className="btn btn-sm" type="button" onClick={() => { setSecret(undefined); create.reset(); }}>{t("apiKeys.dismiss")}</button>
    </div>}
    {keys.isPending && <Loading />}
    {keys.isError && <ErrorNotice error={keys.error} />}
    {revoke.isError && <ErrorNotice error={revoke.error} />}
    {keys.data?.length === 0 && <p>{t("apiKeys.empty")}</p>}
    <ul className="divide-y divide-base-300">{keys.data?.map(key => {
      const inactive = !!key.revokedAt || !!key.expiresAt && Date.parse(key.expiresAt) <= Date.now();
      return <li key={key.id} className="flex flex-wrap gap-3 items-center justify-between py-3">
        <div className="min-w-0 break-words"><p className="font-medium">{key.name}</p><p className="text-sm opacity-75">{t("apiKeys.created", { date: formatDate(key.createdAt) })}</p>
          <p className="text-sm opacity-75">{key.revokedAt ? t("apiKeys.revoked") : inactive ? t("apiKeys.expired") : key.expiresAt ? t("apiKeys.expires", { date: formatDate(key.expiresAt) }) : t("apiKeys.noExpiry")}</p></div>
        {!key.revokedAt && <button className="btn btn-error btn-outline btn-sm" type="button" disabled={!csrfToken || revoke.isPending} onClick={() => revoke.mutate(key.id)}>{t("apiKeys.revoke")}</button>}
      </li>;
    })}</ul>
  </section>;
}
