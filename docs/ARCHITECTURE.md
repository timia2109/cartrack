# Softwarearchitektur

Die Architektur umfasst die MVP-Basis und die nach Version 1.0 implementierten Erweiterungen. Die fachlichen Anforderungen stehen in [POST-MVP.md](POST-MVP.md), die Prüfergebnisse und offenen Abnahmepunkte in [PROGRESS.md](PROGRESS.md). Die Architekturvorgaben zum gemeinsamen Host, zur Datenbank und zur Browser-Anmeldung gelten weiterhin.

## Verbindlicher Rahmen
Modularer Monolith, ein ASP.NET-Core-Host, ein Container-Image, PostgreSQL 16 ohne Extensions, ein EF Core DbContext-Typ, gemeinsame Migrationen. Der Host wendet ausstehende EF-Core-Migrationen beim Start selbst an. Erst nach erfolgreicher Schemaprüfung bzw. Migration wird die Anwendung bereit und darf der Katalogimport starten. Der Importer ist ein registrierter Hosted Service (`BackgroundService`), kein separater Prozess. Die SPA wird in Produktion von demselben Host unter derselben Origin ausgeliefert. Keycloak ist extern. Keine Pflicht zu Redis, Broker oder S3. Das MVP verwendet weder in der Entwicklung noch im Betrieb .NET Aspire.

```mermaid
flowchart LR
    B[Browser: React SPA] --> H[ASP.NET Core Host]
    B -. Anmeldeweiterleitung .-> K[Keycloak]
    H -. OIDC mit PKCE .-> K
    subgraph C[Ein CarTrack-Container / Prozess]
        H --> A[History / Application]
        H --> Q[Catalog Query]
        H --> I[Vehicle Images]
        W[Catalog BackgroundService] --> P[MeterApp Adapter]
        A --> D[Persistence / EF Core]
        Q --> D
        W --> D
    end
    D --> PG[(PostgreSQL)]
    P --> G[GitHub Releases]
    I --> M[Wikidata / Wikimedia Commons]
```

## Verbindliche Projektstruktur
```
CarTrack.slnx
src/
  CarTrack.Api/                    # einziger ausführbarer Host, Endpunkte, DI, wwwroot
  CarTrack.Domain/                 # fachliche Entitäten, Invarianten
  CarTrack.Application/            # Use-Cases, Ports, DTOs
  CarTrack.Infrastructure/         # DbContext, Konfigurationen, Migrationen, Repositories nach Bedarf
  CarTrack.VehicleCatalog/          # Importorchestrierung, Kataloglogik und Provider-Vertrag
  CarTrack.VehicleCatalog.Providers.MeterApp/ # HTTP/CSV/Manifest-Adapter, kein produktiver DB-Zugriff
  CarTrack.VehicleImages/           # erst bei Umsetzung des Bildfeatures anlegen
  CarTrack.Web/                    # React, TypeScript, bun.lock, build.ts
tests/
  CarTrack.UnitTests/
  CarTrack.IntegrationTests/
  CarTrack.Api.Tests/
  CarTrack.E2E.Tests/
deploy/                           # ergänzende Deployment-Dateien bei Bedarf
docs/
compose.yaml
compose.test.yaml
compose.standalone.yaml
.env.example
.env.test.example
```
Abhängigkeitsrichtung: Domain ohne Infrastruktur; Application hängt von Domain ab; Infrastructure implementiert Application-Ports; Catalog verwendet Domain/Application-Ports und kennt keinen API-Host; MeterApp implementiert den Provider-Vertrag des Catalog-Moduls; der Host ist Composition Root und registriert BackgroundService/Implementierungen. Der Katalogpersistenzvertrag liegt in Application und wird bei Bedarf von Infrastructure implementiert. Keine zweite EF-Persistence-Schicht und keine generischen Repository-Abstraktionen ohne konkreten Nutzen.

Verbindliche Basis ist .NET 10 LTS mit ASP.NET Core 10 und kompatiblen Versionen von EF Core und Npgsql. Beim Scaffold die konkreten Versionen anhand offizieller Kompatibilitätsangaben und der vorhandenen Umgebung prüfen und festlegen. SDK-Version über `global.json` fixieren. Kein Preview ohne Zustimmung. Konfiguration mit Options-Validierung, DI, IHttpClientFactory, TimeProvider, CancellationToken. Scoped `CarTrackDbContext` pro Request/Job; niemals parallel dieselbe Instanz. Für Bulk-Import Npgsql COPY in derselben kontrollierten DB/Transaktion verwenden, EF für Modell/Migration und normale Use-Cases. Keine unbeabsichtigten getrennten Transaktionen.

## NuGet und Build-Konventionen
- Alle .NET-Projekte verwenden NuGet Central Package Management. `Directory.Packages.props` im Repository-Stamm legt stabile Paketversionen ohne Wildcards fest. Die Projektdateien enthalten nur die benötigten Paketverweise ohne Versionsangaben.
- `Directory.Build.props` im Repository-Stamm aktiviert Nullable Reference Types und Implicit Usings für alle .NET-Projekte. Compilerwarnungen gelten als Fehler.
- Eine gemeinsame `.editorconfig` im Repository-Stamm legt die Codeformatierung fest.
- Die NuGet-Lockfiles (`packages.lock.json`) werden pro Projekt eingecheckt und bei Änderungen der Abhängigkeiten mit aktualisiert.

## Backend-Tests
Die drei Backend-Testprojekte verwenden xUnit v3 mit den integrierten Assertions (`Xunit.Assert`). Testdoubles externer Abhängigkeiten verwenden gezielt kleine eigene HTTP-Handler und kontrollierte Fixtures. Eine zusätzliche Mocking-Bibliothek ist für die vorhandenen Tests nicht erforderlich.

- `CarTrack.UnitTests` prüft Geschäftsregeln wie die zeitliche Zuordnung von Kennzeichen und Besitzzeiträumen.
- `CarTrack.IntegrationTests` prüft Migrationen, Constraints, Sperren und Katalogimporte gegen echtes PostgreSQL.
- `CarTrack.Api.Tests` prüft mit `Microsoft.AspNetCore.Mvc.Testing` HTTP-Endpunkte, Validierung, Authentifizierung und insbesondere die Isolation zwischen Benutzern.

Automatisierte Tests mit Datenbankzugriff verwenden über `Testcontainers.PostgreSql` eigene kurzlebige Container mit PostgreSQL 16. Die Datenbank und das Volume der lokalen Vorschau bleiben unangetastet.

## Frontend
Die Gestaltung basiert auf Tailwind CSS und daisyUI. Inter wird lokal ausgeliefert, Icons stammen aus Lucide React. CarTrack lädt keine externen Schriftarten und bindet keine Tracking-Dienste ein.

React SPA + TypeScript 7, Bun als Paketmanager/Bundler/Devserver, Tailwind CSS + daisyUI. `bun install --frozen-lockfile`; Build-Skript via `Bun.build` mit Tailwind-Plugin. Entwicklungsserver separat mit einem begrenzten Bun-Dev-Proxy für API- und Authentifizierungsrouten unter derselben Browser-Origin. Keine permissive Produktions-CORS. SPA-Routing fallback nur für UI-Routen, API-404 bleibt API-404. Bun ist nicht im Produktionslaufzeitimage erforderlich.

React Router steuert die Navigation. TanStack Query verwaltet API-Abfragen, Aktualisierungen und den flüchtigen Cache. HTTP-Anfragen verwenden die native `fetch`-API. Persönliche Fahrzeugdaten dürfen im Browser nur im Arbeitsspeicher zwischengespeichert werden. Bei Abmeldung oder Kontowechsel den persönlichen Cache leeren und verhindern, dass verspätete Antworten Daten des vorherigen Kontos einblenden.

React Hook Form verwaltet Formulare, Zod prüft Eingaben im Frontend. Die verbindliche Validierung erfolgt im Backend. Recharts stellt interaktive Statistiken dar. React Context verwaltet globale UI-Einstellungen. Kein Redux oder weiterer globaler Zustandsspeicher.

## Internationalisierung
Die SPA verwendet i18next mit react-i18next. Übersetzungen liegen nach Sprache und Fachbereich getrennt unter `src/CarTrack.Web/src/locales/{de,en}/`, etwa in `common.json`, `vehicles.json` und `history.json`. Die API liefert in `ProblemDetails` stabile maschinenlesbare Fehlercodes. Das Frontend übersetzt sie in die gewählte Sprache.

## Frontend-Tests
- `bun test` prüft TypeScript-Logik wie Datumsformatierung, Eingabevalidierung und die Umrechnung von kW in PS.
- React Testing Library und `happy-dom` prüfen mit `bun test` Formulare, Suche, Filter, Ladezustände, Fehlermeldungen und die Darstellung der Historie.
- `CarTrack.E2E.Tests` verwendet Playwright für .NET mit xUnit. Die Tests prüfen in Chromium das Anlegen und erneute Fahren eines Fahrzeugs, Kauf und Verkauf, Kennzeichenwechsel und Benutzerisolation. Sie decken Desktop- und Smartphone-Ansichten ab. Firefox und WebKit können später bei Bedarf hinzukommen.

## API-Struktur
CarTrack.Api verwendet ASP.NET Core Minimal APIs. Pro Fachbereich registriert eine eigene Datei unter `Endpoints/` die Routen als Route Group mit gemeinsamen Zugriffsregeln. `Program.cs` bindet die Gruppen ein. Die Endpunkte verarbeiten HTTP-Anfragen, rufen Anwendungsfälle auf und liefern HTTP-Antworten. Die Geschäftslogik liegt in Application und Domain. Fehlerantworten verwenden einheitlich `ProblemDetails`.

### Katalogsuche
Die API durchsucht über EF Core ausschließlich den lokalen PostgreSQL-Katalog ohne Extensions. Die Suche bietet keinen Länderfilter und berücksichtigt Modelle unabhängig von ihrer Marktzuordnung. Jeder Suchbegriff muss im Hersteller- oder Modellnamen oder in einem zugeordneten Alias vorkommen. Die API zeigt den offiziellen Katalognamen und fasst mehrere Treffer für dieselbe Modell-ID vor der Seiteneinteilung zusammen. Groß- und Kleinschreibung spielen keine Rolle. Die persönliche Fahrzeugtypauswahl sowie Filter für Hersteller, Modell und Modelljahr schränken die Treffer zusätzlich ein. Exakte Treffer stehen vor Teiltreffern. Die API sortiert vor der Seiteneinteilung und verwendet bei Gleichstand eine stabile Reihenfolge. Die SPA startet die Live-Suche 300 ms nach der letzten Eingabe. Automatische Tippfehlerkorrektur gehört nicht zum MVP.

### Routenentwurf (vor Festschreibung bestätigen)
Basis `/api/v1`; DTOs statt EF-Entitäten. Konsistente Validierungsfehler, paginierte Listen, Cancellation. Keine UserId aus Request als Autorität. Private Fahrzeugprofile werden vollständig über PUT mit der vom Detail gelieferten Versionskennung im `If-Match`-Header aktualisiert. Fehlende, ungültige oder veraltete Kennungen werden mit stabilen Fehlercodes abgelehnt.

| Methode | Route | Zweck |
|---|---|---|
| GET | /me | lokale Identität |
| GET | /catalog/search?q=&make=&model=&year=&page=&limit= | lokale Suche, stabile IDs |
| GET | /catalog/models/{id} | Modell/Optionen |
| GET | /me/preferences/vehicle-types | persönliche aktive Katalogtypen mit Einstellungen |
| PUT | /me/preferences/vehicle-types/{id} | einzelne Typpräferenz aktualisieren (CSRF) |
| GET | /reference/countries | ISO-Ländercodes |
| PUT | /me/preferences/plate-country | persönliches Standardland (CSRF) |
| GET | /vehicles | private Fahrzeuge/Filter |
| POST | /vehicles | konkretes Fahrzeug |
| GET/PUT/DELETE | /vehicles/{id} | Detail/Profil vollständig aktualisieren/In den persönlichen Papierkorb verschieben |
| GET/POST/PUT | /vehicles/{id}/technical-details | optionales technisches Profil mit eigener Version |
| GET | /vehicles/{id}/deletion-preview | aktuelle Löschvorschau mit ETag; optional Art und ID eines Kindobjekts |
| GET | /recycle-bin | persönliche Löschgruppen und Aufbewahrungsfrist |
| GET | /recycle-bin/{vehicleId}/{kind}/{id} | wiederherstellbare Gruppendetails und Version |
| POST | /recycle-bin/{vehicleId}/{kind}/{id}/restore | komplette Gruppe atomar mit optionalen Korrekturen wiederherstellen |
| GET | /recycle-bin/{vehicleId}/{kind}/{id}/purge-preview | Vorschau für die endgültige Löschung |
| POST | /recycle-bin/{vehicleId}/{kind}/{id}/purge | endgültige Löschung mit Bestätigung und ETag |
| POST | /vehicles/capture | atomare Schnellaufnahme mit Fahrt oder Besitz und optionalem Kennzeichen |
| POST | /vehicles/lookup | Suche nach FIN/Kennzeichen + Datum |
| GET/POST/PUT/DELETE | /vehicles/{id}/driving-events[/{eventId}] | Ereignis verwalten |
| GET/POST/PUT/DELETE | /vehicles/{id}/ownership-periods[/{periodId}] | Besitz verwalten |
| GET/POST/PUT/DELETE | /vehicles/{id}/ownership-periods/{periodId}/odometer-readings[/{readingId}] | Kilometerstände verwalten |
| GET/POST | /vehicles/{id}/odometer | Physische Kilometerstandshistorie lesen und eine Messung hinzufügen |
| GET | /vehicles/{id}/owners | Aktuelle, berechtigte Mitbesitzer |
| POST | /vehicles/{id}/ownership/end | Aktuellen, geplanten oder rückwirkend bestätigten gemeinsamen Besitz beenden |
| GET | /sharing/users | Lokale Benutzer für Einladungen suchen |
| GET/POST | /sharing/invitations | Persönliche Einladungen auflisten und erstellen |
| POST | /sharing/invitations/{id}/accept, /decline, /cancel | Einladung beantworten oder zurückziehen |
| GET | /vehicles/{id}/profile-export | Versioniertes Fahrzeugprofil als ZIP |
| POST | /vehicles/profile-import | ZIP als neues lokales Fahrzeug importieren |
| GET/POST/DELETE | /me/api-keys[/{id}] | Persönliche API-Schlüssel verwalten (Browser-Sitzung) |
| GET/POST/PUT/DELETE | /vehicles/{id}/plate-assignments[/{assignmentId}] | bestätigte Zuordnung verwalten |
| GET/POST/PUT/DELETE | /vehicles/{id}/driving-events/{eventId}/plate-observations[/{observationId}] | einzelne Beobachtungen verwalten |
| POST | /search | globale lokale Suche mit privaten und öffentlichen Treffern |
| GET | /history | Zeitleiste mit optionalem Filter nach Nutzungsart |
| GET/POST | /statistics bzw. /statistics/query | persönliche Gesamtstatistik und geschützte gefilterte Abfrage |
| GET | /garage | Besitzstatus und optionaler Filter nach Besitztyp |
| GET | /catalog/status | Datenstand/Importzustand ohne sensible Interna |

Nur POST-Lookup mit Body für Kennzeichen/FIN implementieren. Atomare Use-Cases für Fahrzeug + initiales Ereignis/Besitz + Kennzeichen vorsehen, damit keine halbfertigen Datensätze entstehen. Bearbeitungen verwenden eine Versionskennung; veraltete Änderungen ergeben einen Konflikt mit Möglichkeit zum Neuladen. Mehrzeilige Regeln werden innerhalb der Transaktion unter Sperre eines gemeinsamen stabilen Datensatzes geprüft. Mehrere Sperren in stabiler Reihenfolge erwerben. Aktive FINs werden zusätzlich durch einen partiellen eindeutigen Index abgesichert.

## Authentifizierung und Sicherheit
Der ASP.NET-Core-Host übernimmt als Backend for Frontend (BFF) die Anmeldung über Keycloak. Er verwendet als vertraulicher OIDC-Client den Authorization Code Flow mit PKCE und Client Secret. Er prüft Aussteller, Zielgruppe, Signatur und Gültigkeit des ID-Tokens. Client Secret, Access- und Refresh-Tokens bleiben im Backend. React erhält keine Tokens zur Anmeldung und speichert sie auch nicht im Local Storage.

Der Browser authentifiziert API-Aufrufe über ein mit ASP.NET Core Data Protection geschütztes Sitzungscookie (Secure, HttpOnly, SameSite passend zum OIDC-Ablauf). Der Host speichert den Schlüsselring über `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` im bestehenden `CarTrackDbContext` in PostgreSQL. Die Schlüssel bleiben über Containerwechsel hinweg erhalten. In Produktion und lokalen Tests speichert CarTrack den Schlüsselring ohne anwendungsseitige Verschlüsselung. Schreibende Anfragen erfordern CSRF-Schutz. Beim Abmelden beendet der Host die lokale Sitzung und leitet zur zentralen Abmeldung bei Keycloak weiter.

Produktion lauscht intern per HTTP hinter einem vertrauenswürdigen Reverse Proxy mit TLS-Terminierung. Nur für eine als `Development` konfigurierte HTTP-Loopback-Origin verwendet CarTrack separate Entwicklungs-Cookies ohne Secure-Attribut und einen OIDC-Code-Callback im Query-Modus mit SameSite=Lax. Der Keycloak-Issuer selbst verwendet auch in der Entwicklung HTTPS. Produktions-Cookies bleiben Secure.

Keine lokale Passwortverwaltung. Lokale Nutzeridentität anhand `(issuer, subject)` statt E-Mail/Name. Kein Vertrauen in frei gesetzte Forwarded Headers. Trusted Proxies konfigurieren.

Die Bezeichnungen `user` und `admin` stehen in der gesamten Spezifikation für die konfigurierten Client-Rollen. Bei abweichender Konfiguration gelten ausschließlich die eingestellten Namen.

Der Host prüft vor dem Erstellen der CarTrack-Sitzung, ob das validierte Access-Token die Rolle `user` unter `resource_access.<client-id>.roles` für den konfigurierten CarTrack-Client enthält. Das Access-Token wird auf Aussteller, Zielgruppe des CarTrack-Clients, Signatur und Gültigkeit geprüft und muss zur Identität des validierten ID-Tokens gehören. Fehlt der Nachweis, verweigert der Host den Zugang. Gleichnamige Realm-Rollen oder Rollen anderer Clients genügen nicht. Bei einer Erneuerung gilt dieselbe Rollenquelle.

Erst nach erfolgreicher Rollenprüfung legt der Host bei der ersten Anmeldung den lokalen Benutzer an (Just-in-Time-Provisioning). Er verwendet bei jeder weiteren Anmeldung dieselbe lokale ID und aktualisiert Anzeigename und letzten Anmeldezeitpunkt. Bei fehlender Berechtigung bleiben bestehende Daten unverändert.

Der Host verlangt für jeden Admin-Endpunkt beide Client-Rollen `user` und `admin` des konfigurierten CarTrack-Clients. Das gilt auch bei direkten API-Aufrufen. Die SPA zeigt den Administrationsbereich nur mit beiden Rollen. Die zusätzlichen Rechte beschränken sich auf den manuellen Katalogimport, die Einsicht in Importhistorie und bereinigte Fehler sowie die Anzeige von Systemstatus, Anwendungsversion und Git-Commit des Builds.

Jede private Query und Mutation auf den authentifizierten Benutzer scopen; auch Kindobjekte prüfen. Explizit angenommene Einladungen sind Grundlage für den Zugriff auf gemeinsame Fahrzeugdaten. Die anderen privaten IDs eines Mitbesitzers bleiben geschützt. Unbefugte IDs ohne Informationsleck behandeln. Keine sensitiven Request-Bodies, Querystrings, FIN/Kennzeichen oder Tokens in Logs/Telemetry. Ein gemeinsamer Katalog enthält niemals private Daten.

### Persönliche API-Schlüssel und API-Dokumentation

Benutzer erstellen und widerrufen persönliche Schlüssel über ihre Browser-Sitzung. PostgreSQL speichert den Hash des zufällig erzeugten Schlüssels, seinen Namen und die Lebenszykluszeitpunkte. Eine erfolgreiche Bearer-Authentifizierung verwendet dieselbe lokale Benutzer-ID wie eine Browser-Sitzung. Der Schlüssel gewährt Zugriff auf die persönlichen Routen und ist bis zu seinem Widerruf oder Ablauf unabhängig von Keycloak gültig. Schlüsselverwaltung und Administration erfordern eine Browser-Sitzung; CSRF gilt für deren Schreibzugriffe.

Die öffentlichen Routen `/openapi/v1.json` und `/scalar` sind auch in Produktion verfügbar. Scalar lädt seine Assets lokal und hält eingegebene Zugangsdaten nur im laufenden Browserzustand. Die API-Vertragsinformationen umfassen die Bearer- und Browser-Authentifizierung, Versionskennung, Fehler und Dateiübertragungen.

### Gemeinsame Fahrzeuge und Profiltransfer

Eine gemeinsame physische Fahrzeug-ID verbindet die persönlichen Fahrzeugreferenzen aktiver Mitbesitzer. Die vorhandenen privaten Parent-/Child-Schlüssel bleiben erhalten. Profil-, Technik-, Kennzeichen- und Galeriedaten werden innerhalb der PostgreSQL-Transaktion zu den berechtigten Referenzen synchronisiert. Die physische Zeilensperre serialisiert Änderungen. Persönliche Fahrten, Besitzperioden, Spitznamen und Notizen bleiben kontobezogen. Die gemeinsame Chronik zeigt freigegebene Fahrtdaten mit Fahrerzuordnung.

Beim Ende einer Mitgliedschaft wird eine historische Referenz mit eigenen Daten und Messständen abgetrennt. Bei rückwirkendem Besitzende verlangt die Beendigungsroute `confirmHistoricalProfile` als bewusste Auswahl und nimmt optional `imageIds` für einzeln bestätigte historische Bilder entgegen. Ohne bestätigte technische Angaben bleibt das historische Profil auf Hersteller, Modell und persönliche Texte beschränkt. Kilometerstände und Kennzeichen werden zeitlich auf das Abgabedatum begrenzt. Die allgemeine Besitzperioden-API verweist bei rückwirkender oder undatierter Auflösung einer aktiven gemeinsamen Mitgliedschaft an die Beendigungsroute. Einzeln freigegebene Fahrten verwenden separat gespeicherte historische Profilinformationen, bestätigte zeitlich passende Kennzeichen und bewusst ausgewählte Bilder. Gemeinsame Profiländerungen erreichen diese historischen Referenzen nicht mehr.

Der [Profiltransfer](PROFILE-EXCHANGE.md) verwendet ein versioniertes ZIP. Der Export liest einen konsistenten Datenstand. Vor dem Import werden Einträge und Bilddateien einschließlich der nativen Dekodierung validiert. Das neue Fahrzeug, seine Technik, die Kennzeichenzuordnungen und Bilddaten werden atomar gespeichert.

### Laufende Sitzungen
- Nach 7 Tagen Inaktivität endet die Sitzung. Aktivität verlängert die Inaktivitätsfrist automatisch, höchstens bis 30 Tage nach der ursprünglichen Anmeldung. Kürzere Keycloak-Grenzen gelten weiterhin. Alle drei Zeitlimits einschließlich des Prüfintervalls sind konfigurierbar.
- Sobald seit der letzten erfolgreichen Berechtigungsprüfung 15 Minuten vergangen sind, prüft der Host vor dem nächsten geschützten Zugriff den aktuellen Kontostatus und die Client-Rollen bei Keycloak. Aktivität allein verschiebt diesen Prüfzeitpunkt nicht.
- Mehrere parallele Sitzungen pro Benutzer sind möglich. Das Sitzungscookie enthält ausschließlich eine geschützte Referenz auf die serverseitige Sitzung. Beim Logout löscht der Host den zugehörigen Datensatz. Fehlende oder abgelaufene Sitzungen gewähren keinen Zugriff. Das Backend bereinigt abgelaufene Sitzungen automatisch im selben Prozess.
- Der Host verschlüsselt Refresh-Tokens mit ASP.NET Core Data Protection und speichert sie ausschließlich serverseitig in `UserSessions`. Bei fälliger Prüfung fordert er mit dem Refresh-Token neue Tokens bei Keycloak an. Er übernimmt die Client-Rollen aus den neu ausgestellten, validierten Tokens. Dafür benötigt CarTrack keine Keycloak-Adminrechte.
- Pro Sitzung darf auch über mehrere Instanzen hinweg nur eine Erneuerung gleichzeitig laufen. Nach Sperrerwerb den Sitzungsstand erneut prüfen. Bei Rotation ersetzt der Host das bisherige Refresh-Token und die geprüften Client-Berechtigungen atomar. Bei unklarem Ausgang einer Erneuerung keine Wiederholung mit einem möglicherweise bereits verwendeten Refresh-Token durchführen. Ist keine sichere Erneuerung möglich oder lehnt Keycloak die Sitzung endgültig ab, beendet der Host die lokale Sitzung und verlangt eine erneute Anmeldung. Ein verspätetes Ergebnis darf eine gelöschte Sitzung nicht reaktivieren.
- Die sitzungsgebundene PostgreSQL-Sperre wird aus der UUID der Sitzung abgeleitet und liegt im negativen Bereich der Advisory-Lock-Schlüssel. Schema- und Importsperren verwenden positive Schlüssel. Ein dauerhaft gespeicherter Erneuerungsmarker vor dem HTTP-Aufruf schützt auch bei Abbruch des Hosts vor Wiederholung einer möglicherweise erfolgten Rotation.
- Bei deaktiviertem Konto oder fehlender Rolle `user` endet die lokale Sitzung. Fehlt nur `admin`, entfallen die Admin-Rechte vor Ausführung der Anfrage. Die normale Nutzung bleibt möglich.
- Ist Keycloak bei fälliger Prüfung nicht erreichbar, verweigert der Host geschützte Zugriffe bis zur erfolgreichen Prüfung. Fehlversuche setzen das Prüfintervall nicht zurück. Abgelaufene Sitzungen erfordern eine neue Anmeldung.

### BFF-Routen

- `GET /auth/login` startet die Anmeldeweiterleitung an Keycloak.
- `GET /api/v1/me` liefert die lokale Identität und die für die aktuelle Sitzung geprüften Berechtigungen.
- `PATCH /api/v1/me/preferences` speichert die persönliche Sprache (`de`, `en` oder `null` für Browsersprache) ausschließlich beim authentifizierten lokalen Nutzer. Die Nutzer-ID stammt aus der Sitzung. Die Anfrage benötigt den Antiforgery-Request-Token im Header.
- `GET /api/v1/admin/status` erfordert beide CarTrack-Client-Rollen und liefert Anwendungsversion, Git-Commit soweit im Build vorhanden und den Datenbank-Bereitschaftsstatus ohne Diagnose- oder personenbezogene Daten.
- `GET /auth/csrf` stellt dem Browser den serverseitigen ASP.NET-Antiforgery-Request-Token bereit. Schreibende API-Anfragen benötigen ihn im Header `X-CSRF-TOKEN`.
- `POST /auth/logout` validiert den Antiforgery-Token aus dem Formular, beendet die lokale Sitzung und leitet den Browser zur zentralen Keycloak-Abmeldung mit `client_id` und registrierter Rücksprung-URI weiter. Keycloak kann eine Abmeldebestätigung anzeigen. Ein ID-Token wird nicht für Logout-Zwecke persistiert.

Die Auth-Integrationstests nutzen einen kurzlebigen realen Keycloak mit fiktivem Realm; die lokale Compose-Vorschau verwendet weiterhin den externen Keycloak des Betreibers.

## Fahrzeugbilder
`CarTrack.VehicleImages` unterstützt private Uploads und die Suche nach öffentlichen Modellbildern. Der Host speichert Bilddaten und Metadaten über den gemeinsamen `CarTrackDbContext` in PostgreSQL. Listen und Suchergebnisse laden die Bildinhalte nur auf gesonderte Anfrage. Der Host prüft bei jedem Zugriff auf private Bilder die Zugehörigkeit des Fahrzeugs zum angemeldeten Benutzer. Die externe Suche verwendet ausschließlich öffentliche Katalogangaben.

## Ausfallverhalten
Externe Katalog-/Bilddienste gehören nicht zum kritischen Request-Pfad. API startet mit DB und vorhandenen Daten, erster Import im Hintergrund. Ohne Katalog manuelle Eingabe; Datenstand anzeigen. Keycloak ist für Anmeldung und fällige Berechtigungsprüfungen erforderlich. In Produktion ist keine dauerhaft verfügbare Internetverbindung für Fahrzeugdaten nötig; keine echte Client-Offline-Funktion vereinbart.
