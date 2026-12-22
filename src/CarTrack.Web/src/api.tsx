import { createContext, useContext, useMemo, type ReactNode } from "react";

export type UserTheme = "System" | "Light" | "Dark";
export type CurrentUser = { id: string; displayName: string | null; language: "de" | "en" | null; theme: UserTheme; isAdmin: boolean;
  defaultPlateCountryCode?: string | null; today?: string };
export type Problem = { code?: string; conflictingEventIds?: string[]; existingVehicleId?: string; conflictingPeriodId?: string;
  conflictingAssignmentId?: string; conflicts?: { kind: string; id: string; code: string; conflictingId?: string; conflictingKind?: string }[] };

export class ApiError extends Error {
  constructor(public readonly status: number, public readonly problem: Problem) {
    super(problem.code ?? `HTTP ${status}`);
  }
}

type Options = { method?: "GET" | "POST" | "PUT" | "PATCH" | "DELETE"; body?: unknown; raw?: Blob; contentType?: string; version?: string; signal?: AbortSignal };
export type ApiResult<T> = { data: T; version: string | null };

type Session = { user: CurrentUser; csrfToken?: string; onExpired: () => void; onCountryChanged: (countryCode: string | null) => void };
const SessionContext = createContext<Session | null>(null);

export function SessionProvider({ value, children }: { value: Session; children: ReactNode }) {
  return <SessionContext.Provider value={value}>{children}</SessionContext.Provider>;
}

export function useSession() {
  const session = useContext(SessionContext);
  if (!session) throw new Error("An authenticated session is required.");
  return session;
}

export function useApi() {
  const { csrfToken, onExpired, user } = useSession();
  return useMemo(() => {
    async function send(path: string, options: Options = {}): Promise<Response> {
      const method = options.method ?? "GET";
      const headers = new Headers({ "X-CarTrack-User": user.id });
      if (method !== "GET") {
        if (!csrfToken) throw new ApiError(400, { code: "csrf_unavailable" });
        headers.set("X-CSRF-TOKEN", csrfToken);
      }
      if (options.version) headers.set("If-Match", options.version);
      if (options.raw) headers.set("Content-Type", options.contentType ?? "application/octet-stream");
      else if (options.body !== undefined) headers.set("Content-Type", "application/json");
      const response = await fetch(path, { method, headers, body: options.raw ?? (options.body === undefined ? undefined : JSON.stringify(options.body)),
        signal: options.signal, cache: "no-store", credentials: "same-origin" });
      if (!response.ok) {
        if (response.status === 401) onExpired();
        let error: Problem = {};
        try { error = await response.json() as Problem; } catch { /* A response may be empty. */ }
        throw new ApiError(response.status, error);
      }
      return response;
    }
    async function request<T>(path: string, options: Options = {}): Promise<ApiResult<T>> {
      const response = await send(path, options);
      return { data: response.status === 204 ? undefined as T : await response.json() as T, version: response.headers.get("ETag") };
    }
    async function get<T>(path: string, signal?: AbortSignal): Promise<T> {
      return (await request<T>(path, { signal })).data;
    }
    async function download(path: string, signal?: AbortSignal): Promise<Blob> {
      return (await send(path, { signal })).blob();
    }
    return { request, get, download };
  }, [csrfToken, onExpired, user.id]);
}

export function useSessionFetch() {
  const { user, onExpired } = useSession();
  return useMemo(() => async (path: string, options: RequestInit = {}) => {
    const headers = new Headers(options.headers);
    headers.set("X-CarTrack-User", user.id);
    const response = await fetch(path, { ...options, headers, credentials: "same-origin" });
    if (response.status === 401) onExpired();
    return response;
  }, [user.id, onExpired]);
}
