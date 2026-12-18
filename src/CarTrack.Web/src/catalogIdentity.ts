import type { ModelDetails } from "./CatalogModelDetailsPanel";

export function belongsToGeneration(identities: ModelDetails["identities"], identityId: string, generationId: string) {
  const byId = new Map(identities.map(identity => [identity.id, identity]));
  const seen = new Set<string>();
  let parent = byId.get(identityId)?.parentId;
  while (parent && !seen.has(parent)) {
    if (parent === generationId) return true;
    seen.add(parent); parent = byId.get(parent)?.parentId;
  }
  return false;
}
