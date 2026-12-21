import index from "./index.html";
import { createDevProxy, parseLoopbackOrigin } from "./dev-proxy";

const publicOrigin = new URL("http://127.0.0.1:3000");
const backend = parseLoopbackOrigin(Bun.env.CARTRACK_API_ORIGIN ?? "http://127.0.0.1:8080");
const proxy = createDevProxy(backend, publicOrigin);

const server = Bun.serve({
  hostname: publicOrigin.hostname,
  port: Number(publicOrigin.port),
  development: { hmr: true, console: false },
  routes: {
    "/api": proxy,
    "/api/*": proxy,
    "/auth": proxy,
    "/auth/*": proxy,
    "/health": proxy,
    "/health/*": proxy,
    "/openapi": proxy,
    "/openapi/*": proxy,
    "/scalar": proxy,
    "/scalar/*": proxy,
    "/signin-oidc": proxy,
    "/signout-callback-oidc": proxy,
    "/signout-oidc": proxy,
    "/brand/cartrack.svg": new Response(Bun.file("./public/brand/cartrack.svg")),
    "/brand/apple-touch-icon.png": new Response(Bun.file("./public/brand/apple-touch-icon.png")),
    "/brand/icon-192.png": new Response(Bun.file("./public/brand/icon-192.png")),
    "/brand/icon-512.png": new Response(Bun.file("./public/brand/icon-512.png")),
    "/brand/manifest.webmanifest": new Response(Bun.file("./public/brand/manifest.webmanifest"), { headers: { "Content-Type": "application/manifest+json" } }),
    "/*": index,
  },
});

console.log(`CarTrack development server: ${server.url}`);
