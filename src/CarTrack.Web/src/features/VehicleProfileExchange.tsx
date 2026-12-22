import { useEffect, useRef, useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Download, Upload } from "lucide-react";
import { useNavigate } from "react-router";
import { useTranslation } from "react-i18next";
import { useApi, useSession } from "../api";
import { Modal } from "../components/Modal";
import { ErrorNotice } from "../components/Shared";

export function VehicleExportButton({ vehicleId }: { vehicleId: string }) {
  const { t } = useTranslation("app");
  const api = useApi();
  const [dialog, setDialog] = useState(false);
  const [includeVin, setIncludeVin] = useState(false);
  const [includePlates, setIncludePlates] = useState(false);
  const activeRequest = useRef<AbortController | null>(null);
  useEffect(() => () => activeRequest.current?.abort(), []);
  const download = useMutation({
    mutationFn: async () => {
      activeRequest.current = new AbortController();
      const params = new URLSearchParams({ includeVin: String(includeVin), includePlates: String(includePlates) });
      return api.download(`/api/v1/vehicles/${encodeURIComponent(vehicleId)}/profile-export?${params}`, activeRequest.current.signal);
    },
    onSuccess: blob => {
      if (activeRequest.current?.signal.aborted) return;
      const url = URL.createObjectURL(blob);
      const link = document.createElement("a");
      link.href = url;
      link.download = "cartrack-vehicle.zip";
      document.body.append(link);
      link.click();
      link.remove();
      // Safari may start reading the URL asynchronously after the link is clicked.
      window.setTimeout(() => URL.revokeObjectURL(url), 1000);
      setDialog(false);
    },
  });
  return <>
    <button className="btn btn-outline" type="button" onClick={() => { setIncludeVin(false); setIncludePlates(false); download.reset(); setDialog(true); }}>
      <Download size={18}/>{t("exchange.export")}
    </button>
    {dialog && <Modal title={t("exchange.export")} pending={download.isPending} onClose={() => setDialog(false)}>
      <form className="space-y-4" onSubmit={event => { event.preventDefault(); download.mutate(); }}>
        <p className="text-sm">{t("exchange.exportDescription")}</p>
        <label className="flex items-center gap-2"><input className="checkbox" type="checkbox" checked={includeVin} onChange={event => setIncludeVin(event.target.checked)}/>{t("exchange.includeVin")}</label>
        <label className="flex items-center gap-2"><input className="checkbox" type="checkbox" checked={includePlates} onChange={event => setIncludePlates(event.target.checked)}/>{t("exchange.includePlates")}</label>
        {download.isError && <ErrorNotice error={download.error}/>}
        <button type="submit" className="btn btn-primary" disabled={download.isPending}>{t("exchange.download")}</button>
      </form>
    </Modal>}
  </>;
}

export function VehicleImportButton() {
  const { t } = useTranslation("app");
  const api = useApi();
  const client = useQueryClient();
  const { csrfToken } = useSession();
  const navigate = useNavigate();
  const [dialog, setDialog] = useState(false);
  const [file, setFile] = useState<File>();
  const activeRequest = useRef<AbortController | null>(null);
  useEffect(() => () => activeRequest.current?.abort(), []);
  const upload = useMutation({
    mutationFn: async (archive: File) => {
      activeRequest.current = new AbortController();
      return (await api.request<{ id: string }>("/api/v1/vehicles/profile-import", {
        method: "POST", raw: archive, contentType: "application/zip", signal: activeRequest.current.signal,
      })).data;
    },
    onSuccess: async result => {
      await client.invalidateQueries();
      if (!activeRequest.current?.signal.aborted) navigate(`/vehicles/${encodeURIComponent(result.id)}`);
    },
  });
  return <>
    <button className="btn btn-outline" type="button" disabled={!csrfToken} onClick={() => { setFile(undefined); upload.reset(); setDialog(true); }}>
      <Upload size={18}/>{t("exchange.import")}
    </button>
    {dialog && <Modal title={t("exchange.import")} pending={upload.isPending} onClose={() => setDialog(false)}>
      <form className="space-y-4" onSubmit={event => { event.preventDefault(); if (file) upload.mutate(file); }}>
        <p className="text-sm">{t("exchange.importDescription")}</p>
        <label className="flex flex-col gap-2">{t("exchange.archive")}<input type="file" accept=".zip,application/zip" className="file-input file-input-bordered w-full" required
          disabled={upload.isPending} onChange={event => setFile(event.target.files?.[0])}/></label>
        {upload.isError && <ErrorNotice error={upload.error}/>}
        <button type="submit" className="btn btn-primary" disabled={!file || !csrfToken || upload.isPending}>{t("exchange.import")}</button>
      </form>
    </Modal>}
  </>;
}
