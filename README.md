# CarTrack

Stand: 17.12.2026 · Entwicklungsstand 0.1.0 · Etappe 2 (Anwendungsbasis, Benutzerkern und OIDC-Sitzungen implementiert; lokale Keycloak-Anbindung offen).

CarTrack ist eine selbst hostbare Webanwendung für die persönliche Fahrzeughistorie: gefahrene Fahrzeuge, eigene Fahrzeuge mit Besitzzeiträumen und wiederverwendbare Kennzeichen mit zeitlicher Zuordnung. Der Fahrzeugkatalog wird lokal in PostgreSQL gehalten.

## Lokale Compose-Vorschau

Die lokale Vorschau wurde zuletzt mit dem Benutzermodell aus Etappe 2 gebaut. Für einen Neubau mit der aktuellen Authentifizierung muss zuerst die externe Keycloak-Konfiguration der Test-Compose-Datei ergänzt werden.

Falls `.env.test` noch fehlt, `.env.test.example` nach `.env.test` kopieren. Für die eingeschränkte Anwendungsrolle und den Bootstrap-Benutzer jeweils ein zufälliges Testpasswort setzen (etwa mit `openssl rand -hex 32`). Die Initialisierung erfolgt beim erstmaligen Anlegen des Testvolumes.

```sh
docker compose -p cartrack-test --env-file .env.test -f compose.test.yaml up --build -d --wait
```

Die Vorschau nutzt eine isolierte PostgreSQL-Datenbank und liefert die SPA aus dem lokal gebauten ASP.NET-Core-Image auf `http://127.0.0.1:8080/` aus. Der HTTP-Port ist über `CARTRACK_TEST_HTTP_PORT` konfigurierbar.

```sh
docker compose -p cartrack-test --env-file .env.test -f compose.test.yaml down
```

Das Testvolume bleibt beim Stoppen erhalten. Das produktive Deployment folgt in Etappe 7.

## Lokaler Entwicklungsstart

Der Host benötigt das in `global.json` fixierte .NET SDK, Bun 1.4.4 und eine eigene PostgreSQL-16-Datenbank mit den [Berechtigungen aus der Spezifikation](docs/DELIVERY.md#datenbankberechtigungen). `ConnectionStrings__CarTrack` über die lokale, nicht eingecheckte Konfiguration bereitstellen.

Das aktuelle .NET SDK ist 10.0.405 mit Runtime 10.0.16. Bei einer parallelen lokalen Installation in `~/.dotnet/cartrack-10.0.405` dieses Verzeichnis vor dem Build in der Shell an die Spitze von `PATH` setzen: `export PATH="$HOME/.dotnet/cartrack-10.0.405:$PATH"`.

Für die Anmeldung benötigt der Host zusätzlich `Authentication__Authority` (HTTPS-Issuer des Keycloak-Realms), `Authentication__ClientId`, `Authentication__ClientSecret` (lokal als Secret) und `App__PublicUrl` (öffentliche HTTPS-Origin). Keycloak muss den Authorization-Code-Flow mit PKCE, die passenden Client-Rollen und die Client-ID als Access-Token-Audience bereitstellen. Exakt `<App__PublicUrl>/signin-oidc` und `<App__PublicUrl>/signout-callback-oidc` als Anmelde- bzw. Abmelde-Rücksprung-URI registrieren. Bei TLS-Terminierung müssen die IP-Adressen bzw. CIDR-Netze des Reverse Proxys explizit in `App__TrustedProxies` bzw. `App__TrustedNetworks` konfiguriert werden. Die öffentliche Browser-Origin muss den konfigurierten Rücksprung-URIs entsprechen.

Frontend vorbereiten und in das generierte `wwwroot` des Hosts bauen.

```sh
cd src/CarTrack.Web
bun install --frozen-lockfile
bun run typecheck
bun test
bun run build
cd ../..
```

```sh
dotnet restore CarTrack.slnx --locked-mode
dotnet build CarTrack.slnx --no-restore
dotnet run --project src/CarTrack.Api --no-build -- --urls http://127.0.0.1:8080
```

Der HTTP-Listener ist lokal unter `http://127.0.0.1:8080/` erreichbar. `http://127.0.0.1:8080/health/live` prüft die Reaktionsfähigkeit des Prozesses. `http://127.0.0.1:8080/health/ready` prüft die Datenbank und den Migrationsstand. Die Migrationen erfolgen automatisch beim Start. Für die Anmeldung wird die konfigurierte HTTPS-Origin benötigt.

Für die getrennte Frontend-Entwicklung den Host wie oben starten und in einem zweiten Terminal `cd src/CarTrack.Web` und `bun run dev` ausführen. Die SPA ist unter `http://127.0.0.1:3000/` erreichbar. Der lokale Dev-Proxy leitet API-, Auth- und Health-Routen an den Backend-Origin `http://127.0.0.1:8080` weiter. Bei Bedarf konfiguriert `CARTRACK_API_ORIGIN` einen anderen lokalen HTTP(S)-Origin.

Die Integrationstests benötigen Docker und verwenden eigene kurzlebige PostgreSQL-16-Container. Die OIDC-Tests starten zusätzlich einen isolierten Keycloak 26.8.3 mit einem fiktiven Realm, zufällig erzeugten Zugangsdaten und eigenem TLS-Zertifikat.

```sh
dotnet test --solution CarTrack.slnx -c Release
```

Die Entwicklung erfolgt mit kleinen lokalen Commits auf `main`. Die Arbeitsregeln stehen in `AGENTS.md`; einen Push oder die Veröffentlichung von Images separat freigeben.

## Dokumente
- `AGENTS.md`: verbindliche Arbeitsregeln (Rückfragen, Git, Qualität).
- `docs/PRODUCT.md`: fachliche Anforderungen und MVP-Abgrenzung.
- `docs/ARCHITECTURE.md`: Softwarearchitektur, Projektgrenzen, API und Authentifizierung.
- `docs/DATA-MODEL.md`: Entitäten, Beziehungen, Zeitintervalle und Regeln.
- `docs/CATALOG-SYNC.md`: Quelle, Staging, Delta-Abgleich, Fehlerverhalten und Tests.
- `docs/DELIVERY.md`: Single-Image-Deployment, Konfiguration, CI/CD und Betrieb.
- `docs/PLAN.md`: inkrementelle Umsetzung und Abnahmekriterien.
- `docs/DECISIONS.md`: vereinbarte Anforderungen, Vorschläge und offene Entscheidungen.
- [Empfehlungen zum Spec-Review](docs/REVIEW.md) mit Vorschlägen, Freigaben und Prüffällen.
- `docs/PROGRESS.md`: fortlaufender Projektstand für neue Codex-Sitzungen.
- `docs/SOURCES.md`: technische Quellen.

Verbindliche Nutzerentscheidungen sind von Vorschlägen getrennt. Bei Widersprüchen oder offenen fachlichen Entscheidungen fragt Codex nach. Den tatsächlichen Entwicklungsstand und die ausgeführten Prüfungen dokumentiert `docs/PROGRESS.md`.
