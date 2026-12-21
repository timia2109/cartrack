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

Die [fachliche Spezifikation nach dem MVP](POST-MVP.md) mit technischem Entwurf und Abnahmekriterien ist seit dem 21.12.2026 bestätigt. Die Umsetzung in Etappen ist noch zu planen. Für die zusätzliche EEA-Katalogquelle ist zunächst die dokumentierte Machbarkeitsprüfung erforderlich. Die anderen Erweiterungen können unabhängig von dieser Prüfung geplant werden.
