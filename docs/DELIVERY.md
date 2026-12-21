# Build, Deployment und Betrieb

## Umfang im MVP
CarTrack wird als Multi-Arch-Image für Docker mit drei Compose-Varianten ausgeliefert. Das Image soll auch in anderen Containerumgebungen einsetzbar bleiben. Kubernetes-Manifeste, Helm-Charts und .NET Aspire gehören nicht zum MVP. Die Betriebsanleitung dokumentiert Umgebungsvariablen, Installation, Updates, Sicherung und Wiederherstellung.

## Ein Image
Ein Multi-Stage-Dockerfile: Bun installiert mit Lockfile, testet und baut die SPA; .NET SDK stellt die Pakete im Locked Mode wieder her und publisht ASP.NET Core. Die Backend-Integrationstests laufen separat gegen Testcontainers. Das finale ASP.NET Runtime Image enthält Backend + `wwwroot` und keinen Bun-/SDK-Prozess. Ein HTTP-Port (intern 8080), Non-Root User, statische Assets und SPA-Fallback, API separat geroutet. Ziel linux/amd64 und linux/arm64. Keine Worker-/Frontend-Images. Bestätigte genaue Base-Image-Tags: `oven/bun:1.4.4`, `mcr.microsoft.com/dotnet/sdk:10.0.405-noble`, `mcr.microsoft.com/dotnet/aspnet:10.0.16-noble`. PostgreSQL für Compose und Integrationstests verwendet `postgres:16.16-trixie`. Keine Secrets/DB-Dumps im Image.

## Docker Compose
Die drei eigenständig nutzbaren Compose-Dateien liegen im Repository-Stamm. Alle nutzen einen externen Keycloak und führen die Migrationen im CarTrack-Host aus.

| Datei | CarTrack | PostgreSQL 16 | Konfigurationsvorlage |
|---|---|---|---|
| `compose.yaml` | GHCR-Image als einziger Dienst | Vorhandene Instanz über Connection String | `.env.example` |
| `compose.standalone.yaml` | GHCR-Image | Eigener Dienst mit persistentem Datenvolume | `.env.example` |
| `compose.test.yaml` | Build aus dem lokalen Arbeitsverzeichnis | Isolierter Testdienst mit eigenem Volume | `.env.test.example` |

Beide Produktionsvarianten bieten einen konfigurierbaren HTTP-Port und einen Health-Check. Die vorhandene Infrastruktur übernimmt Reverse Proxy und HTTPS. Der Anwendungscontainer benötigt kein persistentes Volume. Beide Konfigurationsvorlagen dokumentieren die Einstellungen mit Platzhaltern ohne Zugangsdaten. Test- und Produktionsumgebung verwenden getrennte Compose-Projekte, damit ein Zurücksetzen der Vorschau keine Produktionsdaten berührt.

### Produktionskonfiguration

`.env.example` nach `.env` kopieren und `CARTRACK_IMAGE` auf den gewünschten freigegebenen Image-Tag setzen. Die verpflichtenden Keycloak-Angaben und die öffentliche `App__PublicUrl` mit HTTPS hinterlegen. Der interne HTTP-Port wird standardmäßig an `127.0.0.1:8080` gebunden; `CARTRACK_HTTP_BIND_ADDRESS` und `CARTRACK_HTTP_PORT` ermöglichen die vom tatsächlich eingesetzten Reverse Proxy benötigte Anbindung. `App__TrustedProxies__0` bzw. `App__TrustedNetworks__0` in `.env` ausdrücklich setzen, wenn der Proxy die öffentliche TLS-Verbindung terminiert. Für weitere vertrauenswürdige Proxys oder Netze fortlaufende Environment-Indizes über eine lokale Compose-Override-Datei ergänzen.

Mit einer bestehenden PostgreSQL-Instanz `ConnectionStrings__CarTrack` für die vorbereitete Datenbank und eingeschränkte Anwendungsrolle setzen. Die Verbindung verwenden, die vom CarTrack-Container aus erreichbar ist; optional das Passwort separat über `PGPASSWORD` bereitstellen.

```sh
docker compose -p cartrack --env-file .env -f compose.yaml up -d --wait
```

Für die Standalone-Variante eigene zufällige Werte für `CARTRACK_BOOTSTRAP_PASSWORD` und `CARTRACK_DB_PASSWORD` setzen. Der Bootstrap-Benutzer erhält nur im Datenbankdienst sein Passwort. Die eingeschränkte Anwendungsrolle wird beim ersten Start eines leeren PostgreSQL-Volumes durch `deploy/postgres/init-cartrack.sh` angelegt. Der Datenbankdienst stellt keinen Host-Port bereit. Bei bestehendem Volume bleiben Anwendungsrolle und Passwort in PostgreSQL erhalten.

```sh
docker compose -p cartrack --env-file .env -f compose.standalone.yaml up -d --wait
```

Je Installation eine Produktionsvariante auswählen. Beide verwenden das Produktionsprojekt `cartrack`, der lokale Test verwendet `cartrack-test`. Vor einem Versionswechsel die Sicherungs- und Upgrade-Regeln beachten. Ein gewöhnliches `down` erhält das Standalone-Datenvolume. Die Veröffentlichung eines GHCR-Images erfolgt erst nach gesonderter Freigabe.

## Datensicherung und Betrieb
Der Data-Protection-Schlüsselring liegt in PostgreSQL und ist Teil der Datenbanksicherung. Für den Schlüsselring ist kein eigenes App-Volume erforderlich. CarTrack verschlüsselt den Schlüsselring vor dem Speichern nicht. Wer die Tabelle `DataProtectionKeys` oder eine vollständige Sicherung lesen kann, erhält Zugriff auf das Schlüsselmaterial. Eine vollständige Sicherung enthält auch die verschlüsselten Refresh-Tokens aus `UserSessions`. Mit dem enthaltenen Schlüsselring lassen sich diese Tokens entschlüsseln. Lese- und Schreibrechte für Datenbank und Sicherungen entsprechend beschränken. Eine vollständige PostgreSQL-Sicherung enthält auch die gespeicherten Fahrzeugbilder. Deren Umfang bei der Speicher- und Backupplanung berücksichtigen. Ein separates Bildervolume ist nicht erforderlich. Dokumentiere DB-Backup/Restore, Upgrade, Rollback (Schema-Kompatibilität beachten), externe URL/Reverse Proxy, Keycloak Client-Setup, Rechte für Migrationen. CarTrack installiert und verwendet keine PostgreSQL-Extensions.

Vor jedem Upgrade ist ein wiederherstellbares Backup erforderlich. Bei einem inkompatiblen Schema verweigert eine ältere CarTrack-Version den Start. Für einen Rollback die passende Anwendung und den gesicherten Datenstand gemeinsam wiederherstellen. Nach einer Rücksicherung alte Sitzungen vor Freigabe der Anwendung invalidieren. Lokale Secrets bleiben außerhalb von Git und Docker-Buildkontext.

### Sicherung und Wiederherstellung mit PostgreSQL 16

Vor einem Upgrade die laufende Anwendungsversion und den Image-Tag festhalten und alle CarTrack-Instanzen stoppen, damit nach dem Sicherungszeitpunkt keine Fahrzeugdaten mehr geändert werden. Die Datenbank und ihre eingeschränkte Anwendungsrolle bleiben für die Sicherung erreichbar. Die PostgreSQL-Verbindungsparameter lokal über `PGHOST`, `PGPORT`, `PGUSER` und eine geschützte Passwortdatei (`PGPASSFILE`) bereitstellen. `SOURCE_DB` bezeichnet die zu sichernde CarTrack-Datenbank. `BACKUP_FILE` bezeichnet eine geschützte, neu anzulegende Archivdatei außerhalb des Git-Repositories.

```sh
umask 077
pg_dump --format=custom --no-acl --dbname "$SOURCE_DB" --file "$BACKUP_FILE"
pg_restore --list "$BACKUP_FILE"
```

Die Sicherung enthält die Tabellen, Indizes, Migrationshistorie, Fahrzeugdaten, Sitzungen und den Schlüsselring. Aufbewahrung und Zugriff entsprechend schützen. Vor dem Upgrade eine Wiederherstellung in einer separaten, leeren Datenbank prüfen. Diese lässt der PostgreSQL-Administrator mit einer eingeschränkten CarTrack-Anwendungsrolle und den beschriebenen Rechten auf `public` anlegen. `RESTORE_DB` bezeichnet ausschließlich diese neue Datenbank. Die Wiederherstellung wird unter der vorgesehenen Anwendungsrolle ausgeführt.

```sh
pg_restore --no-owner --no-acl --single-transaction --exit-on-error \
  --dbname "$RESTORE_DB" "$BACKUP_FILE"
psql --set ON_ERROR_STOP=1 --dbname "$RESTORE_DB" \
  --command 'DELETE FROM public."UserSessions";'
```

Persönliche API-Schlüssel werden als Prüfwerte mit Gültigkeitsmetadaten gesichert. Nach einer Wiederherstellung aus einer älteren Sicherung können zwischenzeitlich widerrufene Schlüssel wieder vorhanden sein. Auf der isolierten wiederhergestellten Datenbank alle wiederhergestellten API-Schlüssel vor der Freigabe widerrufen, wenn die Tabelle in der wiederhergestellten Schemaversion existiert:

```sh
psql -d "$RESTORE_DB" --command 'UPDATE public."PersonalApiKeys" SET "RevokedAt" = now() WHERE "RevokedAt" IS NULL;'
```

Benutzer erzeugen nach der Wiederherstellung neue Schlüssel in den Einstellungen. Diese Wiederherstellungsregel gilt unabhängig von der normalen Gültigkeit der Schlüssel bei Keycloak-Abmeldung oder Kontoentzug.

Vor Freigabe den richtigen Zielnamen und die erfolgreich abgeschlossene Wiederherstellung prüfen. Die Sitzungsinvalidierung muss vor dem ersten Start der wiederhergestellten Instanz erfolgen. CarTrack mit der zur Sicherung passenden Anwendungsversion und dem Connection String der wiederhergestellten Datenbank starten, Readiness und erhaltene Daten prüfen und eine erneute Anmeldung verlangen. Auch bei einem Rollback auf diese Weise in eine neue Datenbank wiederherstellen und die passende Anwendungsversion verwenden. Die gesicherte Ausgangsdatenbank bleibt bis zur erfolgreichen Prüfung verfügbar.

## Lokale Vorschau vor dem Commit (ab Etappe 1 verfügbar)
Die separate Datei `compose.test.yaml` im Repository-Stamm startet CarTrack und PostgreSQL 16 mit eigenem Testvolume. Der Build verwendet das lokale Arbeitsverzeichnis einschließlich uncommitteter Änderungen an SPA und Backend. Ein Commit, ein Push oder ein veröffentlichtes CarTrack-Image ist dafür nicht erforderlich.

1. Lokale Einstellungen gemäß `.env.test.example` setzen. Das lokale Testpasswort der Anwendungsrolle wird bei dieser Compose-Variante als `PGPASSWORD` an Npgsql übergeben, der Bootstrap-Benutzer erhält ein separates Passwort. Die Initialisierung läuft beim Anlegen eines leeren Datenbankvolumes. Ab Etappe 2 den vorhandenen Keycloak mit passenden lokalen Redirect-URIs für Anmeldung und Abmeldung konfigurieren. Ein eigener Client für die lokale Vorschau wird empfohlen. Die Anleitung nennt Browser-URL und erforderliche Client-Einstellungen. Kein lokaler Keycloak-Container und keine Umgehung der Anmeldung.
2. Mit `docker compose -p cartrack-test --env-file .env.test -f compose.test.yaml up --build -d --wait` die Vorschau starten. CarTrack wartet auf die Testdatenbank, migriert sie selbst und liefert die SPA unter `http://127.0.0.1:8080/` aus (`CARTRACK_TEST_HTTP_PORT`). Änderungen nach erneutem Build im Browser prüfen.
3. Mit `docker compose -p cartrack-test --env-file .env.test -f compose.test.yaml down` stoppen. Testdaten bleiben für den nächsten Start erhalten. Nur für einen bewussten Neustart mit leerer Testdatenbank den gleichen Befehl mit `down -v` verwenden.

## Keycloak-Konfiguration
CarTrack nutzt einen vorhandenen Realm. Die Anwendung legt weder Realms noch Clients an und verändert sie nicht. Die Installationsanleitung beschreibt Schritt für Schritt die Einrichtung des vertraulichen Clients, Redirect-URIs für An- und Abmeldung, Client-Rollen, deren Zuweisung und die Übermittlung der Rollen an CarTrack auch bei Token-Erneuerung. Sie erläutert die Keycloak-Sitzungslaufzeiten und die Unterstützung der Refresh-Token-Rotation.

### Client für die lokale Vorschau anlegen

1. Im vorhandenen Realm unter **Clients → Create client** einen OpenID-Connect-Client anlegen, beispielsweise mit Client-ID `cartrack-dev`.
2. **Client authentication** und **Standard flow** aktivieren. Implicit flow, Direct access grants und Service accounts deaktivieren. Unter Advanced die PKCE-Methode `S256` setzen.
3. Unter Settings als **Valid redirect URIs** `http://127.0.0.1:8080/signin-oidc` und als **Valid post logout redirect URIs** `http://127.0.0.1:8080/signout-callback-oidc` hinterlegen. Bei abweichender Vorschau-Origin beide URIs entsprechend anpassen. Web origins können leer bleiben, da der Browser die CarTrack-API über dieselbe Origin aufruft.
4. Unter Roles die Client-Rollen `user` und `admin` anlegen. Unter Users → Role mapping dem Konto die Client-Rolle `user` zuweisen; für Administratoren zusätzlich `admin`. Der Standard-Client-Scope `roles` muss aktiv sein, damit die Client-Rollen in `resource_access.cartrack-dev.roles` des Access-Tokens ankommen.
5. Unter Client scopes den dedizierten Scope dieses Clients öffnen und unter Mappers → Add mapper → By configuration den Mapper-Typ **Audience** auswählen. Included Client Audience auf die eigene Client-ID setzen, Add to access token aktivieren und Add to ID token deaktivieren. Falls die Rollen im Access-Token fehlen, die Scope-Mappings und die Client-Rollen-Zuweisungen prüfen.
6. Unter Credentials das Client Secret kopieren. In der bereits vorhandenen lokalen `.env.test` die folgenden Variablen ergänzen. Das Client Secret ausschließlich in lokaler Konfiguration halten.

```dotenv
CARTRACK_TEST_KEYCLOAK_AUTHORITY=https://keycloak.example.invalid/realms/example
CARTRACK_TEST_KEYCLOAK_CLIENT_ID=cartrack-dev
CARTRACK_TEST_KEYCLOAK_CLIENT_SECRET=
CARTRACK_TEST_PUBLIC_URL=http://127.0.0.1:8080
```

Der Issuer ist die HTTPS-URL des Realms, ohne `.well-known/openid-configuration`. Der Name der Client-ID ist frei wählbar; Mapper, Rollenzuweisungen und Konfiguration müssen dazu passen. Mit dem eingerichteten Client die lokale Vorschau wie in der README beschrieben neu bauen. Für Produktion wird ein eigener vertraulicher Client mit der öffentlichen HTTPS-Origin empfohlen; dort gelten die unten aufgeführten Variablen in `.env`. Keycloak kann beim Logout eine Abmeldebestätigung anzeigen.

CarTrack fordert bei fälliger Berechtigungsprüfung über den serverseitig gespeicherten Refresh-Token neue Tokens an. Keycloak-Sitzungslaufzeiten können den Zugang früher beenden als die CarTrack-Grenzen von 7 Tagen Inaktivität und 30 Tagen absoluter Laufzeit. Refresh-Token-Rotation wird unterstützt. Weitere Details zu den Client-Einstellungen stehen im [Keycloak Server Administration Guide](https://www.keycloak.org/docs/latest/server_admin/index.html).

Bei HTTP 403 mit `access_denied` nach der OIDC-Rückkehr im Client unter Client scopes → Evaluate einen Access-Token für das betreffende Konto auswerten. `aud` muss die eigene Client-ID enthalten, `azp` muss ihr entsprechen und `resource_access.<client-id>.roles` muss `user` enthalten. Fehlt ausschließlich die Zielgruppe, den expliziten Audience-Mapper aus Schritt 5 im dedizierten Scope des Clients prüfen. CarTrack protokolliert ausschließlich bereinigte Fehlerkategorien (beispielsweise `SecurityTokenInvalidAudienceException` oder fehlende Client-Rolle). Token, Claims mit Identitätsdaten und Geheimnisse gehören weder in Logs noch in Support-Nachrichten.

| Umgebungsvariable | Bedeutung | Vorgabe |
|---|---|---|
| `Authentication__Authority` | Issuer-URL des Realms | Pflicht |
| `Authentication__ClientId` | ID des CarTrack-Clients | Pflicht |
| `Authentication__ClientSecret` | Serverseitiges Client-Geheimnis aus der Secret-Konfiguration | Pflicht |
| `Authentication__UserRole` | Rolle für den Zugang | Standard `user` |
| `Authentication__AdminRole` | Zusätzliche Rolle für die Administration | Standard `admin` |
| `App__PublicUrl` | Vom Browser verwendete Origin (HTTPS, HTTP-Loopback nur in Development) | Pflicht |
| `App__TrustedProxies__0`, `App__TrustedNetworks__0` | Vertrauenswürdige Proxy-IP bzw. CIDR-Netz für X-Forwarded-Proto; weitere Werte mit fortlaufenden Indizes | Bei TLS-Terminierung konfigurieren |

Fehlt eine Pflichtangabe, bricht der Host den Start mit einer verständlichen Meldung ab. Die Meldung nennt die fehlende Variable und gibt keine Geheimnisse aus.

## Weitere Konfiguration
- `ConnectionStrings__CarTrack`
- `RecycleBin__RetentionDays` (Standard 30 Tage, automatische Bereinigung im bestehenden ASP.NET-Core-Prozess)
- `App__TimeZone` (fachliche Zeitzone für die private Historie, standardmäßig `Europe/Berlin`; in der lokalen Testvorlage `CARTRACK_TEST_TIME_ZONE`)
- `Database__MigrationLockTimeout` (Wartezeit auf die Sperre, standardmäßig 60 Sekunden)
- `Authentication__IdleTimeout` (7 Tage), `Authentication__AbsoluteTimeout` (30 Tage), `Authentication__RevalidationInterval` (15 Minuten)
- `CatalogSync__LockRetryDelay` (60 Sekunden bis zur erneuten Prüfung bei belegter Sperre, ohne Erhöhung der Fehlerfolge)
- `CatalogSync__Enabled` (Standard `true`), `CatalogSync__Interval` (24 Stunden)
- `CatalogSync__RetryDelays__0` (15 Minuten), `CatalogSync__RetryDelays__1` (1 Stunde), `CatalogSync__RetryDelays__2` (6 Stunden)
- `CatalogSync__MaxRetirementPercent` (Standard 10, Prozentwert je Gruppe)
- `CatalogSync__Repository` und optional GitHub-Token mit minimalen Rechten

| Umgebungsvariable | Geltungsbereich | Standard |
|---|---|---|
| `CatalogSync__ConnectTimeout` | HTTP-Verbindungsaufbau | 15 Sekunden |
| `CatalogSync__MetadataTimeout` | Abruf der Release-Metadaten | 30 Sekunden |
| `CatalogSync__DownloadTimeout` | Download des Katalogarchivs | 10 Minuten |
| `CatalogSync__ImportTimeout` | Gesamter Importversuch | 30 Minuten |
| `CatalogSync__MaxArchiveBytes` | Komprimiertes Archiv | 500 MB (500 000 000 Bytes) |
| `CatalogSync__MaxExtractedBytes` | Alle entpackten Dateien zusammen | 2 GB (2 000 000 000 Bytes) |

- `VehicleImages__Enabled` (Standard `true`, deaktiviert neue Uploads und Modellbildsuche; gespeicherte Bilder bleiben abrufbar)
- `VehicleImages__MaxUploadBytes` (20 MB pro Datei, 20 000 000 Bytes)
- `VehicleImages__MaxImagesPerVehicle` (20 Bilder)
- `VehicleImages__MaxEdgePixels` (2 560 Pixel), `VehicleImages__ThumbnailMaxEdgePixels` (400 Pixel)
- `VehicleImages__MaxInputPixels` (64 000 000 Pixel), `VehicleImages__MaxConcurrentProcessing` (2)
- `VehicleImages__ProcessingTimeout` (15 Sekunden), `VehicleImages__UploadTimeout` (2 Minuten)
- `VehicleImages__WikimediaContact` (öffentliche Betreiber-Kontaktadresse oder Website für den [Wikimedia-User-Agent](https://foundation.wikimedia.org/wiki/Policy:User-Agent_policy), erforderlich für die optionale Modellbildsuche; lokale Uploads funktionieren auch ohne diese Einstellung).
- `Logging__LogLevel__Default` (Standard `Information`)
- `Telemetry__OtlpMetricsEndpoint` (optional, vollständiger HTTP(S)-OTLP/Protobuf-Endpunkt, z. B. `http://collector:4318/v1/metrics`)

Validiere erforderliche Konfiguration, dokumentiere Defaults und Secret-Handling. Keine realen personenbezogenen Beispieldaten. Production-Frontend nutzt relative API-Routen. Für Dev dokumentierte Origins/Redirect URIs.

## Datenbankberechtigungen
Für CarTrack werden auf der vorhandenen PostgreSQL-16-Instanz eine eigene Datenbank `cartrack` und eine dedizierte Login-Rolle `cartrack` bereitgestellt. Der Host verwendet pro Umgebung einen einzigen Connection String für Startmigrationen, API und Hintergrunddienste.

Die Rolle benötigt `CONNECT` und `TEMPORARY` auf der CarTrack-Datenbank sowie `USAGE` und `CREATE` auf dem vorhandenen Schema `public` und darf ihre eigenen Tabellen und Indizes ändern. Die temporären Import-Staging-Tabellen werden von PostgreSQL je Sitzung verwaltet. Dauerhafte CarTrack-Tabellen liegen in `public`. Diese Rechte bleiben im laufenden Betrieb bestehen. Die Rolle erhält keine Superuser-, Datenbankerstellungs- oder Rollenverwaltungsrechte (`NOSUPERUSER`, `NOCREATEDB`, `NOCREATEROLE`). Die lokale Vorschau verwendet dieselben Rollenbeschränkungen in ihrer isolierten Testdatenbank.

Bei der Initialisierung durch Compose wird die eingeschränkte Anwendungsrolle getrennt vom privilegierten Bootstrap-Benutzer angelegt.

## Migrationen und Health
Der ASP.NET-Core-Host führt bei jedem Start ausstehende EF-Core-Migrationen über den gemeinsamen CarTrackDbContext aus, lokal wie in Produktion. Kein separater Migrationscontainer oder manueller Migrationsschritt.

Vor der Prüfung auf ausstehende Migrationen fordert der Host denselben exklusiven, sitzungsgebundenen PostgreSQL Advisory Lock (`0x436172547261636B` als `bigint`) wie der Katalogimport während seiner Datenbankphase an. Download und Archivprüfung sind durch eine separate Importsperre geschützt und blockieren die Startmigration nicht. Ist die gemeinsame Sperre belegt, wartet der Host standardmäßig bis zu 60 Sekunden. Das konfigurierbare Limit gilt nur für den Erwerb der Sperre. Der Host hält die Datenbankverbindung während der gesamten Prüfung und Migration offen und gibt die Sperre auch im Fehlerfall vor Rückgabe der Verbindung an den Pool frei. Bei inkompatiblen Schema-Upgrades muss die alte Instanz vor der Migration gestoppt werden, da die Migrationssperre laufende API-Anfragen nicht erfasst.

Bei Zeitüberschreitung oder Migrationsfehler bricht der Start mit einer verständlichen Fehlermeldung ab. Erst nach erfolgreicher Prüfung, gegebenenfalls Migration und Freigabe der Sperre darf der Host Bereitschaft melden und Hintergrunddienste starten.

- `/health/live` prüft die Reaktionsfähigkeit des Prozesses unabhängig von Datenbank und externen Diensten.
- `/health/ready` meldet Bereitschaft erst nach erfolgreicher Startmigration und bei erreichbarer Datenbank mit verfügbarem Schema. Der erste Katalogimport darf noch ausstehen.

Beide Endpunkte geben keine vertraulichen Details aus. GitHub- und Wikimedia-Ausfälle ändern den Health-Status nicht. Der Katalogstatus bleibt separat sichtbar.

Der Docker-Healthcheck startet das Anwendungsartefakt kurz mit `dotnet CarTrack.Api.dll --health-check`. Dieser Aufruf prüft `/health/ready` an `127.0.0.1:8080` und beendet sich mit Exitcode 0 bei HTTP 200, andernfalls mit Exitcode 1.

## Logging und Monitoring
Das integrierte .NET-Logging schreibt strukturiertes JSON auf die Standardausgabe des Containers. Das Log-Level ist konfigurierbar und steht standardmäßig auf `Information`. Erfasst werden Start und Herunterfahren, Datenbankmigrationen, Katalogimporte mit Laufzeit, automatische Hintergrundaufgaben, Fehler und unerwartete Ausnahmen.

OpenTelemetry 1.22.0 ist optional über den OTLP/HTTP-Protobuf-Metrikendpunkt aktivierbar. CarTrack erfasst dann ein Histogramm der HTTP-Anfragedauer mit statischer Routenvorlage, erlaubter HTTP-Methode und Statuscode. Ohne Endpunkt wird kein MeterProvider aufgebaut. Der Betrieb setzt keinen externen Monitoring-Dienst voraus. Logs und Telemetrie enthalten auch in Fehlerfällen keine FINs, Kennzeichen, persönlichen Fahrzeugdaten, Passwörter, Tokens, sonstigen Geheimnisse, Querystrings oder vollständigen Request-Bodies.

## Lizenz
Für den eigenen CarTrack-Quellcode gilt die [MIT-Lizenz](https://opensource.org/license/mit). Der Lizenztext mit Copyright-Vermerk steht in [LICENSE](../LICENSE). Die [Drittanbieterhinweise](../THIRD-PARTY-NOTICES.md), die im Build kopierten Paketlizenzen und die tatsächliche Ubuntu-Paketliste im Image dokumentieren Fahrzeugdaten, Bilder, Schriftarten, Bibliotheken und native Laufzeitpakete. Vor öffentlicher Verteilung die jeweilige Image-Inventarliste und Verfügbarkeit entsprechender Quellpakete prüfen.

## Veröffentlichung
Das öffentliche GitHub-Repository liegt unter `timia2109/cartrack`. Das zugehörige öffentliche GHCR-Paket ist `ghcr.io/timia2109/cartrack`. Am 20.12.2026 hat der Betreiber die erste Image-Veröffentlichung als `1.0.0` freigegeben.

## GitHub Actions
### CI
Jeder Push und jeder Pull Request durchläuft den CI-Workflow. Er veröffentlicht keine Images.

- Backend mit `dotnet restore --locked-mode` wiederherstellen und bauen. Unit-, API- und Integrationstests ausführen. Datenbanktests verwenden PostgreSQL 16 über Testcontainers.
- Frontend mit `bun install --frozen-lockfile` vorbereiten, Typecheck, Tests und Build ausführen. Kernabläufe mit Playwright für .NET in Chromium prüfen.
- Docker-Image bauen und SPA, API und Health-Endpunkte im laufenden Container prüfen.
- Auf dem AMD64-CI-Runner die .NET-Testprojekte nacheinander ausführen, um Konkurrenz zwischen den isolierten PostgreSQL-/Keycloak-Containern und Chromium beim Kaltstart zu vermeiden.

### Versionierung und Freigabe
CarTrack verwendet Semantic Versioning. Die Entwicklung beginnt mit `0.1.0` und bleibt bis zur vollständigen MVP-Abnahme bei `0.x.x`. Das erste abgenommene MVP erhält `1.0.0`. Ab dann erhöhen Fehlerbehebungen die Patch-Version, kompatible neue Funktionen die Minor-Version und inkompatible Änderungen die Major-Version.

Der Betreiber gibt eine Version manuell frei, indem er einen Git-Tag im Format `vX.Y.Z` erstellt und zu GitHub pusht. Für den markierten Commit läuft die CI. Erst nach erfolgreicher Prüfung veröffentlicht der Release-Workflow das Container-Image und das zugehörige GitHub-Release mit automatisch aus den Änderungen generierten Release Notes. Ein Push auf `main` allein erzeugt ausschließlich das Entwicklungsimage `edge`. Der Administrationsbereich zeigt die Anwendungsversion und den Git-Commit des Builds.

Der Docker-Build akzeptiert `CARTRACK_BUILD_VERSION` (SemVer ohne `v`) und `CARTRACK_BUILD_COMMIT` (vollständiger Git-Hash des gebauten Quellstands) als Build-Argumente. Die Werte werden beim .NET-Publish in die Assembly-Metadaten übernommen. `GET /api/v1/admin/status` liefert sie rollenbeschränkt aus. Lokale Builds ohne Argumente verwenden die Entwicklungsversion aus `Directory.Build.props` und melden einen unbekannten Commit (`null`). Die Test-Compose-Datei kann beide Argumente übernehmen. Bei uncommitteten Vorschauänderungen den Commit leer lassen.

### Release
Der separate Release-Workflow veröffentlicht über Buildx ein gemeinsames Multi-Arch-Image für `linux/amd64` und `linux/arm64` unter `ghcr.io/timia2109/cartrack`. Die CI prüft beide Linux-Architekturen und erzeugt erst nach erfolgreichen Jobs eine Kandidatendatei mit Git-Referenz und vollständigem Commit. Der Release-Workflow akzeptiert ausschließlich erfolgreiche Push-Läufe des CI-Workflows desselben Repositorys und überprüft die Kandidatendatei gegen die CI-Commit-ID sowie den aktuellen Remote-Referenzstand. Je Architektur baut ein eigener nativer Runner das Image und gibt dessen Digest an den Veröffentlichungsjob weiter. Dieser erzeugt den gemeinsamen OCI-Index nach erneutem Ref-Abgleich und erfolgreicher Prüfung beider Build-Ergebnisse.

Eine fehlgeschlagene Veröffentlichung kann auf `main` über den manuellen Start des Release-Workflows mit der ID des bereits erfolgreichen CI-Laufs wiederholt werden. Dieselbe CI-Kandidatenprüfung gilt auch für diesen Auslöser. Die Git-Referenz muss weiterhin auf den geprüften Commit zeigen.

| Auslöser | Image-Tags |
|---|---|
| Push auf `main` | `edge` |
| Manuell freigegebener Git-Tag `vX.Y.Z` | `X.Y.Z`, `X.Y`, `X` |
| Aktuelles stabiles Release | zusätzlich `latest` |

Nur die Release-Buildjobs und der anschließende Veröffentlichungsjob erhalten `packages:write`. GitHub Actions sind auf vollständige Commit-Hashes gepinnt. Pull Requests benötigen ausschließlich kurzlebige Testdatenbanken und Test-Keycloak ohne persönliche Secrets. Veröffentlichungsjobs werden mit `queue: max` sequenziell ausgeführt. Exakte stabile Versionstags sind unveränderlich; Minor-, Major- und Latest-Aliasse werden anhand vorhandener stabiler Registry-Versionen bestimmt. Ein verspäteter Build kann `edge` nicht auf einen überholten Commit zurücksetzen. Die README dokumentiert die Versionswahl. Die Spezifikation erteilt keine Freigabe für Push oder Veröffentlichung durch Codex.

## Fahrzeugbilder im MVP
Wikidata-Suche nach öffentlichen Modell-/Generationsdaten, Kandidaten über Commons-Dateimetadaten, Lizenz/Autor/Quell-URL speichern. Keine FIN/Kennzeichen/Userdaten übertragen. Nutzer bestätigt Bild, keine stillen Generationstreffer. Nur erlaubte Bildlizenzen verwenden und Attribution anzeigen, Downloads und Uploads sowie Dateigrößen begrenzen, MIME/Dateiinhalte prüfen, SSRF verhindern, keine beliebigen externen URLs proxien. Ausfälle ergeben Platzhalter. Vor der Bibliothekswahl HEIC-Dekodierung, WebP-Ausgabe, Lizenzbedingungen und Unterstützung beider Linux-Zielarchitekturen prüfen. Ausgewählte Wikimedia-Bilder und Lizenzangaben aus der lokalen Datenbank ausliefern. Kein S3-Zwang.
