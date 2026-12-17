# AGENTS.md — CarTrack

## Mission and source of truth
Build CarTrack, a self-hosted multi-user personal vehicle history application. Read `README.md`, `docs/PRODUCT.md`, `docs/ARCHITECTURE.md`, `docs/DATA-MODEL.md`, `docs/CATALOG-SYNC.md`, `docs/DELIVERY.md`, `docs/PLAN.md`, `docs/DECISIONS.md` and `docs/PROGRESS.md` before implementing. The user’s latest explicit instructions take precedence. German conversation with the user; English code, identifiers, commit messages and technical documentation for the public repository (proposal; ask before changing the documentation language). The initial requirements documents are in German for review.

## Ask rather than assume (mandatory)
- Before making a materially unresolved product, architectural, data, licensing, security, deployment or dependency decision, ask the user. Explain options, trade-offs and a recommendation. Do not silently choose a default or implement the affected work until answered.
- Start by inspecting the repository, reporting what exists and asking the currently relevant blocking questions from DECISIONS.md. Do not repeat answered questions. Batch only related questions; avoid overwhelming the user. Continue unrelated, agreed work when safe.
- Routine reversible implementation details consistent with approved conventions do not require approval; record meaningful decisions and their rationale. If uncertain whether a decision is material, ask.
- Update DECISIONS.md with approved answers (date, choice, rationale). Do not mark recommendations as approved. If requirements conflict, stop the affected work and ask. Do not broaden scope without permission.

## Git and checkpoints (mandatory)
- Inspect `git status`, branch and recent history first; preserve existing user changes. If no Git repository exists, ask whether to initialize it; never silently overwrite files. Work on the user-authorized branch; ask if branch choice is unclear.
- Make actual local commits regularly: after each coherent, tested slice, normally several commits per milestone rather than one giant final commit. Commit initial approved scaffolding separately, then migrations, features, tests/docs as sensible cohesive changes. If a slice runs long, split it into smaller independently valid slices. Checkpoint before risky refactors.
- Before each commit: inspect diff/status, run relevant tests/build/lint, check for secrets and unintended files; stage only intended files. Do not claim a test passed or a commit exists unless verified. If validation cannot run, say why and ask before committing unverified code; never fabricate results.
- Use Conventional Commits (`feat: ...`, `fix: ...`, `test: ...`, `docs: ...`, `ci: ...`). Report short hash, summary and validation after each checkpoint. Record progress in `docs/PROGRESS.md` as part of the relevant commits (record commit subject, not its own hash).
- No push, PR, remote creation, force push, history rewrite, destructive Git commands, publishing, or deployment unless separately requested. Never bypass tool approval or sandbox restrictions. If Git write access is unavailable, report the blocker and do not pretend to commit.

## Hard architectural constraints
- One deployable application image, one ASP.NET Core process, in-process scheduled catalog importer, one EF Core `CarTrackDbContext` type and one PostgreSQL database/migration history. A DI scope per job/request; never share a DbContext instance across threads. Logical modules/schemas are not microservices.
- React + TypeScript + Bun (package manager, bundler, dev server) + Tailwind CSS + daisyUI. No Vite/Next.js, Node/npm/pnpm build chain, standalone frontend or worker production container. ASP.NET serves built static SPA plus API. Bun is build/dev only.
- Keycloak OIDC; no own password store. Private records scoped to authenticated user on every operation. No external VIN/plate transmissions. No mandatory Redis, broker, S3 or cloud service.
- Import MeterApp snapshots into our schema; never execute upstream SQL against production. Apply local transactional delta; retain old references and last known good catalog. Do not guess missing vehicle attributes.
- Images optional, non-blocking and licensed/attributed. Main history/search works without external vehicle services. External IdP availability is a separate concern.

## Quality and delivery
- Prefer small vertical slices, explicit domain invariants, simple DI, async I/O and cancellation; no unnecessary framework layers. Use real PostgreSQL integration tests for constraints, locks, migrations and import behavior (not EF InMemory as proof). Add tests for every material rule, especially cross-user authorization.
- Never store credentials, real FINs, license plates, raw user data, tokens or database dumps in Git, fixtures, logs or telemetry. Use fictional test data. Secrets through configuration; redact sensitive data.
- Keep README, decision log, progress and docs aligned with actual code. On each milestone summarize implemented behavior, verification, commits and remaining decisions. Do not mark unfinished acceptance criteria complete. Stop when blocked; never invent provider behavior or dependency capabilities.
