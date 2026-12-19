# CarTrack

Stand: 19.12.2026 · Entwicklungsstand 0.1.0 · CarTrack-MVP zur lokalen Abnahme. Fahrzeugkatalog, private Fahrzeughistorie, Garage, Statistik, Papierkorb, Bildergalerie, Administration und Keycloak-Anmeldung sind implementiert. Die Entscheidungsliste zur Abnahme und der detaillierte Prüfnachweis stehen unter [docs/IMPLEMENTATION-DECISIONS.md](docs/IMPLEMENTATION-DECISIONS.md) und [docs/PROGRESS.md](docs/PROGRESS.md).

CarTrack ist eine selbst hostbare Webanwendung für die persönliche Fahrzeughistorie: gefahrene Fahrzeuge, eigene Fahrzeuge mit Besitzzeiträumen und wiederverwendbare Kennzeichen mit zeitlicher Zuordnung. Der Fahrzeugkatalog wird lokal in PostgreSQL gehalten.

## Lokale Compose-Vorschau

Die lokale Vorschau läuft mit dem vorhandenen Keycloak-Client. Die Anmeldedaten werden in `.env.test` benötigt.

Falls `.env.test` noch fehlt, `.env.test.example` nach `.env.test` kopieren. Für die eingeschränkte Anwendungsrolle und den Bootstrap-Benutzer jeweils ein zufälliges Testpasswort setzen (etwa mit `openssl rand -hex 32`). Die Initialisierung erfolgt beim erstmaligen Anlegen des Testvolumes. Zusätzlich `CARTRACK_TEST_KEYCLOAK_AUTHORITY` (HTTPS-Issuer), `CARTRACK_TEST_KEYCLOAK_CLIENT_ID` und `CARTRACK_TEST_KEYCLOAK_CLIENT_SECRET` lokal ergänzen. Im Keycloak-Client die exakten Entwicklungs-Redirect-URIs `http://127.0.0.1:8080/signin-oidc` und `http://127.0.0.1:8080/signout-callback-oidc` registrieren (bei anderem Port bzw. `CARTRACK_TEST_PUBLIC_URL` entsprechend anpassen).

Die [Schritt-für-Schritt-Anleitung für Keycloak](docs/DELIVERY.md#client-für-die-lokale-vorschau-anlegen) beschreibt Client-Typ, Rollen, Audience-Mapper und die Variablen in `.env.test`.

```sh
docker compose -p cartrack-test --env-file .env.test -f compose.test.yaml up --build -d --wait
```

Die Vorschau nutzt eine isolierte PostgreSQL-Datenbank und liefert die SPA aus dem lokal gebauten ASP.NET-Core-Image auf `http://127.0.0.1:8080/` aus. Der HTTP-Port ist über `CARTRACK_TEST_HTTP_PORT` konfigurierbar. Die öffentliche Entwicklungs-Origin folgt diesem Port oder kann über `CARTRACK_TEST_PUBLIC_URL` explizit gesetzt werden. HTTP-Cookies sind ausschließlich bei Loopback-Origin in `Development` zulässig und haben eigene Namen; in Produktion werden weiterhin Secure-Cookies über öffentliches HTTPS verwendet.

```sh
docker compose -p cartrack-test --env-file .env.test -f compose.test.yaml down
```

Das Testvolume bleibt beim Stoppen erhalten.

## Produktions-Compose

Die beiden Produktionsvorlagen `compose.yaml` (bestehende PostgreSQL-Instanz) und `compose.standalone.yaml` (eigene PostgreSQL-Instanz) verwenden genau ein CarTrack-Image und einen externen Keycloak. Die Vorlage `.env.example` beschreibt die benötigte lokale Konfiguration. Die [Betriebsanleitung](docs/DELIVERY.md#produktionskonfiguration) enthält die Startbefehle sowie die Schritte zur Sicherung und Wiederherstellung. Eine Image-Veröffentlichung und der produktive Einsatz bleiben der späteren Freigabe vorbehalten.

## Lokaler Entwicklungsstart

Der Host benötigt das in `global.json` fixierte .NET SDK, Bun 1.4.4 und eine eigene PostgreSQL-16-Datenbank mit den [Berechtigungen aus der Spezifikation](docs/DELIVERY.md#datenbankberechtigungen). `ConnectionStrings__CarTrack` über die lokale, nicht eingecheckte Konfiguration bereitstellen.

Das aktuelle .NET SDK ist 10.0.405 mit Runtime 10.0.16. Bei einer parallelen lokalen Installation in `~/.dotnet/cartrack-10.0.405` dieses Verzeichnis vor dem Build in der Shell an die Spitze von `PATH` setzen: `export PATH="$HOME/.dotnet/cartrack-10.0.405:$PATH"`.

Für die Anmeldung benötigt der Host zusätzlich `Authentication__Authority` (HTTPS-Issuer des Keycloak-Realms), `Authentication__ClientId`, `Authentication__ClientSecret` (lokal als Secret) und `App__PublicUrl` (öffentliche Browser-Origin). Keycloak muss den Authorization-Code-Flow mit PKCE, die passenden Client-Rollen und die Client-ID als Access-Token-Audience bereitstellen. Exakt `<App__PublicUrl>/signin-oidc` und `<App__PublicUrl>/signout-callback-oidc` als Anmelde- bzw. Abmelde-Rücksprung-URI registrieren. Produktion verwendet HTTP intern hinter einem Reverse Proxy mit TLS-Terminierung; IP-Adressen bzw. CIDR-Netze dieses Reverse Proxys explizit in `App__TrustedProxies` bzw. `App__TrustedNetworks` konfigurieren. Die öffentliche Browser-Origin muss HTTPS verwenden. Eine HTTP-Loopback-Origin ist in `Development` zulässig.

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
ASPNETCORE_ENVIRONMENT=Development App__PublicUrl=http://127.0.0.1:8080 dotnet run --project src/CarTrack.Api --no-build -- --urls http://127.0.0.1:8080
```

Der HTTP-Listener ist lokal unter `http://127.0.0.1:8080/` erreichbar. `http://127.0.0.1:8080/health/live` prüft die Reaktionsfähigkeit des Prozesses. `http://127.0.0.1:8080/health/ready` prüft die Datenbank und den Migrationsstand. Die Migrationen erfolgen automatisch beim Start. Für die Anmeldung wird die zum Browser und Keycloak-Client passende konfigurierte Origin benötigt.

Für die getrennte Frontend-Entwicklung den Host wie oben mit `App__PublicUrl=http://127.0.0.1:3000` starten und in einem zweiten Terminal `cd src/CarTrack.Web` und `bun run dev` ausführen. Die SPA ist unter `http://127.0.0.1:3000/` erreichbar; die beiden Keycloak-Rücksprung-URIs müssen ebenfalls diesen Port verwenden. Der lokale Dev-Proxy leitet API-, Auth- und Health-Routen an den Backend-Origin `http://127.0.0.1:8080` weiter. Bei Bedarf konfiguriert `CARTRACK_API_ORIGIN` einen anderen lokalen HTTP(S)-Origin.

Die Integrationstests benötigen Docker und verwenden eigene kurzlebige PostgreSQL-16-Container. Die OIDC- und Chromium-Tests starten zusätzlich einen isolierten Keycloak 26.8.3 mit einem fiktiven Realm, zufällig erzeugten Zugangsdaten und eigenem TLS-Zertifikat. Für die Browserabnahme einmalig den zum gepinnten Playwright-.NET-Paket passenden Chromium installieren und zuvor die SPA bauen.

```sh
(cd src/CarTrack.Web && bun install --frozen-lockfile && bun run build)
dotnet build CarTrack.slnx -c Release
pwsh tests/CarTrack.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium --only-shell
dotnet test --solution CarTrack.slnx -c Release
```

Auf einem frischen Linux-System bei der Browserinstallation zusätzlich `--with-deps` verwenden. Die Browserabnahme kann isoliert mit `dotnet test --project tests/CarTrack.E2E.Tests -c Release` laufen. `CARTRACK_E2E_SCREENSHOTS` kann auf ein temporäres Verzeichnis für Screenshots mit fiktiven Testdaten zeigen.

Zwei zusätzliche API-Containertests prüfen ein über echten Keycloak ausgestelltes Sitzungscookie bei einem Containerwechsel sowie die native Verarbeitung privater JPEG-, PNG-, WebP- und HEIC-Dateien mit Eigentümerprüfung, Hauptbildwechsel und Versionskonflikten. Sie verwenden ein zuvor lokal gebautes Image. Ohne `CARTRACK_TEST_APP_IMAGE` werden diese beiden Tests übersprungen.

```sh
docker build -t cartrack-validation:container-test .
CARTRACK_TEST_APP_IMAGE=cartrack-validation:container-test dotnet test --solution CarTrack.slnx -c Release
```

Für einen Build mit expliziter Version und Git-Commit aus einem sauberen Arbeitsstand können dem Docker-Build `--build-arg CARTRACK_BUILD_VERSION=0.1.0` und `--build-arg CARTRACK_BUILD_COMMIT="$(git rev-parse HEAD)"` übergeben werden. Der Containerwechsel-Test prüft zusätzlich die Admin-Statusanzeige gegen `CARTRACK_TEST_APP_VERSION` und `CARTRACK_TEST_APP_COMMIT`, sofern diese Variablen gesetzt sind. Ohne explizite Angaben verwendet das Image die Entwicklungsversion aus `Directory.Build.props` und zeigt keinen Commit an; `CARTRACK_TEST_APP_COMMIT=''` prüft diesen Fall ausdrücklich.

Optional prüft `CARTRACK_TEST_METERAPP_SNAPSHOT` beim .NET-Testlauf ein lokal bereitgestelltes, verifiziertes MeterApp-Release (`datapackage.json` und `vehicle-db.csv.tar.gz` im angegebenen Verzeichnis). Der Test lädt alle geprüften Katalogressourcen in temporäre Tabellen einer separaten PostgreSQL-Testdatenbank, übernimmt sie in den dauerhaften Katalog und vergleicht Zeilenzahlen und Importstatistiken mit dem Manifest. Setzt man zusätzlich `CARTRACK_TEST_METERAPP_PREVIOUS_SNAPSHOT`, prüft ein weiterer Test zwei aufeinanderfolgende Releases mit anschließender Wiederholung und stabilem Modell-ID-Bestand. Die Referenzarchive gehören außerhalb von Git.

Die Entwicklung erfolgt mit kleinen lokalen Commits auf `main`. Backend-Tests sind in `CarTrack.UnitTests`, `CarTrack.IntegrationTests` und `CarTrack.Api.Tests` organisiert. Die Browserabnahme verwendet `CarTrack.E2E.Tests`. Die Arbeitsregeln stehen in `AGENTS.md`.

## Fahrzeugdaten und Attribution

CarTrack verwendet den Fahrzeugkatalog von [MeterApp und dessen Mitwirkenden](https://github.com/MeterApp/vehicle-db). Die von MeterApp erstellte Datenkompilation steht unter [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Die enthaltenen Originaldaten unterliegen den in [DATA-LICENSE.md](https://github.com/MeterApp/vehicle-db/blob/v2.155.0/DATA-LICENSE.md) aufgeführten jeweiligen Quellenbedingungen und Attributionen. CarTrack prüft, importiert und normalisiert die Daten lokal und verwaltet deren Historie über einen eigenen Delta-Abgleich. Hersteller- und Modellnamen bezeichnen die jeweiligen Fahrzeuge; ihre Verwendung bedeutet keine Billigung durch die Markeninhaber. Der verifizierte Referenzstand ist in [CATALOG-SYNC.md](docs/CATALOG-SYNC.md#verifizierter-referenzstand-17122026) dokumentiert. Im angemeldeten Bereich verlinkt die Kataloganzeige zusätzlich die Quellenbedingungen des aktuell angewandten Releases.

## Lizenz und optionale Integration

Der CarTrack-Quellcode steht unter der [MIT-Lizenz](LICENSE). Die [Drittanbieterhinweise](THIRD-PARTY-NOTICES.md) beschreiben die mitgelieferten Bibliotheks- und Ressourcenlizenzen. Die optionalen Wikimedia-Modellbildvorschläge benötigen den öffentlichen Betreiberkontakt `VehicleImages__WikimediaContact` (E-Mail-Adresse oder Website) in der lokalen Konfiguration. Eigene Foto-Uploads bleiben unabhängig davon verfügbar. Optional lassen sich Metriken über `Telemetry__OtlpMetricsEndpoint` exportieren.

## Dokumente
- `AGENTS.md`: verbindliche Arbeitsregeln (Rückfragen, Git, Qualität).
- `docs/PRODUCT.md`: fachliche Anforderungen und MVP-Abgrenzung.
- `docs/IMPLEMENTATION-DECISIONS.md`: delegierte Umsetzungsentscheidungen zur späteren Abnahme.
- `docs/ARCHITECTURE.md`: Softwarearchitektur, Projektgrenzen, API und Authentifizierung.
- `docs/DATA-MODEL.md`: Entitäten, Beziehungen, Zeitintervalle und Regeln.
- `docs/CATALOG-SYNC.md`: Quelle, Staging, Delta-Abgleich, Fehlerverhalten und Tests.
- `docs/DELIVERY.md`: Single-Image-Deployment, Konfiguration, CI/CD und Betrieb.
- `docs/PLAN.md`: inkrementelle Umsetzung und Abnahmekriterien.
- `docs/DECISIONS.md`: vereinbarte Anforderungen, Vorschläge und offene Entscheidungen.
- [Empfehlungen zum Spec-Review](docs/REVIEW.md) mit Vorschlägen, Freigaben und Prüffällen.
- `docs/PROGRESS.md`: fortlaufender Projektstand für neue Codex-Sitzungen.
- `docs/SOURCES.md`: technische Quellen.

Verbindliche Nutzerentscheidungen und delegierte Umsetzungsentscheidungen sind dokumentiert. Die delegierten Entscheidungen stehen zur Abnahme durch den Betreiber. Der Entwicklungsstand und die ausgeführten Prüfungen stehen in `docs/PROGRESS.md`.
