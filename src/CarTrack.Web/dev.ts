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
    "/signin-oidc": proxy,
    "/signout-callback-oidc": proxy,
    "/signout-oidc": proxy,
    "/*": index,
  },
});

console.log(`CarTrack development server: ${server.url}`);
