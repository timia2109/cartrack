import tailwind from "bun-plugin-tailwind";
import { cp, mkdir } from "node:fs/promises";
import { collectFrontendLicenses } from "./collect-licenses";

const result = await Bun.build({
  entrypoints: ["./index.html"],
  outdir: "../CarTrack.Api/wwwroot",
  target: "browser",
  publicPath: "/",
  minify: true,
  plugins: [tailwind],
});

if (!result.success) {
  throw new AggregateError(result.logs, "CarTrack frontend build failed.");
}

await cp("./public/brand", "../CarTrack.Api/wwwroot/brand", { recursive: true });

await mkdir("../CarTrack.Api/wwwroot/licenses", { recursive: true });
await Bun.write("../CarTrack.Api/wwwroot/licenses/inter.txt", Bun.file("./node_modules/@fontsource-variable/inter/LICENSE"));

const licenses = await collectFrontendLicenses("../CarTrack.Api/wwwroot/licenses");
console.log(`Built ${result.outputs.length} frontend files and included ${licenses} npm package notices.`);
