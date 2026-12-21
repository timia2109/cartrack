export function parseLoopbackOrigin(value: string): URL {
  const origin = new URL(value);
  if (
    !["http:", "https:"].includes(origin.protocol) ||
    !["localhost", "127.0.0.1", "[::1]"].includes(origin.hostname) ||
    origin.username || origin.password || origin.pathname !== "/" || origin.search || origin.hash
  ) {
    throw new Error("CARTRACK_API_ORIGIN must be a local HTTP(S) origin.");
  }
  return origin;
}

const backendPrefixes = ["/api", "/auth", "/health", "/openapi", "/scalar"];
const callbackPaths = ["/signin-oidc", "/signout-callback-oidc", "/signout-oidc"];

export function isBackendPath(path: string): boolean {
  return backendPrefixes.some((prefix) => path === prefix || path.startsWith(`${prefix}/`)) ||
    callbackPaths.includes(path);
}

function removeHopByHopHeaders(headers: Headers): void {
  const connectionHeaders = headers.get("connection")?.split(",").map((name) => name.trim()).filter(Boolean) ?? [];
  for (const header of connectionHeaders) {
    headers.delete(header);
  }
  for (const header of ["connection", "keep-alive", "proxy-authenticate", "proxy-authorization", "te", "trailer", "transfer-encoding", "upgrade"]) {
    headers.delete(header);
  }
}

export function createDevProxy(backend: URL, publicOrigin: URL) {
  return async (request: Request): Promise<Response> => {
    const incoming = new URL(request.url);
    if (!isBackendPath(incoming.pathname)) {
      return new Response(null, { status: 404 });
    }

    const target = new URL(backend);
    target.pathname = incoming.pathname;
    target.search = incoming.search;

    const headers = new Headers(request.headers);
    removeHopByHopHeaders(headers);
    for (const name of [...headers.keys()]) {
      if (name === "forwarded" || name.startsWith("x-forwarded-")) {
        headers.delete(name);
      }
    }
    headers.set("host", publicOrigin.host);
    headers.set("accept-encoding", "identity");

    try {
      const response = await fetch(target, {
        method: request.method,
        headers,
        body: request.body,
        signal: request.signal,
        redirect: "manual",
      });
      const responseHeaders = new Headers(response.headers);
      removeHopByHopHeaders(responseHeaders);
      return new Response(response.body, {
        status: response.status,
        statusText: response.statusText,
        headers: responseHeaders,
      });
    } catch {
      return new Response("CarTrack backend is unavailable.", { status: 502 });
    }
  };
}
