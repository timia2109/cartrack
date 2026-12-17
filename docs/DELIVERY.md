# Build, Deployment und Betrieb

## Ein Image
Ein Multi-Stage-Dockerfile: Bun installiert mit Lockfile und baut die SPA; .NET SDK baut/testet/publisht ASP.NET Core; finales ASP.NET Runtime Image enthält Backend + `wwwroot` und keinen Bun-/SDK-Prozess. Ein HTTP-Port, Non-Root User, statische Assets und SPA-Fallback, API separat geroutet. Ziel linux/amd64 und linux/arm64. Keine Worker-/Frontend-Images. Versionierte kompatible Base Images; genaue Versionen nach Freigabe. Keine Secrets/DB-Dumps im Image.

Compose-Beispiel mit CarTrack + PostgreSQL und benanntem DB-Volume, optional externe PostgreSQL-Instanz über ConnectionString. Keycloak extern, kein Pflicht-Keycloak-Container. Optionaler persistenter DataProtection-Key-Speicher (bei Cookie-Auth) bzw. Bildspeicher nach Entscheidung. Beispiel `.env.example` enthält Platzhalter, keine Credentials. Dokumentiere DB-Backup/Restore, Upgrade, Rollback (Schema-Kompatibilität beachten), externe URL/Reverse Proxy, Keycloak Client-Setup, Rechte für Extensions und Migrationen.

## Konfigurationsvertrag (Namen Vorschläge)
- `ConnectionStrings__CarTrack`
- `Authentication__Authority`, `Authentication__ClientId`, ggf. `Authentication__ClientSecret`, Audience nach gewähltem OIDC-Modell
- `CatalogSync__Enabled`, `CatalogSync__Interval`, `CatalogSync__RunOnStartup`, `CatalogSync__Repository`, Timeouts/Größenlimits und optional GitHub-Token mit minimalen Rechten
- `VehicleImages__Enabled`, Cache-Konfiguration (wenn umgesetzt)
- Logging und optional OTLP-Endpoint (keine Pflicht)

Validiere erforderliche Konfiguration, dokumentiere Defaults und Secret-Handling. Keine realen personenbezogenen Beispieldaten. Production-Frontend nutzt relative API-Routen. Für Dev dokumentierte Origins/Redirect URIs.

## Migrationen und Health
Ein DbContext, Migrationen beim Start vor Bereitschaft/Importer. Bei mehreren Instanzen explizite Serialisierung oder nachgewiesene EF-Migrationssperre mit kompatiblem Provider; Migration und Import nicht konkurrieren lassen. Migrationsfehler => nicht ready, klarer Fehler, keine versteckte Datenreparatur. DB-Liveness getrennt von Prozess-Liveness; Readiness nach Schema/DB verfügbar, erster Import muss nicht erfolgreich sein. Katalogstatus sichtbar als eigener Zustand; GitHub/Wikimedia-Ausfall macht Host nicht unhealthy. Health-Endpunkte ohne vertrauliche Details, strukturierte Logs und optionale OpenTelemetry.

## GitHub Actions (Vorschlag, vor Remote-Aktion bestätigen)
PR/Branch: dotnet restore/build/test, Web `bun install --frozen-lockfile`, Typecheck, Tests, Build; PostgreSQL-Service/Testcontainers für Integration. Container Build prüfen, Smoke-Test, SPA/API/Health prüfen. Auf freigegebenem Main ggf. `edge`-Image; SemVer-Tags `vX.Y.Z` erzeugen Multi-Arch Images über Buildx/GHCR `ghcr.io/<owner>/cartrack:<version>`, ggf. `latest` nach Freigabe. GitHub Actions least privilege, `packages:write` nur Publish-Job, Secrets nicht in Fork-PRs, Actions pinnen. Kein Publish/Push durch Codex ohne Auftrag. OSS-Lizenz, Repository-Owner/Sichtbarkeit, Tags und Release-Policy offen. README Installationsbeispiele mit klarer Versionswahl; nicht behaupten, dass ein Image publiziert wurde, bevor Workflow erfolgreich war.

## Bilder (optional, späterer Slice)
Wikidata-Suche nach öffentlichen Modell-/Generationsdaten, Kandidaten über Commons-Dateimetadaten, Lizenz/Autor/Quell-URL speichern. Keine FIN/Kennzeichen/Userdaten übertragen. Nutzer bestätigt Bild, keine stillen Generationstreffer. Nur erlaubte Bildlizenzen verwenden und Attribution anzeigen, Cache/Upload und Dateigrößen begrenzen, MIME/Dateiinhalte prüfen, SSRF verhindern, keine beliebigen externen URLs proxien. Ausfälle ergeben Platzhalter. Vor Implementierung Bild-Cache vs. Hotlink vs. Upload entscheiden. Kein S3-Zwang.
