import { useEffect, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { UserPlus } from "lucide-react";
import { Link } from "react-router";
import { useTranslation } from "react-i18next";
import { useApi, useSession } from "../api";
import { Modal } from "../components/Modal";
import { ErrorNotice, Loading, PageTitle, Pagination } from "../components/Shared";
import { PrivateVehicleImage } from "../components/PrivateVehicleImage";
import { formatDate, formatNumber } from "../format";
import type { HistoricalDate, Page } from "../types";
import type { ImageGallery } from "./VehicleImageGallery";

type DirectoryUser = { id: string; displayName: string | null; userName: string | null };
type DriveSnapshot = {
  modelYear: number | null; buildYear: number | null; color: string | null; trim: string | null; powerKw: number | null;
  displacementCc: number | null; plates: { countryCode: string; displayValue: string }[]; imageCount: number;
};
type Invitation = {
  id: string; kind: "Ownership" | "Drive"; status: "Pending" | "Accepted" | "Declined" | "Cancelled"; direction: "Incoming" | "Outgoing";
  otherUser: DirectoryUser; manufacturerName: string; modelName: string; date: HistoricalDate | null; endDate: HistoricalDate | null;
  distanceKm: number | null; usageType: string | null; vehicleId: string | null; createdAt: string; respondedAt: string | null;
  driveSnapshot?: DriveSnapshot | null;
};
const route = "/api/v1/sharing/invitations";
const userLabel = (user: DirectoryUser) => [user.displayName, user.userName && user.userName !== user.displayName ? `@${user.userName}` : null].filter(Boolean).join(" · ");

export function InviteButton({ vehicleId, drivingEventId }: { vehicleId: string; drivingEventId?: string }) {
  const { t } = useTranslation("app");
  const { csrfToken } = useSession();
  const [dialog, setDialog] = useState(false);
  const label = t(drivingEventId ? "sharing.proposeDriver" : "sharing.inviteOwner");
  return <>
    <button className="btn btn-outline btn-sm" type="button" disabled={!csrfToken} onClick={() => setDialog(true)}><UserPlus size={16}/>{label}</button>
    {dialog && <InviteDialog vehicleId={vehicleId} drivingEventId={drivingEventId} title={label} onClose={() => setDialog(false)}/>}
  </>;
}

function InviteDialog({ vehicleId, drivingEventId, title, onClose }: { vehicleId: string; drivingEventId?: string; title: string; onClose: () => void }) {
  const { t } = useTranslation("app");
  const api = useApi();
  const client = useQueryClient();
  const [input, setInput] = useState("");
  const [search, setSearch] = useState("");
  const [recipient, setRecipient] = useState<DirectoryUser | undefined>();
  const [confirmHistoricalProfile, setConfirmHistoricalProfile] = useState(false);
  const [imageIds, setImageIds] = useState<string[]>([]);
  const [sent, setSent] = useState(false);
  useEffect(() => {
    const timer = setTimeout(() => setSearch(input.trim()), 300);
    return () => clearTimeout(timer);
  }, [input]);
  const users = useQuery({ queryKey: ["sharing-directory", search], queryFn: ({ signal }) =>
    api.get<{ users: DirectoryUser[] }>(`/api/v1/sharing/users?${new URLSearchParams({ q: search })}`, signal), enabled: search.length >= 2 });
  const images = useQuery({ queryKey: ["vehicle-images", vehicleId], queryFn: ({ signal }) =>
    api.get<ImageGallery>(`/api/v1/vehicles/${vehicleId}/images`, signal), enabled: !!drivingEventId && confirmHistoricalProfile });
  const send = useMutation({
    mutationFn: async (recipientId: string) => api.request<{ id: string }>(route, { method: "POST", body: {
      vehicleId, recipientId, drivingEventId,
      confirmHistoricalProfile: drivingEventId ? confirmHistoricalProfile : undefined,
      imageIds: drivingEventId && confirmHistoricalProfile ? imageIds : undefined,
    } }),
    onSuccess: async () => { setSent(true); await client.invalidateQueries({ queryKey: ["sharing-invitations"] }); },
  });
  return <Modal title={title} pending={send.isPending} onClose={onClose}>
    {sent ? <div className="space-y-3"><p role="status">{t("sharing.sent")}</p><Link className="btn btn-primary" to="/invitations" onClick={onClose}>{t("nav.invitations")}</Link></div> :
      <form className="space-y-3" onSubmit={event => { event.preventDefault(); if (recipient) send.mutate(recipient.id); }}>
        <label className="flex flex-col gap-1">{t("sharing.searchUsers")}
          <input type="search" value={input} maxLength={100} className="input input-bordered w-full"
            onChange={event => { setInput(event.target.value); setRecipient(undefined); }} />
        </label>
        {search.length >= 2 && input.trim() === search && (users.isPending ? <Loading/> : users.isError ? <ErrorNotice error={users.error}/> :
          users.data.users.length === 0 ? <p>{t("noResults")}</p> : <ul className="space-y-2">{users.data.users.map(user =>
            <li key={user.id}><label className="flex flex-wrap gap-2 items-center p-2 rounded-lg border border-base-300">
              <input type="radio" name="recipient" className="radio" checked={recipient?.id === user.id} onChange={() => setRecipient(user)}/>
              {userLabel(user)}
            </label></li>)}</ul>)}
        {drivingEventId && <fieldset className="space-y-3 rounded-box border border-base-300 p-3">
          <legend className="font-semibold">{t("sharing.snapshot")}</legend>
          <p className="text-sm">{t("sharing.snapshotDescription")}</p>
          <label className="flex items-start gap-2 text-sm"><input type="checkbox" className="checkbox" checked={confirmHistoricalProfile}
            onChange={event => { setConfirmHistoricalProfile(event.target.checked); if (!event.target.checked) setImageIds([]); }}/>
            {t("sharing.confirmHistoricalProfile")}</label>
          {confirmHistoricalProfile && <>
            <p className="text-sm">{t("sharing.selectPhotos")}</p>
            {images.isPending ? <Loading/> : images.isError ? <ErrorNotice error={images.error}/> : <div className="grid grid-cols-2 sm:grid-cols-3 gap-2">
              {images.data.images.map(image => <label key={image.id} className="p-2 rounded-lg border border-base-300 flex flex-col gap-2 cursor-pointer">
                <PrivateVehicleImage vehicleId={vehicleId} imageId={image.id} className="aspect-video rounded-md"/>
                <span className="text-xs flex gap-2 items-center"><input type="checkbox" className="checkbox checkbox-sm" checked={imageIds.includes(image.id)}
                  onChange={event => setImageIds(ids => event.target.checked ? [...ids, image.id] : ids.filter(id => id !== image.id))}/>
                  {image.sourceTitle ?? t("images.vehicleImage")}</span>
              </label>)}
            </div>}
          </>}
        </fieldset>}
        {send.isError && <ErrorNotice error={send.error}/>}
        <button type="submit" className="btn btn-primary" disabled={!recipient || send.isPending}>{t("sharing.send")}</button>
      </form>}
  </Modal>;
}

export function SharingPage() {
  const { t, i18n } = useTranslation("app");
  const { csrfToken } = useSession();
  const api = useApi();
  const client = useQueryClient();
  const [page, setPage] = useState(1);
  const query = useQuery({ queryKey: ["sharing-invitations", page], queryFn: ({ signal }) =>
    api.get<Page & { invitations: Invitation[] }>(`${route}?page=${page}&limit=25`, signal) });
  const response = useMutation({ mutationFn: async ({ id, action }: { id: string; action: "accept" | "decline" | "cancel" }) =>
    api.request(`${route}/${id}/${action}`, { method: "POST" }), onSuccess: () => client.invalidateQueries() });
  const language = i18n.resolvedLanguage ?? "en";
  return <>
    <PageTitle title={t("nav.invitations")}/>
    {response.isError && <ErrorNotice error={response.error}/>}
    {query.isPending ? <Loading/> : query.isError ? <ErrorNotice error={query.error} retry={() => void query.refetch()}/> :
      query.data.invitations.length === 0 ? <p>{t("sharing.empty")}</p> : <>
        <ul className="space-y-3">{query.data.invitations.map(invite => <li key={invite.id} className="p-4 rounded-box border border-base-300 bg-base-100 space-y-3">
          <div className="flex flex-wrap justify-between gap-2"><h2 className="text-lg font-semibold">{invite.manufacturerName} {invite.modelName}</h2><span className="badge badge-outline">{t(`sharing.status.${invite.status}`)}</span></div>
          <p>{t(`sharing.kind.${invite.kind}`)} · {t(`sharing.direction.${invite.direction}`, { user: userLabel(invite.otherUser) || t("unknown") })}</p>
          {invite.kind === "Drive" && <p className="text-sm">{formatDate(invite.date, language, t("unknown"))}{invite.endDate ? ` – ${formatDate(invite.endDate, language, t("unknown"))}` : ""}
            {invite.distanceKm != null && ` · ${formatNumber(invite.distanceKm, language, "—")} km`}
            {invite.usageType && ` · ${t(`usageTypes.${invite.usageType}`)}`}
          </p>}
          {invite.driveSnapshot && <DriveSnapshotPreview snapshot={invite.driveSnapshot}/>}
          <div className="flex flex-wrap gap-2">
            {invite.vehicleId && <Link className="btn btn-sm btn-outline" to={`/vehicles/${invite.vehicleId}`}>{t("openVehicle")}</Link>}
            {invite.status === "Pending" && invite.direction === "Incoming" && <button className="btn btn-primary btn-sm" type="button" disabled={!csrfToken || response.isPending} onClick={() => response.mutate({ id: invite.id, action: "accept" })}>{t("sharing.accept")}</button>}
            {invite.status === "Pending" && <button className="btn btn-sm btn-outline" type="button" disabled={!csrfToken || response.isPending} onClick={() => response.mutate({ id: invite.id, action: invite.direction === "Incoming" ? "decline" : "cancel" })}>{t(invite.direction === "Incoming" ? "sharing.decline" : "sharing.cancel")}</button>}
          </div>
        </li>)}</ul>
        <Pagination data={query.data} onPage={setPage}/>
      </>}
  </>;
}

function DriveSnapshotPreview({ snapshot }: { snapshot: DriveSnapshot }) {
  const { t, i18n } = useTranslation("app");
  const number = (value: number) => formatNumber(value, i18n.resolvedLanguage ?? "en", "—");
  const fields = [
    ["modelYear", snapshot.modelYear], ["buildYear", snapshot.buildYear], ["color", snapshot.color], ["trim", snapshot.trim],
    ["technical.powerKw", snapshot.powerKw == null ? null : `${number(snapshot.powerKw)} kW`],
    ["technical.displacementCc", snapshot.displacementCc == null ? null : `${number(snapshot.displacementCc)} cm³`],
  ] as const;
  return <section className="rounded-lg border border-base-300 p-3 space-y-2">
    <h3 className="font-semibold">{t("sharing.snapshot")}</h3>
    <dl className="grid gap-2 grid-cols-2 sm:grid-cols-3 text-sm">{fields.filter(([, value]) => value != null).map(([field, value]) =>
      <div key={field}><dt className="opacity-75">{t(field)}</dt><dd className="font-medium">{value}</dd></div>)}</dl>
    {snapshot.plates.length > 0 && <div className="text-sm flex flex-wrap gap-2">
      <span>{t("plate")}:</span>{snapshot.plates.map((plate, index) => <span key={index} className="rounded-md border border-base-300 bg-base-200 px-2 py-1 font-mono">{plate.countryCode} · {plate.displayValue}</span>)}
    </div>}
    <p className="text-sm">{t("sharing.selectedPhotos", { count: snapshot.imageCount })}</p>
  </section>;
}

type Owners = { owners: DirectoryUser[]; isCurrentOwner: boolean };
export function SharedOwnershipSection({ vehicleId }: { vehicleId: string }) {
  const { t } = useTranslation("app");
  const { csrfToken, user } = useSession();
  const api = useApi();
  const client = useQueryClient();
  const route = `/api/v1/vehicles/${vehicleId}`;
  const query = useQuery({ queryKey: ["vehicle-owners", vehicleId], queryFn: ({ signal }) => api.get<Owners>(`${route}/owners`, signal) });
  const [end, setEnd] = useState(false);
  const [date, setDate] = useState(user.today ?? "");
  const [historicalProfile, setHistoricalProfile] = useState<boolean>();
  const [historicalImageIds, setHistoricalImageIds] = useState<string[]>([]);
  const retrospective = !!user.today && date < user.today;
  const historicalImages = useQuery({ queryKey: ["vehicle-images", vehicleId], queryFn: ({ signal }) =>
    api.get<ImageGallery>(`${route}/images`, signal), enabled: end && retrospective && historicalProfile === true });
  const finish = useMutation({
    mutationFn: async () => {
      const [year, month, day] = date.split("-").map(Number);
      return api.request(`${route}/ownership/end`, { method: "POST", body: { date: { year, month, day },
        confirmHistoricalProfile: retrospective ? historicalProfile : undefined,
        imageIds: retrospective && historicalProfile ? historicalImageIds : undefined } });
    },
    onSuccess: async () => { setEnd(false); await client.invalidateQueries(); },
  });
  if (query.isPending) return null;
  if (query.isError) return <ErrorNotice error={query.error} retry={() => void query.refetch()}/>;
  if (!query.data.isCurrentOwner && !query.data.owners.length) return null;
  return <section className="rounded-box border border-base-300 bg-base-100 p-4 space-y-3">
    <h2 className="text-lg font-semibold">{t("sharing.owners")}</h2>
    <ul className="space-y-1">{query.data.owners.map(owner => <li key={owner.id}>{userLabel(owner) || t("unknown")}{owner.id === user.id && ` · ${t("sharing.you")}`}</li>)}</ul>
    {query.data.isCurrentOwner && <div className="flex flex-wrap gap-2">
      <InviteButton vehicleId={vehicleId}/>
      {query.data.owners.length > 1 && <button type="button" className="btn btn-outline btn-sm" disabled={!csrfToken} onClick={() => { finish.reset(); setDate(user.today ?? ""); setHistoricalProfile(undefined); setHistoricalImageIds([]); setEnd(true); }}>{t("sharing.endOwnership")}</button>}
    </div>}
    {end && <Modal title={t("sharing.endOwnership")} pending={finish.isPending} onClose={() => setEnd(false)}>
      <form className="space-y-3" onSubmit={event => { event.preventDefault(); finish.mutate(); }}>
        <p>{t("sharing.endDescription")}</p>
        <label className="flex flex-col gap-1">{t("date")}<input type="date" className="input input-bordered w-full" required value={date} onChange={event => {
          setDate(event.target.value); setHistoricalProfile(undefined); setHistoricalImageIds([]);
        }}/></label>
        {retrospective && <fieldset className="space-y-3 rounded-box border border-base-300 p-3">
          <legend className="font-semibold">{t("sharing.snapshot")}</legend>
          <p className="text-sm">{t("sharing.retroactiveEndDescription")}</p>
          <label className="flex gap-2 items-start text-sm"><input type="radio" name="historical-profile" className="radio" checked={historicalProfile === true}
            onChange={() => setHistoricalProfile(true)}/>{t("sharing.confirmDepartureProfile")}</label>
          <label className="flex gap-2 items-start text-sm"><input type="radio" name="historical-profile" className="radio" checked={historicalProfile === false}
            onChange={() => { setHistoricalProfile(false); setHistoricalImageIds([]); }}/>{t("sharing.keepBasicHistoricalProfile")}</label>
          {historicalProfile === true && <>
            <p className="text-sm">{t("sharing.selectPhotos")}</p>
            {historicalImages.isPending ? <Loading/> : historicalImages.isError ? <ErrorNotice error={historicalImages.error}/> : <div className="grid grid-cols-2 sm:grid-cols-3 gap-2">
              {historicalImages.data?.images.map(image => <label key={image.id} className="p-2 rounded-lg border border-base-300 flex flex-col gap-2 cursor-pointer">
                <PrivateVehicleImage vehicleId={vehicleId} imageId={image.id} className="aspect-video rounded-md"/>
                <span className="text-xs flex gap-2 items-center"><input type="checkbox" className="checkbox checkbox-sm" checked={historicalImageIds.includes(image.id)}
                  onChange={event => setHistoricalImageIds(ids => event.target.checked ? [...ids, image.id] : ids.filter(id => id !== image.id))}/>
                  {image.sourceTitle ?? t("images.vehicleImage")}</span>
              </label>)}
            </div>}
          </>}
        </fieldset>}
        {finish.isError && <ErrorNotice error={finish.error}/>}
        <button type="submit" className="btn btn-primary" disabled={!date || !csrfToken || finish.isPending || (retrospective && historicalProfile === undefined)}>{t("sharing.endOwnership")}</button>
      </form>
    </Modal>}
  </section>;
}
