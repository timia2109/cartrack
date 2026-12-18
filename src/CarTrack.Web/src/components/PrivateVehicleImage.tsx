import { useEffect, useRef, useState } from "react";
import { CarFront } from "lucide-react";
import { useSession, useSessionFetch } from "../api";

export function PrivateVehicleImage({ vehicleId, imageId, thumbnail = true, alt = "", className = "" }: {
  vehicleId: string; imageId?: string | null; thumbnail?: boolean; alt?: string; className?: string;
}) {
  const { user } = useSession();
  const request = useSessionFetch();
  const container = useRef<HTMLDivElement>(null);
  const [visible, setVisible] = useState(!thumbnail);
  const path = imageId ? `/api/v1/vehicles/${vehicleId}/images/${imageId}/content${thumbnail ? "?thumbnail=true" : ""}` : null;
  const key = `${user.id}:${path}`;
  const [image, setImage] = useState<{ key: string; url: string } | null>(null);
  useEffect(() => {
    if (visible || !container.current) return;
    if (typeof IntersectionObserver === "undefined") { setVisible(true); return; }
    const observer = new IntersectionObserver(entries => {
      if (entries.some(entry => entry.isIntersecting)) { setVisible(true); observer.disconnect(); }
    }, { rootMargin: "200px" });
    observer.observe(container.current);
    return () => observer.disconnect();
  }, [visible]);
  useEffect(() => {
    if (!path || !visible) return;
    const controller = new AbortController();
    let objectUrl: string | null = null;
    void (async () => {
      try {
        const response = await request(path, { signal: controller.signal, cache: "no-store" });
        if (!response.ok || response.headers.get("content-type") !== "image/webp") return;
        const blob = await response.blob();
        if (controller.signal.aborted) return;
        objectUrl = URL.createObjectURL(blob);
        setImage({ key, url: objectUrl });
      } catch { /* Missing or unavailable images have a local placeholder. */ }
    })();
    return () => { controller.abort(); if (objectUrl) URL.revokeObjectURL(objectUrl); };
  }, [key, path, request, visible]);
  return <div ref={container} className={`bg-base-200 flex items-center justify-center overflow-hidden ${className}`}>
    {image?.key === key ? <img src={image.url} alt={alt} className="w-full h-full object-contain" onError={() => setImage(null)}/>
      : <CarFront className="w-1/4 max-w-24 h-auto opacity-30" strokeWidth={1} aria-hidden="true"/>}
  </div>;
}
