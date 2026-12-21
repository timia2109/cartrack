import { useEffect, useRef, type ReactNode } from "react";
import { X } from "lucide-react";
import { useTranslation } from "react-i18next";

export function Modal({ title, children, onClose, pending = false, wide = false }: { title: string; children: ReactNode; onClose: () => void; pending?: boolean; wide?: boolean }) {
  const { t } = useTranslation("app");
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const dialog = ref.current;
    if (dialog && !dialog.open) dialog.showModal();
    return () => { if (dialog?.open) dialog.close(); };
  }, []);
  return <dialog ref={ref} className="modal modal-bottom sm:modal-middle" aria-label={title} onCancel={event => { event.preventDefault(); if (!pending) onClose(); }}>
    <div className={`modal-box app-modal-box ${wide ? "max-w-4xl" : "max-w-xl"}`}>
      <div className="flex items-center justify-between gap-2 mb-4"><h2 className="text-xl font-semibold">{title}</h2><button className="btn btn-ghost btn-sm btn-square" type="button" aria-label={t("close")} disabled={pending} onClick={onClose}><X size={20}/></button></div>
      {children}
    </div>
  </dialog>;
}
