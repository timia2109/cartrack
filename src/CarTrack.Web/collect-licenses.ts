import { mkdir, readdir, realpath, rm } from "node:fs/promises";
import { dirname, join, resolve } from "node:path";

type PackageMetadata = {
  name: string;
  version: string;
  license?: string;
  dependencies?: Record<string, string>;
};

const projectDirectory = import.meta.dir;

async function locatePackage(name: string, from: string): Promise<string> {
  let directory = from;
  while (true) {
    const candidate = join(directory, "node_modules", name);
    if (await Bun.file(join(candidate, "package.json")).exists()) return realpath(candidate);
    const parent = dirname(directory);
    if (parent === directory) throw new Error(`The runtime package ${name} could not be located.`);
    directory = parent;
  }
}

export async function collectFrontendLicenses(outputDirectory: string) {
  const root = await Bun.file(join(projectDirectory, "package.json")).json() as PackageMetadata;
  const direct = [...Object.keys(root.dependencies ?? {}), "tailwindcss", "daisyui"];
  const pending = direct.map(name => ({ name, from: projectDirectory }));
  const visited = new Set<string>();
  const entries: { name: string; version: string; license: string; files: string[] }[] = [];
  const destination = resolve(outputDirectory, "npm");
  await rm(destination, { recursive: true, force: true });
  await mkdir(destination, { recursive: true });

  while (pending.length) {
    const item = pending.shift()!;
    const directory = await locatePackage(item.name, item.from);
    if (visited.has(directory)) continue;
    visited.add(directory);
    const metadata = await Bun.file(join(directory, "package.json")).json() as PackageMetadata;
    const notices = (await readdir(directory, { withFileTypes: true }))
      .filter(file => file.isFile() && /^(licen[cs]e|notice|copying|third[-_ ]party)/i.test(file.name))
      .map(file => file.name).sort();
    if (!metadata.license || notices.length === 0)
      throw new Error(`Missing license metadata or text for ${metadata.name}@${metadata.version}.`);
    const folder = `${metadata.name.replaceAll("/", "__")}@${metadata.version}`;
    await mkdir(join(destination, folder), { recursive: true });
    for (const notice of notices)
      await Bun.write(join(destination, folder, notice + ".txt"), Bun.file(join(directory, notice)));
    entries.push({ name: metadata.name, version: metadata.version, license: metadata.license,
      files: notices.map(notice => `${folder}/${notice}.txt`) });
    for (const name of Object.keys(metadata.dependencies ?? {}))
      pending.push({ name, from: directory });
  }

  entries.sort((left, right) => left.name.localeCompare(right.name) || left.version.localeCompare(right.version));
  await Bun.write(join(destination, "manifest.json"), JSON.stringify(entries, null, 2) + "\n");
  return entries.length;
}
