import { GlobalRegistrator } from "@happy-dom/global-registrator";
import { afterEach } from "bun:test";

// Happy DOM supplies the document, while Bun must keep its native HTTP types for server tests.
const nativeNetworking = Object.fromEntries(
  ["fetch", "Request", "Response", "Headers", "URL", "URLSearchParams", "AbortController", "AbortSignal", "ReadableStream"]
    .map((name) => [name, Object.getOwnPropertyDescriptor(globalThis, name)!]),
);
GlobalRegistrator.register({ url: "https://cartrack.example.invalid/" });
Object.defineProperties(globalThis, nativeNetworking);

const { cleanup, configure } = await import("@testing-library/react");
configure({ asyncUtilTimeout: 5_000 });
afterEach(cleanup);
