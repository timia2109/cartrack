# Inkrementeller Umsetzungsplan

Jede Etappe in kleine funktionierende Slices teilen. AGENTS.md gilt; echte lokale Commits nach validierten Slices. Vom Betreiber seit 18.12.2026 delegierte Umsetzungsentscheidungen mit Begründung zur Abnahme in IMPLEMENTATION-DECISIONS.md dokumentieren. Fortschritt und Prüfungen in PROGRESS.md pflegen.

| Etappe | Ergebnis / Abnahme | Beispiel-Commits |
|---|---|---|
| 0 – Klärung | Repo/Git/SDK prüfen, erste Entscheidungen bestätigen, Plan aktualisieren. Kein ungefragtes Remote/Scaffold. | `docs: confirm initial architecture decisions` |
| 1 – Basis | Ein Host, Projektgrenzen, ein EF DbContext und initiale Migration, Bun-SPA mit Tailwind/daisyUI und i18next für Deutsch und Englisch. Test-Compose baut lokale Änderungen und liefert die SPA aus. Startmigration mit der dedizierten Anwendungsrolle gegen PostgreSQL 16 ohne zusätzliche Extensions bei Erststart, Neustart, Upgrade und Fehler prüfen. Build und Start dokumentiert. | `chore: scaffold application host`, `feat: configure PostgreSQL persistence`, `feat: scaffold Bun frontend` |
| 2 – Auth | Lokale Vorschau mit vorhandenem Keycloak und dokumentierter Redirect-URI, BFF mit Cookie-Sitzung und lokaler User-ID. Zugang mit CarTrack-Client-Rolle `user` und Ablehnung bei fehlender Rolle, gleichnamiger Realm-Rolle oder Rolle eines anderen Clients prüfen. Parallele Erstanmeldungen, Profilaktualisierung, Erhalt der Sprachwahl und Rollenentzug mit erneuter Freigabe testen. Admin-Endpunkte mit jeder Rollenkombination direkt prüfen. Zentralen Logout, CSRF-Abwehr, Schlüsselpersistenz und Benutzerisolation testen. | `feat: integrate Keycloak authentication`, `test: enforce user isolation` |
| 3 – Katalog | Lokale Katalogtabellen in `public`, MeterApp-Adapter, Snapshot-Fixtures, Suchtests für kombinierte Teilbegriffe, Filter und stabile Trefferreihenfolge über Seitengrenzen, Import/Delta/Locks, manueller Admin-Start, Importhistorie, Status, Ausfalltests. | `feat: add vehicle catalog`, `feat: import MeterApp snapshots`, `feat: apply catalog deltas`, `test: cover sync rollback` |
| 4 – Fahrzeughistorie | Konkrete Fahrzeuge, manuelle Eingabe, technische Details, Ereignisse, Besitz, Kennzeichenzeiträume mit EF-Core-Prüfung und Lookup. Atomare Erfassung. Persönlicher Papierkorb mit Wiederherstellung, endgültiger Löschung und automatischer Bereinigung. Gegen PostgreSQL 16 testen, dass bei zwei parallelen API-Anfragen für dasselbe Kennzeichen eines Benutzers mit eindeutig mehrtägig überlappenden bestätigten Zeiträumen für verschiedene Fahrzeuge nur eine Zuordnung gespeichert wird. | `feat: record vehicles and driving events`, `feat: track ownership periods`, `feat: add temporal plate assignments` |
| 5 – SPA | Administrationsbereich mit Importsteuerung, Historie, bereinigten Fehlern, Systemstatus und Version. Rollenabhängige Sichtbarkeit und Isolation privater Daten auch für Administratoren testen. Persönliche [Statistikseite](PRODUCT.md#persönliche-statistiken-im-mvp) mit Karten und interaktiven Diagrammen. Filter, Rekorde, Jahreswerte, fehlende Angaben, Doppelzählungen und Kontentrennung testen. Papierkorb und Löschvorschau, Schnellerfassung, Katalogsuche mit Tests für die 300-ms-Verzögerung, Duplikatvorschläge, Garage, Historie, Details, Fehler-/Leerzustände und [responsive Navigation](PRODUCT.md#navigation) mit globaler Suche und Touchformularen. Sprachwechsel, Fallback, Formate und lokalisierte Fehler prüfen. Komponententests und End-to-End-Tests der Kernabläufe in Chromium für Desktop- und Smartphone-Ansichten. | `feat: add vehicle capture flow`, `feat: show garage and history` |
| 6 – Fahrzeugbilder | Private Mehrfach-Uploads, Galerie, Hauptbild und manuelle Wikimedia-Auswahl mit Quellen- und Lizenzanzeige. [Uploadformate und Bildoptimierung](PRODUCT.md#eigene-fotos), Speicherung in PostgreSQL 16, Wiederherstellung und endgültige Löschung privater Bilder, Kontentrennung, Vorrang eigener Fotos, ausgehende Suchdaten und Platzhalter bei Ausfall testen. | `feat: add private vehicle gallery`, `feat: add model image search` |
| 7 – Delivery | Alle drei [Compose-Varianten](DELIVERY.md#docker-compose) mit passenden Vorlagen prüfen, inklusive getrennter Test- und Produktionsvolumes. Produktionspaket und Upgrade mit Startmigration prüfen, Health/Logging, Anleitung für Konfiguration, Installation, Updates, Backup und Wiederherstellung sowie [GitHub Actions](DELIVERY.md#github-actions). Tag-Zuordnung und Ausschluss von Veröffentlichungen bei Pull Requests oder fehlender erfolgreicher CI für den Ziel-Commit prüfen. Smoke-Test AMD64/ARM64 soweit Umgebung erlaubt. Keine ungefragte Veröffentlichung. | `build: package single application image`, `ci: configure multi-arch builds`, `docs: add self-hosting guide` |

### Startmigration und Katalogimport in Etappen 1 und 3
Prüfen, dass alle CarTrack-Tabellen einschließlich der EF-Core-Migrationshistorie in `public` liegen. Zwei Hosts parallel gegen dieselbe PostgreSQL-16-Testdatenbank starten. Prüfen, dass nur einer die ausstehende Migration anwendet und der andere anschließend den aktuellen Stand erkennt. Bei blockierter gemeinsamer Sperre den Startabbruch nach konfigurierter Wartezeit prüfen. Bei Migrationsfehler darf der Host keine Bereitschaft melden. Nach Fehler oder Abbruch muss ein neuer Start die Sperre erwerben können. Beide Richtungen testen: Ein Import in der Datenbankphase verzögert eine Migration, eine laufende Migration verhindert die Datenbankphase des Imports. Ein Import während Download oder Archivprüfung lässt die Migration zu. Schemakompatibilität beim Wechsel in die Datenbankphase, separate Importsperre und Verbindungsverlust prüfen.

### Checkpoints für Etappe 1

1. Reproduzierbare .NET-Host-Basis und bestätigte Projektstruktur mit Build und Laufzeitprüfung.
2. PostgreSQL-Persistenz mit gemeinsamem DbContext, erster Migration und isolierten Integrationstests. Zwei getrennte Sperren nach bestätigtem Review-Punkt 6 berücksichtigen.
3. Bun-SPA, Tailwind/daisyUI, Internationalisierung und Frontend-Tests.
4. Single-Image-Build mit bestätigten Base-Image-Tags und isolierte Test-Compose-Vorschau einschließlich Neustart- und Upgrade-Prüfung. Bestätigten Review-Punkt 13 berücksichtigen.

### Betriebsprüfungen in Etappe 7
JSON-Ausgabe und konfigurierbares Log-Level prüfen. Bei Datenbankausfall nach dem Start bleibt der Prozess live und verliert die Bereitschaft. GitHub- und Wikimedia-Ausfälle dürfen beide Prüfungen nicht beeinträchtigen. Den Betrieb ohne Monitoring-Dienst sowie mit aktivierter OpenTelemetry testen. Mit fiktiven Eingaben auch auf Fehlerpfaden prüfen, dass geschützte Inhalte weder in Logs noch in Telemetrie oder Health-Antworten erscheinen.

### Sitzungsprüfungen in Etappe 2
Nach einem Containerwechsel mit derselben PostgreSQL-Datenbank prüfen, dass ein weiterhin gültiges Sitzungscookie akzeptiert wird. Fehlende Pflichtangaben und abweichende Rollennamen testen. Mit kontrollierter Zeit Inaktivität, automatische Verlängerung und absolute Laufzeit prüfen. Rollenentzug für beide Rollen, Kontodeaktivierung sowie Keycloak-Ausfall vor und bei Fälligkeit simulieren. Wiederzugriff erst nach erfolgreicher Prüfung innerhalb der gültigen Sitzung testen.

Der tatsächliche Containerwechsel-Test benötigt ein lokal gebautes CarTrack-Image und wird über `CARTRACK_TEST_APP_IMAGE` aktiviert (siehe [README](../README.md#tests)). Er verwendet eine isolierte Testdatenbank und einen realen Test-Keycloak. Die Anmeldung an der externen lokalen Vorschau wird separat nach Bereitstellung des vorhandenen Keycloak-Clients geprüft.

Parallele Sitzungen eines Benutzers, geschützte Cookie-Referenz und verschlüsselte Speicherung prüfen. Nach Logout muss die gelöschte Sitzung auch bei erneuter Vorlage des Cookies ungültig sein. Automatische Bereinigung abgelaufener Sitzungen ohne Verlust aktiver Sitzungen testen.

Vor Freigabe mit einem echten Keycloak prüfen, dass Rollenentzug und Kontodeaktivierung bei der nächsten fälligen Token-Erneuerung wirksam werden. Rotation bei parallelen Anfragen, abgelaufene Keycloak-Sitzungen und die Abgrenzung zu vorübergehenden Verbindungsfehlern testen.

## Definition of Done pro Slice
- Anforderungen erfüllt, keine ungeklärte fachliche Entscheidung; Fehlerpfade und Datenschutz berücksichtigt.
- Relevante Unit-/Integration-/UI-Tests tatsächlich ausgeführt, Build/Lint/Typecheck nach Bedarf. PostgreSQL-spezifische Funktionen gegen PostgreSQL getestet.
- Diff geprüft, keine Secrets, keine unnötige Dependency; Dokumentation/Progress aktualisiert.
- Lokaler Commit vorhanden, Hash/Tests dem Nutzer gemeldet. Bei Blocker keine falschen Erfolgsangaben.

## MVP-Freigabe
Sämtliche Abnahmekriterien in PRODUCT.md und CATALOG-SYNC.md erfüllt; Installation aus sauberer Umgebung dokumentiert und getestet. Isolation, Backup/Restore und Startmigration geprüft. Optionale Funktionen klar als nicht implementiert/disabled kennzeichnen. Veröffentlichung nur nach expliziter Freigabe.

## Erweiterungen nach Version 1.0

Die [fachliche Spezifikation nach dem MVP](POST-MVP.md) mit technischem Entwurf und Abnahmekriterien ist seit dem 21.12.2026 bestätigt. Die nachfolgenden Etappen setzen auf dem freigegebenen MVP auf. Sie sind geplant und beginnen erst nach Freigabe zur Umsetzung. Die frühere MVP-Abnahme bleibt dokumentiert. Eine Freigabe neuer Images oder ein Git-Push ist gesondert zu beauftragen.

### Reihenfolge und Abhängigkeiten

| Etappe | Ergebnis | Abhängigkeiten |
|---|---|---|
| 8 – Ausgangsprüfung und Dashboard-Kennzeichen | Historisch korrekte Kennzeichen im Dashboard; EEA-Machbarkeit frühzeitig prüfen | MVP-Stand |
| 9 – Logo und iPhone-Web-App | Eigenständige Bildmarke und installierbare Online-Web-App | MVP-Stand; Logo vor Icon-Integration |
| 10 – Persönliche API-Schlüssel | Lokale Schlüsselverwaltung und vollständige persönliche API-Authentifizierung | MVP-Stand |
| 11 – OpenAPI und Scalar | Öffentliche API-Dokumentation einschließlich persönlicher Schlüssel, auch in Produktion | Etappe 10 für interaktive API-Schlüssel-Aufrufe |
| 12 – Gemeinsames Fahrzeugmodell | Datenmigration und abgesicherte Grundlage für gemeinsam gepflegte Fahrzeuge | Etappen 8 und 10 als Regressionsgrundlage |
| 13 – Fahrzeugbezogene Kilometerstände | Gemeinsame Messwertreihe und einfache Lese-/Schreib-API | Etappen 10–12 |
| 14 – Gemeinsamer Besitz | Benutzersuche, Einladungen, gleichberechtigte Mitbesitzer, historische Stände bei Abgabe | Etappen 12–13 |
| 15 – Einzelne Fahrt teilen | Einladung und Bestätigung, Fahrerzuordnung, historische Fahrzeugansicht, persönliche Statistik | Etappe 14 |
| 16 – Portabler Fahrzeugimport/-export | Versionierte Profildatei mit Bildern, optionaler FIN/Kennzeichen | Etappen 12–15 für das endgültige Fahrzeug- und Berechtigungsmodell |
| 17 – Technische Fahrzeugvarianten | EEA-Import, belegte Varianten und feldweise Übernahme | Erfolgreiche EEA-Machbarkeitsprüfung aus Etappe 8; Fahrzeugprofil und Katalogschnittstellen |
| 18 – Gemeinsame Abnahme und Betrieb | Reale Migration, kombinierte Berechtigungen, UI, API-Vertrag und Produktionsimage geprüft | Alle vorherigen freigegebenen Funktionen |

Die sichtbaren Verbesserungen in Etappen 8 und 9 sowie die API-Erweiterungen in Etappen 10 und 11 sind unabhängig vom großen Umbau des Fahrzeugmodells lieferbar. Das neue Fahrzeugmodell wird zunächst mit jeweils einem berechtigten Benutzer eingeführt. Erst wenn die Isolation an allen Lese- und Schreibwegen nachgewiesen ist, werden neue Freigaben aktiviert. Die EEA-Machbarkeitsprüfung kann in Etappe 8 unabhängig von diesen Umsetzungen erfolgen. Falls die Quelle technisch ungeeignet ist, werden nur die davon abhängige Etappe 17 und ihre Abnahme zurückgestellt, bis die Anbieterwahl geklärt ist.

### Etappe 8 – Ausgangsprüfung und Dashboard-Kennzeichen

1. Arbeitsstand, SDK/Bun, PostgreSQL-Testumgebung, Test-Keycloak und aktuelle Build-/Testbefehle prüfen. Die abgenommene Version 1.0 als Upgrade-Ausgangsstand festhalten. Vorhandene Fehler oder Umgebungshindernisse im Progress dokumentieren.
2. Dashboard-Historienantwort um eine fachlich abgeleitete Kennzeichenangabe ergänzen. Die bestehende aktuelle Hauptkennzeichenlogik der Garage und die historischen Beobachtungs- und Zuordnungsregeln wiederverwenden. Anzeige in der SPA lokalisieren und bei fehlender Angabe sinnvoll weglassen. Die Auswahl erfolgt serverseitig anhand des relevanten Datums und der vorhandenen Genauigkeit.
3. EEA-Machbarkeitsprüfung nach [CATALOG-SYNC.md](CATALOG-SYNC.md#geplante-technische-varianten-aus-eea-daten). Mit einer begrenzten Abfrage gegen einen finalen versionierten Datensatz prüfen, ob sich technische Varianten mit verfügbaren eindeutigen Feldern effizient beziehen lassen. Abfrage, Paging, Umfang, Laufzeit, Feldbedeutung, Herkunft und Lizenz belegen. Keine Rohdatenbestände in Git oder die lokale Produktivdatenbank übernehmen. Bei negativem Befund den Betreiber zur Anbieterentscheidung befragen.

Abnahme mit mehreren Kennzeichen, Kennzeichenwechseln, mehrtägigen und ungenau datierten Fahrten, priorisiertem Hauptkennzeichen, belegter Beobachtung, fehlender Zuordnung und fremdem Benutzerkonto. API-, PostgreSQL-Integrations- und Frontendtests für den normalen Dashboard-Pfad. EEA-Prüfbericht separat von der Dashboard-Abnahme dokumentieren.

Beispiel-Commits `feat: show contextual plates on dashboard`, `chore: document EEA source feasibility`.

### Etappe 9 – CarTrack-Logo und iPhone-Web-App

1. Eigenständige moderne Bildmarke in Blau und Anthrazit gestalten. Den Entwurf in heller/dunkler Oberfläche und in kleinen Größen prüfen und die erforderlichen Varianten für Schriftzug, Bildmarke, Favicon, Manifest und Apple-Touch-Icon daraus ableiten. Herkunft und gegebenenfalls Lizenz dokumentieren.
2. Logo in angemeldete und unangemeldete Oberfläche integrieren. Das App-Manifest mit `standalone`, Namen, Startpfad, Scope und Icon-Größen in den vorhandenen Bun-Produktionsbuild einbinden. Statische Dateien über den bestehenden ASP.NET-Core-Host ausliefern.
3. Mobile Navigation, Kopfzeile, Menü, Dialoge und Formulare an iOS-Safe-Areas und die Bildschirmtastatur anpassen. Installationsanleitung für „Zum Home-Bildschirm“ ergänzen. Persönliche Daten weiterhin ausschließlich flüchtig im Browser halten.

Abnahme mit Typecheck, Bun-Tests, Produktionsbuild und Abruf der ausgelieferten Manifest-/Icon-Dateien. Prüfung der Navigation in mobilen Viewports sowie auf iPhone-Safari einschließlich tatsächlicher Installation und erneuten Starts vom Homescreen, Anmeldung, Abmeldung, Kontowechsel, Light-/Dark-Design und Verbindungsfehler. Falls ein echtes iPhone nicht verfügbar ist, die Geräteabnahme ausdrücklich als offen dokumentieren; ein Chromium-Viewport belegt die iOS-Installation nicht.

Beispiel-Commits `feat: add CarTrack brand assets`, `feat: support home screen web app`, `fix: respect iOS safe areas`.

### Etappe 10 – Persönliche API-Schlüssel

1. Schema und Persistenz für benannte Schlüssel, lokalen Benutzerbezug, Prüfwert, optionale Ablaufzeit und Widerruf in den gemeinsamen DbContext aufnehmen. Kryptografisch erzeugten Schlüsselwert nur bei Anlegen ausgeben. Migration, Ablauf mit kontrollierter Uhr und Verhalten bei paralleler Verwaltung prüfen.
2. Eine klar bestimmte Bearer-Authentifizierung für persönliche API-Routen ergänzen. Die persönliche Benutzer-ID aus der verifizierten Identität statt ausschließlich aus `CarTrackCookieEvents.SessionAccessKey` beziehen. Bestehende Cookie-/OIDC-Abläufe, Sitzungserneuerung und `ExpectedAccountMiddleware` erhalten. Ein ausdrücklich gesendeter ungültiger Bearer-Schlüssel darf nicht auf ein vorhandenes Sitzungscookie zurückfallen. Der CSRF-Schutz bleibt für Cookie-Mutationen erforderlich und entfällt nur für eine tatsächlich erfolgreich ausgewählte Schlüssel-Authentifizierung. Admin-, Schlüsselverwaltungs- und Browser-Anmelderouten bleiben unabhängig von der Autorisierung gewöhnlicher persönlicher API-Routen abgesichert.
3. Schlüsselverwaltung in der SPA einbauen: Liste, Name, optionales Ablaufdatum, einmalige Schlüsselanzeige und einzelner Widerruf. Die bestehenden persönlichen API-Routen inventarisieren und prüfen, dass Schlüssel dieselben fachlichen Berechtigungen erhalten. Spätere Etappen erweitern dieselbe gemeinsame Autorisierung um Freigaben.

Abnahme gegen echtes PostgreSQL und den realen Test-Keycloak. Zwei Benutzer und Administratorkonto mit Cookie, gültigen, falschen, abgelaufenen und widerrufenen Schlüsseln prüfen. Unabhängigkeit von Browser-Logout, Keycloak-Rollenentzug, Kontosperrung und Keycloak-Ausfall gemäß bestätigter Entscheidung verifizieren. Gemischte Cookie-/Bearer-Anfragen, CSRF, Schlüsselverwaltung, fremde Direkt-IDs, Fehlerantworten sowie redigierte Logs/Telemetry prüfen. Das Wiederherstellungsverhalten von Schlüsseln nach DB-Backup vor der Betriebsfreigabe klären.

Beispiel-Commits `feat: persist personal API keys`, `feat: authenticate personal bearer keys`, `feat: add API key settings`.

### Etappe 11 – OpenAPI und Scalar

1. Kompatible, stabile Versionen von `Microsoft.AspNetCore.OpenApi` und `Scalar.AspNetCore` sowie Lizenzlieferumfang prüfen und im bestehenden Package Management mit Lockfiles festlegen. JSON-Spezifikation und Scalar-Routen explizit ohne Anmeldepflicht anlegen, einschließlich der Produktionsumgebung. Die vorhandene Fallback-Policy, statische Auslieferung und Fehlerpfade für unbekannte API-/Dokumentationsrouten berücksichtigen. Keine externen Assets, KI- oder sonstigen Dienste der Referenz aktivieren.
2. Tatsächliche Minimal-API-Verträge dokumentieren. Endpunkte mit bislang untypisierten `IResult`-Antworten gezielt um erforderliche Metadaten ergänzen. Request-/Response-Schemas, Einheiten, historische Datumsgenauigkeit, Pagination, Fehlercodes, ETag/`If-Match`, Berechtigungen, Bearer-Schlüssel und Cookie/CSRF-Anforderungen abbilden. Beispielwerte ausschließlich fiktiv halten. Scalar darf eingegebene Schlüssel nicht dauerhaft speichern.
3. Dokumentationsrouten und Nutzung mit API-Schlüssel in der README ergänzen. Die Spezifikation ab dieser Etappe bei jedem neuen oder geänderten Endpunkt konsistent aktualisieren.

Abnahme in einem Produktionshost mit anonymem Browser gegen OpenAPI-JSON und Scalar einschließlich lokaler Ressourcen. Interaktiver, tatsächlich ausgeführter persönlicher API-Aufruf über einen Testschlüssel. Ungültige, fremde und administrative Aufrufe bleiben gesperrt. Dokumentierte Routen, Sicherheitsschemata, erforderliche Header und exemplarische Antwortschemata mit dem tatsächlichen API-Vertrag vergleichen; später ZIP-/Bild-Antworten ergänzen.

Beispiel-Commits `feat: expose OpenAPI and Scalar in production`, `feat: document personal API contracts`.

### Etappe 12 – Gemeinsames Fahrzeugmodell und sichere Migration

Dies ist der zentrale strukturelle Umbau. Die aktuelle Datenbank bindet Fahrzeuge und Kindobjekte über `UserId` und zusammengesetzte Fremdschlüssel an ein Konto. `PostgresVehicleHistoryLock`, die Suche, Statistik sowie Recycle-/Purge-Operationen verwenden dieselbe private Fahrzeugidentität. Eine Lockerung einer einzelnen Abfrage reicht für Freigaben nicht aus.

1. Datenmodell und Zugriffsprüfungen für den gemeinsamen physischen Fahrzeugdatensatz, die persönlichen Fahrzeugreferenzen, aktive Besitzmitgliedschaften und historische Profilstände fachlich abstimmen. Empfohlen wird, die vorhandenen persönlichen Fahrzeug-IDs als stabile Referenzen zu erhalten und einen gemeinsam referenzierbaren Fahrzeugdatensatz zu ergänzen. Dadurch bleiben öffentliche Modellreferenzen und persönliche Historieneinträge verknüpft. Die genaue Darstellung gemeinsamer Kennzeichen, Bilder, Messwerte, persönlichen Felder und historischen Stände vor der Migration validieren.
2. Additive Migration und Rückfüllung der vorhandenen Daten. Jeder bestehende Fahrzeugeintrag behält zunächst allein den bisherigen Benutzer als berechtigte Person. Fahrzeuge mit ausschließlich Fahrereignissen erhalten keine neue Besitzperiode. Gleichartige oder identische FINs verschiedener Benutzer werden nicht zusammengeführt. Private Notizen, Spitzname, Besitzstatus, Datumspräzision, Kind-IDs, Versionskennungen, gelöschte Datensätze, Löschgruppen und Bildattributionen bleiben fachlich erhalten. Backfill und Constraints separat prüfen; ein fehlerhafter oder konkurrierender Start darf keine teilweise Migration veröffentlichen.
3. Die Stores und Autorisierungsprüfung schrittweise auf das neue Modell umstellen. Alle direkten und indirekten Zugriffswege berücksichtigen: Fahrzeugprofil, technische Daten, Kennzeichen und Lookup, Bilder einschließlich Binärdaten, Fahrten/Zeiträume, Messwerte, Garage, Timeline, Suche, Statistik, Papierkorb, Wiederherstellung und Purge. Die physische Fahrzeugreferenz bestimmt gemeinsame Transaktionssperren, persönliche Regeln behalten den Benutzerbezug. Die API-Verträge und fachlichen Regeln für bestehende private Fahrzeuge bleiben nutzbar.
4. Vor Einführung der Freigabeendpunkte vollständigen Regressions-Checkpoint durchführen. Alle bisherigen privaten und gelöschten Fahrzeuge funktionieren nach Migration mit derselben persönlichen Identität, Cookie und API-Schlüssel. Kein Zugriff auf fremde Fahrzeuge durch die vorbereitenden Modelländerungen.

Real-PostgreSQL-Abnahme aus dem letzten MVP-Migrationsstand `AddVehicleImages` mit mindestens zwei privaten Konten, identischen FINs in unterschiedlichen Konten, mehreren Besitz- und Fahrtperioden, teilbekannten Datumsangaben, Kennzeichenwechseln, Bildern, technischen Angaben und nichttrivialen Papierkorbgruppen. Altes und neues logisches Abfrageergebnis, persönliche Statistik, Versionen, Bilddaten und Wiederherstellung vergleichen. Neues Schema, tatsächliche Migration, mehrfacher und paralleler Start, Fehler/Abbruch, stabile Sperren und Datenbank-Constraints prüfen. Dieser Checkpoint ist Voraussetzung für Etappen 13–16.

Beispiel-Commits `refactor: introduce shared vehicle profile model`, `feat: migrate existing vehicle records`, `refactor: preserve vehicle access across repositories`, `fix: preserve recycle and history invariants`.

### Etappe 13 – Gemeinsame Kilometerstandshistorie und API

1. Fahrzeugbezogene Messwertreihe mit persönlichem Bezug zu den bestehenden Besitzzeiträumen einführen. Alte Ablesungen, Übernahme-/Abgabewerte, Datumsgenauigkeit und ursprüngliche Zuordnung erhalten. Die gemeinsame Fahrzeuglaufleistung und persönliche Fahrstrecke getrennt berechnen. Bestehende Besitzzeitraum-Endpunkte weiterhin bedienen.
2. Einfachen GET- und Schreibendpunkt für den letzten bestimmbaren Fahrzeugkilometerstand ergänzen. Empfohlener API-Vertrag ist ein neuer datierter Messwert pro Operation, mit eindeutigem Wiederholungsmerkmal pro Benutzer und Fahrzeug. Gültige bestehende Warnungen bei rückläufigen oder uneindeutigen Werten erhalten. Fehlende Messwerte als unbekannt darstellen. Zeit- und Rückdatierungsregeln gemäß den unten genannten offenen Details festlegen.
3. Fahrzeugdetail und Historie auf die gemeinsame Messwertreihe beziehen. Den Endpunkt einschließlich möglicher Fehler in OpenAPI/Scalar dokumentieren und mit einem Testschlüssel ausprobieren.

Abnahme der ursprünglichen Besitz-/Distanzstatistik nach Migration, fehlender Messwerte, mehrfacher Messungen am gleichen Tag, rückläufiger Werte, zweier gleichzeitig schreibender Benutzer, wiederholter Anfragen, Konflikte und fremder IDs gegen PostgreSQL. Die gleiche Fahrzeugmessung darf persönliche Fahrstatistiken nicht doppelt zählen. Gemeinsame Verwendung durch mehrere aktive Besitzer wird zusätzlich in Etappe 14 geprüft.

Beispiel-Commits `feat: introduce vehicle odometer history`, `feat: expose vehicle odometer API`.

### Etappe 14 – Gemeinsamer Besitz und Einladungen

1. Eindeutige lokale Benutzerauswahl mit aktualisiertem Anzeigenamen und Benutzernamen für bereits in CarTrack bekannte Konten. Suche enthält nur die für die Auswahl erforderlichen Angaben. Einladung mit Empfänger-ID, Fahrzeugreferenz, Status und ausdrücklicher Annahme oder Ablehnung persistieren. Doppelte und konkurrierende Annahmen erzeugen höchstens eine aktive Mitgliedschaft und einen zugehörigen Besitzzeitraum.
2. Gemeinsamen Profilzugriff für angenommene Besitzer aktivieren. Technische Daten, FIN, Kennzeichenzuordnungen, Galerie, Hauptbild und Kilometerstand werden von beiden Benutzern gepflegt. Persönlicher Besitzzeitraum, Spitzname, Notizen und Statistiken bleiben individuell. Das Fahrzeugdetail zeigt gemeinsame Fahrten mit Fahrerzuordnung. Eindeutige VIN-/Kennzeichenkonflikte mit vorhandenen persönlichen Datensätzen nach bestätigter Entscheidung behandeln.
3. Ende des eigenen Besitzes einschließlich geplanter Enddaten, atomarer Beendigung der Berechtigung und unveränderlichem historischem Fahrzeugstand implementieren. Der verbleibende Besitzer darf weiter bearbeiten. Lösch-, Wiederherstellungs- und Purge-Regeln für gemeinsame Ressourcen und persönliche Historien vollständig umsetzen; Fremdhistorien und historische Bildreferenzen dürfen durch Löschung nicht entfernt werden.
4. SPA für gemeinsames Fahrzeug, Benutzersuche, Einladungsbereich, Aktionen, Besitzerliste und Beenden des eigenen Besitzes integrieren. API-Spezifikation erweitern.

Abnahme mit mindestens zwei aktiven Besitzern, Einladungsadressat, ausgeschiedenem Besitzer und unbeteiligtem Administrator. Alle betroffenen API-Routen, direkte IDs, Binärbilder, Suche, Fahrzeugdetail, persönliche Statistiken, Recycle und Purge mit Cookie und API-Schlüssel prüfen. Einladung wiederholt und parallel annehmen/ablehnen, widerrufen oder beenden während einer Bearbeitung, konkurrierende Änderungen mit ETag, zuletzt verbleibender Besitzer sowie unveränderlicher historischer Stand. Reale PostgreSQL-Tests und Chromium-E2E decken den vollständigen Ablauf ab. Die Freigabeendpunkte erst in einem validierten, insgesamt abgesicherten Slice aktivieren.

Beispiel-Commits `feat: add user search and ownership invitations`, `feat: implement shared vehicle ownership`, `feat: retain former ownership snapshots`, `feat: add shared ownership interface`.

### Etappe 15 – Einzelne Fahrt teilen

1. Vorhandene Einladungsstruktur für eine einzelne Fahrt wiederverwenden. Als Fahrer vorgeschlagene Benutzer sehen nur die zur Bestätigung bestimmten Felder und den belegbaren Fahrzeugstand zum Fahrtzeitpunkt. Rückwirkende Fahrten ohne belegten Stand nach bestätigter Regel behandeln.
2. Annahme transaktional umsetzen, sodass die Fahrt genau eine fachliche Identität und einen persönlichen Fahrer erhält. Nur der bestätigte Fahrer besitzt Bearbeitungsrechte. Der Einladende und rechtmäßig berechtigte Mitbesitzer sehen die Fahrt mit Fahrerzuordnung im Fahrzeugdetail. Der Fahrer erhält einen historischen Fahrzeugstand ohne laufende Rechte am ursprünglichen Profil. Historisch ausgewählte Bilder einschließlich Attribution müssen auch bei späterer Änderung oder Löschung der Originalzuordnung nutzbar bleiben.
3. Benutzersuche und gemeinsamer Einladungsbereich um den Fahrteinladungsablauf ergänzen. Anzeige in persönlicher Historie, Fahrzeugdetail und Statistik mit korrekter Zuordnung. API-Spezifikation aktualisieren.

Abnahme einer angenommenen, abgelehnten und wiederholt angenommenen Einladung sowie eines mitbesitzenden Fahrers und eines Fahrers ohne Besitz. Nur die Fahrerstatistik berücksichtigt das bestätigte Ereignis. Bearbeitung durch den Einladenden wird nach Annahme verweigert. Fremde Detail-, Bild-, Lookup- und Exportzugriffe bleiben gesperrt. Änderungen oder Löschung der Originaldaten lassen die persönliche Historie des Fahrers einschließlich historischem Profilstand intakt.

Beispiel-Commits `feat: add single drive invitations`, `feat: preserve drive snapshots and driver statistics`, `feat: add drive sharing interface`.

### Etappe 16 – Portabler Fahrzeugprofilimport und -export

1. Versioniertes Profilformat als ZIP mit JSON-Manifest und Bilddateien spezifizieren. Erforderliche Fahrzeugdaten, optionale FIN/Kennzeichen, Katalogidentität und Fallback-Namen, Bildattributionen und unterstützte Versionen definieren. Keine persönlichen Notizen, Spitznamen, Historie, Quell-Benutzer-IDs oder Freigabedaten aufnehmen.
2. Autorisierten Export für den jeweiligen Benutzer und alle aktiven Mitbesitzer implementieren. Import validiert Format, Anzahl/Größe der Dateien, Bilddaten, fachliche Werte und Konflikte vollständig und legt atomar ein neues Fahrzeug an. Lokale Katalogreferenzen anhand belegbarer Identität auflösen oder gespeicherte Profildaten für manuelle Zuordnung verwenden. Unbekannte oder nicht unterstützte Formate mit verständlichem Fehler ablehnen.
3. Exportoptionen im Fahrzeugdetail und Importdialog in der Fahrzeugübersicht ergänzen. OpenAPI um ZIP-/Dateiantworten, Request-Formate und Fehler ergänzen.

Abnahme über zwei getrennte PostgreSQL-Datenbanken/Instanzen mit unterschiedlichen internen IDs und optional fehlendem Katalogbezug. Technische Angaben, Bildbytes, Hauptbild und Lizenzdaten vergleichen. Kombinationen der FIN-/Kennzeichenoptionen prüfen. Duplikatkonflikte, konkurrierende Imports, beschädigte und übergroße Archive, ungültige Archiveinträge und Abbruch testen. Keine teilweise Importdaten, ungewollte private Inhalte oder fremde Zugriffe.

Beispiel-Commits `feat: export portable vehicle profiles`, `feat: import portable vehicle profiles`, `feat: add vehicle exchange interface`.

### Etappe 17 – EEA-Variantenkatalog und technische Übernahme

Voraussetzung ist die erfolgreiche Machbarkeitsprüfung in Etappe 8 und ein dokumentiertes finales Referenzdataset. Bei einem negativen Ergebnis bleibt diese Etappe bis zur neuen Anbieterentscheidung offen.

1. Separate Provideridentität innerhalb des vorhandenen Katalogmoduls mit effizienter Variantenbeschaffung, verifizierter Feldzuordnung, Quellenattribution und versioniertem Zustand. Nur öffentliche technische Felder importieren. Staging, Sperren, transaktionaler Delta-Abgleich und Erhalt des letzten fehlerfreien Stands orientieren sich an der vorhandenen Importorchestrierung. MeterApp-Referenzen und persönliche Fahrzeugdaten bleiben erhalten. Keine Umdeutung des Zulassungsjahrs zum Modelljahr und keine Zuordnung anhand ungesicherter Modellnamensähnlichkeit.
2. Lokale Suche nach belegten Varianten mit Herkunft und Gültigkeitsbedingungen bereitstellen. Bereits vorhandene technische Eingaben bleiben bis zur ausdrücklichen feldweisen Entscheidung erhalten. Auswahl in Erfassung und Fahrzeugdetail integrieren, gemeinsame Fahrzeugprofile nach den normalen Bearbeitungsrechten aktualisieren. Unbekannte Daten bleiben leer.
3. Importstatus, Fehlermeldungen, Attribution, README und API-Dokumentation ergänzen. Betrieb der Anwendung auch bei nicht erreichbarer EEA und noch fehlendem Variantenkatalog sicherstellen.

Abnahme mit kontrollierter realer Referenzversion sowie kleinen fiktiven Fixtures: Erstimport, unveränderter und geänderter Stand, Entfall, Fehler mitten im Merge, Parallelität, Provider-/MeterApp-Unabhängigkeit, Suchergebnis, eindeutige und mehrdeutige Zuordnung, Einheiten und Konfliktanzeige je Feld. Gemessene Paketgröße, Zeilenzahl und Laufzeit dokumentieren. Keine privaten FINs/Kennzeichen in ausgehenden Abrufen, keine Rohzulassungs- oder Finanzdaten im Katalog.

Beispiel-Commits `feat: add EEA technical variant import`, `feat: query technical catalog variants`, `feat: apply selected vehicle specifications`.

### Etappe 18 – Gemeinsame Abnahme und Betrieb

1. Vollständigen Release-Build und alle relevanten Unit-, PostgreSQL-, API-/Keycloak-, Bun- und Chromium-Tests ausführen. In produktionsnahen getrennten Datenbanken einen Upgrade-Lauf von Version 1.0 und eine Neuinstallation prüfen. Kombination aller neuen Freigabearten und API-Schlüssel mit direktem Zugriff, UI, Suche, Statistik, Export, End-of-Ownership und Papierkorb testen.
2. Einzelnes Produktionsimage für Linux AMD64 und ARM64 bauen und prüfen. Alle drei Compose-Varianten einschließlich Startmigration, Provider-Ausfällen, Health, Sicherung und Wiederherstellung mit API-Schlüsseln und historischen Fahrzeugständen gemäß bestätigter Betriebsregel überprüfen. Öffentliche OpenAPI-/Scalar-Routen, lokale Assets, vollständige API-Metadaten, Manifest und Icons im gebauten Produktionsimage testen. Reale iPhone-Abnahme aus Etappe 9 abschließen, wenn noch offen.
3. README, Architektur- und Datenmodelldokumentation, Lizenzhinweise, API- und Betriebsanleitung sowie Fortschritt an das implementierte Verhalten anpassen. Jeder offene oder nicht verifizierte Abnahmepunkt bleibt ausdrücklich offen. Versionierung und Veröffentlichung erst nach gesonderter Nutzerfreigabe.

Beispiel-Commits `fix: address post-release integration regressions`, `chore: document verified post-release acceptance`.

### Vor den betroffenen Etappen zu klärende Detailentscheidungen

Diese Fragen ändern die Etappenreihenfolge nicht. Sie sind bei der Planung aufgefallen und die angegebenen Lösungen sind Empfehlungen, noch keine bestätigten Entscheidungen. Vor Implementierung des jeweils betroffenen Verhaltens mit dem Betreiber klären. Unabhängige Slices können vorher begonnen werden, wenn die Umsetzung beauftragt ist.

| Frage | Betroffene Etappe | Empfehlung und Grund |
|---|---|---|
| Rücksicherung eines Datenbankbackups mit inzwischen widerrufenen API-Schlüsseln | 10, 18 | Beim Restore eine definierte Schlüsselinvalidierung durchführen und neue Schlüssel persönlich ausstellen lassen, damit ein alter Backupstand keinen widerrufenen Zugang reaktiviert. Das muss mit der bestätigten alleinigen Schlüsselverwaltung durch Benutzer vereinbart werden. |
| API-Messwertzeit und Rückdatierung | 13 | Neue Messungen mit bestimmbarer Ablesezeit erfassen, standardmäßig jetzt; bekannte Messzeiten gegebenenfalls explizit angeben. Historische Datumspräzision und uneindeutige Reihenfolge erhalten. Vorab festlegen, ob der neue Endpunkt rückdatierte Messungen annehmen darf. |
| Einladung bei bereits vorhandenem privaten Fahrzeug mit gleicher FIN oder widersprüchlicher Kennzeichenzuordnung | 14, 15 | Einladung bei einem eindeutigen Konflikt mit Hinweis offen lassen beziehungsweise Annahme ablehnen. Bestehende Fahrzeuge und persönliche Historien erhalten. Eine mögliche ausdrückliche Zuordnung zweier bestehender Einträge wäre zusätzlicher fachlicher Umfang und bedarf einer Entscheidung. |
| Historischer Fahrzeugstand bei rückwirkender Fahrt oder Abgabe ohne vorhandenen Profilstand | 12, 14, 15 | Belegte zeitliche Profilstände verwenden. Wo ein historischer Wert fehlt, dem Benutzer eine bewusste Bestätigung der damals bekannten Angaben ermöglichen und übrige Felder unbekannt lassen. Ein aktueller Änderungszeitpunkt darf nicht als Nachweis eines früheren Fahrzeugzustands dienen. |
| Löschen und Wiederherstellen gemeinsamer Ressourcen bei mehreren aktiven Besitzern | 12, 14, 15 | Gemeinsame Kennzeichen, Bilder und Messwerte unter gleichberechtigten Bearbeitungsrechten in einen nur für aktuell berechtigte Besitzer sichtbaren Papierkorb überführen. Persönliche Fahrten bleiben bei ihrem Fahrer. Historische Stände und fremde persönliche Historien müssen außerhalb des Purge-Cascades erhalten bleiben. |
| Sichtbarkeit von Fahrtnotizen | 14, 15 | Persönliche Fahrtnotizen beim Fahrer belassen. In der gemeinsamen Chronik nur die freigegebenen fachlichen Fahrtdaten mit Fahrerzuordnung anzeigen. Falls Fahrtnotizen ausdrücklich gemeinsam sichtbar sein sollen, dies als zusätzliche Regel bestätigen. |
| Einzelne Fahrt für einen anderen Fahrer erstellen oder eine eigene bestehende Fahrt nachträglich zuordnen | 15 | Eine neu für einen anderen Fahrer erfasste, noch nicht angenommene Fahrt in keiner persönlichen Fahrstatistik zählen. Prüfen, ob die nachträgliche Übertragung bereits erfasster eigener Fahrten Teil des Umfangs sein soll. Falls ja, die bisherige Zuordnung bis zur Annahme erhalten und danach genau einmal übertragen. Bei einer späteren Datumskorrektur die Konsequenz für den historischen Fahrzeugstand festlegen. |

Für Etappe 17 bleibt zusätzlich das Ergebnis der EEA-Machbarkeitsprüfung offen; die bereits gewählte Quelle muss anhand der realen Daten belegt werden. Technische Routineentscheidungen innerhalb der bestätigten Regeln werden wie bisher nachvollziehbar dokumentiert. Bei einer Abweichung vom genehmigten Produktumfang wird der betroffene Teil zur Klärung angehalten.

### Checkpoints und Abnahmematrix

- Je Etappe kleine zusammenhängende Commits mit zuvor erfolgreichen relevanten Tests, aktualisierter Dokumentation, Diff-/Secret-Prüfung und festgehaltenen Ergebnissen. Datenbankmigration und nachgelagerte Funktionen gesondert checkpointen, soweit der Zwischenstand konsistent und voll funktionsfähig ist. Vor größeren strukturellen Änderungen einen validierten lokalen Commit sicherstellen.
- Konten-/Berechtigungsmatrix für neue Freigaben: A und B mit aktivem gemeinsamem Besitz, C mit beendetem Besitz und historischem Stand, D als bestätigter einzelner Fahrer, E als unbeteiligter Nutzer mit Adminrolle, F mit offener oder abgelehnter Einladung. Jede fachlich relevante Operation einschließlich Direkt-ID-Zugriff über Cookie und persönlichen Schlüssel prüfen. E erhält keinen Zugriff auf die Fahrzeugdaten anderer Personen; C und D erhalten keinen laufenden Zugriff auf das gemeinsame Profil; F hat nur die zur Entscheidung vorgesehenen Daten. Diese Rechte in Suche, Fahrzeugdetail, Bilder, Timeline, Statistik, Export und Papierkorb konsistent anwenden.
- Datenmigrationen, Sperren, Constraints, konkurrierende Anfragen, Historienerhalt, Import-Rollback und Purge gegen echtes PostgreSQL prüfen. Benutzer-, Keycloak- und API-Schlüsselverhalten mit den bestehenden isolierten Authentifizierungstests abdecken.
- Alle neuen Routen ab Etappe 11 in OpenAPI/Scalar nachführen und API-Vertrag sowie Berechtigungen überprüfen. Alle neuen UI-Funktionen in Deutsch und Englisch auf Desktop und Smartphone prüfen. Reale iPhone-Installation und produktiver Containerbetrieb als eigene Abnahmepunkte dokumentieren.
- Ergebnisse der Tests, Builds, nicht verfügbaren Geräte oder externen Dienste sowie freigegebene Commits in `PROGRESS.md` dokumentieren. Etappe 18 endet mit dem nachvollziehbaren Nachweis der Abnahmekriterien aus [POST-MVP.md](POST-MVP.md#abnahmekriterien). Ein nicht geprüfter Teil bleibt offen.
