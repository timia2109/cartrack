import { expect, test } from "bun:test";
import { createDevProxy, isBackendPath, parseLoopbackOrigin } from "../dev-proxy";

test("limits the development proxy to backend paths and loopback origins", () => {
  expect(isBackendPath("/api/v1/vehicles")).toBe(true);
  expect(isBackendPath("/api")).toBe(true);
  expect(isBackendPath("/openapi/v1.json")).toBe(true);
  expect(isBackendPath("/scalar/v1")).toBe(true);
  expect(isBackendPath("/signin-oidc")).toBe(true);
  expect(isBackendPath("/api-like-ui-route")).toBe(false);
  expect(isBackendPath("/garage")).toBe(false);
  expect(parseLoopbackOrigin("http://127.0.0.1:8080").origin).toBe("http://127.0.0.1:8080");
  expect(() => parseLoopbackOrigin("https://example.invalid")).toThrow();
  expect(() => parseLoopbackOrigin("http://127.0.0.1:8080/api")).toThrow();
});

test("relays backend requests, preserves redirects and cookies, and rejects forwarded headers", async () => {
  const backend = Bun.serve({
    hostname: "127.0.0.1",
    port: 0,
    async fetch(request) {
      if (new URL(request.url).pathname === "/auth/login") {
        const headers = new Headers({ location: "https://identity.invalid/authorize" });
        headers.append("set-cookie", "fictional-a=1; HttpOnly");
        headers.append("set-cookie", "fictional-b=2; HttpOnly");
        return new Response(null, { status: 302, headers });
      }
      return Response.json({
        method: request.method,
        body: await request.text(),
        host: request.headers.get("host"),
        cookie: request.headers.get("cookie"),
        forwarded: request.headers.get("x-forwarded-host"),
      });
    },
  });

  try {
    const publicOrigin = new URL("http://127.0.0.1:3000");
    const proxy = createDevProxy(backend.url, publicOrigin);
    const response = await proxy(new Request(new URL("/api/v1/fictional", publicOrigin), {
      method: "POST",
      headers: { cookie: "fictional=fixture", "x-forwarded-host": "untrusted.invalid" },
      body: "fictional test payload",
    }));

    expect(await response.json()).toEqual({
      method: "POST",
      body: "fictional test payload",
      host: "127.0.0.1:3000",
      cookie: "fictional=fixture",
      forwarded: null,
    });

    const redirect = await proxy(new Request(new URL("/auth/login", publicOrigin)));
    expect(redirect.status).toBe(302);
    expect(redirect.headers.get("location")).toBe("https://identity.invalid/authorize");
    expect(redirect.headers.getSetCookie()).toEqual(["fictional-a=1; HttpOnly", "fictional-b=2; HttpOnly"]);
  } finally {
    backend.stop(true);
  }
});
