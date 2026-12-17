import tailwind from "bun-plugin-tailwind";
import { mkdir } from "node:fs/promises";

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

await mkdir("../CarTrack.Api/wwwroot/licenses", { recursive: true });
await Bun.write("../CarTrack.Api/wwwroot/licenses/inter.txt", Bun.file("./node_modules/@fontsource-variable/inter/LICENSE"));

console.log(`Built ${result.outputs.length} frontend files and included the Inter font license.`);
