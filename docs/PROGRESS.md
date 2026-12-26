# Projektstand

## 17.12.2026 — Initiale Spezifikation
- Dokumentations-Starterpaket erstellt, keine App implementiert, keine Git-Commits ausgeführt, kein GitHub-Repository angelegt oder verändert, keine Images gebaut.
- Nächster Schritt: Etappe 0, vorhandenes Repo und Werkzeuge prüfen, unmittelbar relevante offene Fragen klären.

## 17.12.2026 — Etappe 0, Start und lokale Vorschau
- Repository auf main mit Initialcommit vorhanden. Startmigration im Host und lokale Test-Compose-Vorschau mit vorhandenem Keycloak festgelegt. Nur Spezifikation, noch keine ausführbare Compose-Datei.
- Git-Status, Dokumentenkonsistenz und `git diff --check` geprüft. Laufzeittests erst mit Anwendung möglich.
- Nächster Schritt vor Umsetzung: PostgreSQL-Version, Berechtigungen und Schutz bei parallelen Starts klären.
- Commit: `chore: specify startup migrations and local Compose preview`

## 17.12.2026 — Etappe 0, Backend-Version
- .NET 10 LTS bestätigt. Konkrete SDK- und Paketversionen beim Scaffold prüfen. Nächste Frage zur Projektstruktur.
- Spezifikation auf widersprüchliche Versionsangaben geprüft. `git diff --check` ohne Befund.
- Commit: `chore: confirm .NET 10 LTS for the backend`

## 17.12.2026 — Etappe 0, Projektstruktur
- Projektaufteilung in CarTrack.slnx bestätigt. API-Stil und Zuordnung der Schnittstelle für die Katalogpersistenz bleiben offen.
- Dokumentenverweise und `git diff --check` geprüft. Keine Projekte angelegt.
- Commit: `chore: confirm CarTrack project structure`

## 17.12.2026 — Etappe 0, API-Struktur
- Minimal APIs und fachliche Route Groups bestätigt. Routen bleiben Entwurf. Nächste Frage zum .NET-Testframework.
- Spezifikation auf widersprüchliche API-Vorgaben geprüft, `git diff --check` ohne Befund.
- Commit: `chore: specify minimal APIs with feature-based route groups`

## 17.12.2026 — Etappe 0, Backend-Tests
- Drei xUnit-Projekte und getrennte PostgreSQL-Testcontainer festgelegt. NuGet-Verwaltung bleibt offen.
- Architektur und CI-Vorschlag abgeglichen, `git diff --check` ohne Befund. Nur Spezifikation, keine Testprojekte angelegt.
- Commit: `chore: specify backend testing with xUnit and isolated PostgreSQL containers`

## 17.12.2026 — Etappe 0, NuGet und Build
- Zentrale Paketverwaltung, Build-Regeln, Formatierung und Lockfiles bestätigt. Nächste Frage zu Frontend-Tests.
- CI-Entwurf und Architektur abgeglichen, `git diff --check` ohne Befund. Keine Build-Dateien angelegt.
- Commit: `chore: specify central NuGet management and build conventions`

## 17.12.2026 — Etappe 0, Frontend-Tests
- Unit-, Komponenten- und Browsertests festgelegt. UI-Sprache und Internationalisierung bleiben offen.
- Projektstruktur und Abnahmekriterien abgeglichen, `git diff --check` ohne Befund. Nur Spezifikation, keine Tests implementiert.
- Commit: `chore: specify frontend tests and Chromium coverage`

## 17.12.2026 — Etappe 0, Sprachen
- Zweisprachiges MVP, Internationalisierung und Dokumentationssprache bestätigt. Nächste Frage zum Keycloak-Anmeldemodell.
- MVP-Abnahme, Architektur und Plan abgeglichen, `git diff --check` ohne Befund. Keine Implementierung.
- Commit: `chore: specify German and English localization for the MVP`

## 17.12.2026 — Etappe 0, Keycloak-Anmeldung
- BFF mit Cookie-Sitzung bestätigt. Nächste Frage zur Zugangsberechtigung.
- Architektur, Konfiguration und Abnahmekriterien abgeglichen, `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify Keycloak sign-in with backend-managed cookie sessions`

## 17.12.2026 — Etappe 0, Zugangsberechtigung
- Client-Rolle `user` für CarTrack verbindlich. Lokale Benutzeranlage und Admin-Rolle bleiben offen.
- Architektur, MVP-Abnahme und Testplan abgeglichen, `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify required Keycloak user role for CarTrack access`

## 17.12.2026 — Etappe 0, lokale Benutzeranlage
- JIT-Provisioning und Benutzerfelder bestätigt. Admin-Rechte und Umgang mit laufenden Sitzungen bei Rollenentzug bleiben offen.
- Datenmodell, Architektur und Abnahmekriterien abgeglichen, `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify just-in-time user provisioning after role verification`

## 17.12.2026 — Etappe 0, Administration
- Admin-Bereich im MVP bestätigt. Sitzungsverhalten bei Rollenentzug bleibt offen.
- Rollenregeln, API, Import und Abnahmekriterien abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify MVP admin permissions and manual catalog imports`

## 17.12.2026 — Etappe 0, Sitzungsdauer
- Zeitlimits, Rollenentzug und Ausfallverhalten bestätigt. Prüfverfahren und Schlüsselspeicher bleiben offen.
- Konfigurationsvorschlag, Ausfallverhalten und Testplan abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify session limits and Keycloak revalidation`

## 17.12.2026 — Etappe 0, Schlüsselspeicher
- PostgreSQL als Speicher für den Data-Protection-Schlüsselring bestätigt. Verschlüsselung im Ruhezustand bleibt offen.
- Architektur, Datenmodell, Betrieb und Testplan abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify PostgreSQL storage for Data Protection keys`

## 17.12.2026 — Etappe 0, Schutz des Schlüsselrings
- Variante A bestätigt. Zugriff auf Schlüsselmaterial über Datenbanksicherungen dokumentiert. Keycloak-Konfiguration und Verfahren zur Rollenprüfung bleiben offen.
- Architektur und Betriebsdokumentation abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: document unencrypted Data Protection key storage`

## 17.12.2026 — Etappe 0, Keycloak-Konfiguration
- Umgebungsvariablen, Rollenstandards und Startvalidierung bestätigt. Verfahren zur erneuten Rollenprüfung bleibt offen.
- Konfigurationsvertrag, Zugangsregeln und Testplan abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify Keycloak configuration and role defaults`

## 17.12.2026 — Etappe 0, Token-Erneuerung
- Refresh-Token-Flow und Rotation bestätigt. Speicherort und Schlüsselverwaltung bleiben offen.
- Sitzungsregeln und Testplan abgeglichen. `git diff --check` ohne Befund. Prüfung mit echtem Keycloak steht bis zur Implementierung aus.
- Commit: `chore: specify server-side refresh token rotation and role revalidation`

## 17.12.2026 — Etappe 0, Sitzungsspeicher
- PostgreSQL-Sitzungen mit Data Protection bestätigt. Backup-Risiko dokumentiert. Nächste Frage zur PostgreSQL-Zielversion.
- Datenmodell, Sitzungsregeln, Betrieb und Testplan abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify PostgreSQL sessions and refresh token protection`

## 17.12.2026 — Etappe 0, PostgreSQL-Version
- PostgreSQL 16 für die vorhandene Instanz und isolierte Testumgebungen festgelegt. Extensions und Berechtigungen bleiben offen.
- Versionsvorgaben in Architektur und Betrieb abgeglichen. `git diff --check` ohne Befund. Keine Datenbankverbindung oder Laufzeittests in der Spezifikationsphase.
- Commit: `chore: target PostgreSQL 16 for deployment and testing`

## 17.12.2026 — Etappe 0, PostgreSQL ohne Extensions
- Erweiterungen ausgeschlossen. Die Absicherung konkurrierender Kennzeichenzuordnungen und das Suchverfahren bleiben offen.
- Architektur, Datenmodell, Betriebsanforderungen und Plan abgeglichen. `git diff --check` ohne Befund. Keine Datenbankänderungen.
- Commit: `chore: specify PostgreSQL 16 without extensions`

## 17.12.2026 — Etappe 0, Kennzeichenzeiträume
- Überschneidungsprüfung über API und EF Core festgelegt. Konkrete Transaktionsstrategie vor Umsetzung klären.
- Datenmodell und Abnahmekriterien abgeglichen. `git diff --check` ohne Befund. Parallelitätstest für Etappe 4 vorgesehen.
- Commit: `chore: specify API validation for overlapping plate assignments`

## 17.12.2026 — Etappe 0, Katalogsuche
- Lokale EF-Core-Suche und Verhalten der Live-Suche bestätigt. Nächste Frage zu Migrationsrechten.
- MVP-Abnahme, API-Entwurf und Testplan abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify local catalog search and result ordering`

## 17.12.2026 — Etappe 0, Datenbankberechtigungen
- Eine dedizierte Rolle für Migrationen und Betrieb bestätigt. Absicherung paralleler Starts bleibt offen.
- Betriebsanforderungen und Testplan abgeglichen. `git diff --check` ohne Befund. Keine Datenbankänderungen.
- Commit: `chore: specify a single PostgreSQL role for migrations and runtime`

## 17.12.2026 — Etappe 0, parallele Starts
- Gemeinsame Sperre für Migrationen und Importe sowie konfigurierbare Wartezeit bestätigt. Zusätzliches Compose-Beispiel für den Betrieb bleibt offen.
- Betriebsablauf, Importregeln und Testplan abgeglichen. `git diff --check` ohne Befund. Parallelstarttests folgen bei der Implementierung.
- Commit: `chore: specify advisory locking for startup migrations and catalog imports`

## 17.12.2026 — Etappe 0, PostgreSQL-Schema
- Einheitlich `public` festgelegt. Migrationsrechte und Abnahmekriterien angepasst. ID-Strategie bleibt offen.
- Schemaverweise geprüft, `git diff --check` ohne Befund. Keine Datenbankänderungen.
- Commit: `chore: specify the public schema for all CarTrack tables`

## 17.12.2026 — Etappe 0, fachliche IDs
- UUIDv7 bestätigt. Externe Referenzen und technische Framework-Schlüssel bleiben getrennt.
- Datenmodell und Katalogtests abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify application-generated UUIDv7 domain identifiers`

## 17.12.2026 — Etappe 0, Fahrzeugtypen
- Vollständiger Typimport und persönliche Suchfilter bestätigt. Vorauswahl bei fehlender Trennung von Pick-ups, Transportern und Lkw offen.
- MeterApp-Dokumentation und Spezifikation abgeglichen. `git diff --check` ohne Befund. Prüfung des konkreten Release-Archivs steht aus.
- Commit: `chore: specify vehicle type imports and personal search filters`

## 17.12.2026 — Etappe 0, Standardauswahl der Fahrzeugtypen
- Vier aktive und drei inaktive Typen festgelegt. Länderfilter bleiben offen.
- Standardauswahl und Abnahmekriterien abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: define default vehicle filters including motorcycles`

## 17.12.2026 — Etappe 0, weltweiter Katalog
- Länderfilter ausgeschlossen. Umgang mit Modellaliasen bleibt offen.
- Importregeln, Suche und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify worldwide catalog search without country filters`

## 17.12.2026 — Etappe 0, Aliase
- Alias-Import und Suche bestätigt. Das konkrete Release muss noch auf exportierte Zuordnungen geprüft werden.
- MeterApp-Dokumentation, Suchregeln und Testfälle abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify catalog alias imports and deduplicated search results`

## 17.12.2026 — Etappe 0, Generationen und Facelifts
- Optionale Auswahl, manuelle Ergänzung und Eingrenzung nach Baujahr bestätigt. Konkrete Exportfelder noch zu prüfen.
- Datenmodell, Import und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify optional vehicle generations and facelifts`

## 17.12.2026 — Etappe 0, Jahresangaben und Erstzulassung
- Optionale Jahresangaben, drei Genauigkeitsstufen der Erstzulassung und nicht blockierende Warnungen bestätigt. Datumsgenauigkeit für Fahrten und Zeiträume bleibt offen.
- Datenmodell und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify vehicle years and first registration precision`

## 17.12.2026 — Etappe 0, Katalogzeitplan
- Prüfintervall und Wiederholungen festgelegt. Schutzschwelle bei unerwarteten Entfällen bleibt offen.
- Zeitplan, Konfigurationsvorschlag und Testfälle abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify catalog check interval and retry schedule`

## 17.12.2026 — Etappe 0, Entfallgrenze
- Grenzwert und Vergleich je Gruppe bestätigt. HTTP-Zeitlimits bleiben offen.
- Importregeln, Konfiguration und Grenzfälle abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify catalog retirement thresholds by entity type`

## 17.12.2026 — Etappe 0, Importlimits
- Vier Zeitlimits und zwei Größenlimits bestätigt. Abgleich mit einem konkreten Release vor Implementierung steht aus.
- Konfigurationswerte und Abbruchtests abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify catalog import timeouts and size limits`

## 17.12.2026 — Etappe 0, Fahrzeugprofil
- Grunddaten und sieben technische Kategorien bestätigt. Einheiten und Genauigkeiten bleiben zu klären.
- Profilfelder, Datenmodell und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify optional vehicle profile fields for the MVP`

## 17.12.2026 — Etappe 0, Maßeinheiten
- Metrische Speicherwerte, Eingabealternativen und lokalisierte Anzeige bestätigt.
- Umrechnungsbeispiel rechnerisch geprüft, `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify metric vehicle units and display conversions`

## 17.12.2026 — Etappe 0, Antriebsangaben
- Vier optionale Kategorien mit Mehrfachauswahl für Energieträger bestätigt.
- Produktregeln und Datenmodell abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify optional powertrain details and multiple energy sources`

## 17.12.2026 — Etappe 0, FIN
- Normalisierung, historische Ausnahmen und Eindeutigkeit pro Benutzer bestätigt.
- Zeichensatz, Datenmodell und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify VIN validation and per-user uniqueness`

## 17.12.2026 — Etappe 0, internationale Kennzeichen
- Weltweite Erfassung und persönliche Ländervorauswahl bestätigt. Zeitgenauigkeit bleibt offen.
- Datenmodell, Katalogsuche und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify international license plates and personal country defaults`

## 17.12.2026 — Etappe 0, Kennzeichenzuordnungen
- Bestätigte und beobachtete Zuordnungen, Vorauswahl und nachträgliche Bestätigung festgelegt. Datumsgenauigkeit und Wechsel am selben Tag bleiben offen.
- Datenmodell, Suchverhalten und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: distinguish observed and confirmed plate assignments`

## 17.12.2026 — Etappe 0, historische Datumsangaben
- Drei Genauigkeitsstufen und Konfliktprüfung bei Präzisierung bestätigt. Endtag und Wechsel am selben Tag bleiben offen.
- Datenmodell und MVP-Beispiele abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify partial dates and historical overlap checks`

## 17.12.2026 — Etappe 0, Enddaten und Kennzeichenwechsel
- Inklusive Enddaten und bestätigten Wechsel am selben Tag festgelegt. Mehrere gleichzeitige Kennzeichen je Fahrzeug bleiben offen.
- Zeitregeln, Suchbeispiele und Parallelitätstest abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify inclusive end dates and same-day plate transfers`

## 17.12.2026 — Etappe 0, Hauptkennzeichen
- Mehrere parallele Kennzeichen und optionale Hauptauswahl bestätigt. Nutzungsarten bleiben offen.
- Datenmodell, Anzeige und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify multiple active plates and optional primary plate`

## 17.12.2026 — Etappe 0, Nutzungsarten
- Optionale Nutzungsarten, Besitzvorschlag und Historienfilter bestätigt. Besitztypen bleiben offen.
- Datenmodell, API-Entwurf und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify optional driving event usage types and history filtering`

## 17.12.2026 — Etappe 0, Besitztypen
- Neun optionale Besitztypen, Wechsel am selben Fahrzeug und Garagenfilter bestätigt. Unbekannter Besitzbeginn bleibt offen.
- Datenmodell, API-Entwurf und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify ownership types and garage filtering`

## 17.12.2026 — Etappe 0, unbekannte Datumsangaben
- Undatierte Einträge und expliziter Besitzstatus bestätigt. Zukünftige Daten bleiben offen.
- Garage, Historie und Datenmodell abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify undated history entries and explicit ownership status`

## 17.12.2026 — Etappe 0, zukünftige Angaben
- Zukunftsregeln und automatischer Garagenwechsel bestätigt. Stichtag bei ungenauem geplantem Ende bleibt offen.
- Besitzstatus, Datumsregeln und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify future date rules and automatic garage transitions`

## 17.12.2026 — Etappe 0, ungenaue Enddaten
- Automatische Statuswechsel nach Monats- oder Jahresende bestätigt. Mehrtagesfahrten bleiben offen.
- Kalenderbeispiele rechnerisch geprüft, `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify status transitions for partial end dates`

## 17.12.2026 — Etappe 0, mehrtägige Fahrereignisse
- Ein Ereignis pro Nutzungszeitraum mit Start- und Endkilometerstand bestätigt. Eingaberegeln und Distanzberechnung bleiben offen.
- MVP-Abnahme und Datenmodell abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify multi-day driving events and odometer readings`

## 17.12.2026 — Etappe 0, gefahrene Strecke
- Optionale Kilometerstände, automatische Berechnung und manuelle Distanz bestätigt. Angaben bei Besitzwechseln bleiben offen.
- Rechenbeispiele, Datenmodell und MVP-Abnahme geprüft. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify calculated and manual driving distances`

## 17.12.2026 — Etappe 0, Kilometerstandshistorie
- Optionale Ablesungen und Laufleistung je Besitzzeitraum bestätigt. Preise bei Besitzwechseln bleiben offen.
- Beispieldifferenzen rechnerisch geprüft, Datenmodell und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify odometer history and mileage per ownership period`

## 17.12.2026 — Etappe 0, Produktumfang
- Finanzielle Funktionen ausgeschlossen. Besitztypen bleiben unverändert. Umfang der Fahrzeugstatistiken bleibt offen.
- Produktgrenzen, Datenmodell und offene Fragen abgeglichen. `git diff --check` ohne Befund.
- Commit: `chore: exclude financial features from CarTrack`

## 17.12.2026 — Etappe 0, persönliche Statistiken
- Vollständige Statistikseite im MVP bestätigt. Jahreszuordnung bei unvollständigen Messreihen bleibt offen.
- Produktumfang, Datenmodell und Abnahmeplan abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: include personal vehicle statistics in the MVP`

## 17.12.2026 — Etappe 0, Jahresfahrleistung
- Zeitanteilige Schätzungen mit Kennzeichnung bestätigt. Umgang mit ungenau datierten Ablesungen bleibt offen.
- Jahresbeispiel anhand der Kalendertage nachgerechnet. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify labeled annual mileage estimates`

## 17.12.2026 — Etappe 0, ungenau datierte Kilometerstände
- Mittelpunktregel und Grenzen der Interpolation bestätigt. Löschregeln bleiben offen.
- Statistikregeln und MVP-Beispiele abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify mileage estimates for partially dated readings`

## 17.12.2026 — Etappe 0, Papierkorb
- Persönlichen Papierkorb und Aufbewahrungsfrist bestätigt. Konfliktregeln während der Frist bleiben offen.
- Produktregeln, Datenmodell, Konfiguration und Abnahmekriterien abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify personal trash and configurable retention`

## 17.12.2026 — Etappe 0, Wiederherstellung
- Wiederverwendung von FIN und Kennzeichen sowie atomare Wiederherstellung bestätigt. Manuelles Zusammenführen bleibt offen.
- Datenmodell und Konfliktfälle abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify conflict handling for atomic trash restores`

## 17.12.2026 — Etappe 0, doppelte Fahrzeuge
- Manuelle Zusammenführung vom MVP ausgeschlossen. Fahrzeugvorschläge und Wiederherstellung bleiben unverändert.
- Produktumfang und Entscheidungsprotokoll abgeglichen. `git diff --check` ohne Befund.
- Commit: `chore: exclude manual vehicle merging from the MVP`

## 17.12.2026 — Etappe 0, Fahrzeugbilder
- Gesamten Bildumfang ins MVP aufgenommen. Speicherort und Upload-Grenzen bleiben offen.
- Produktumfang, Architektur, Datenmodell und Abnahmeplan abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: include private galleries and Wikimedia image search in the MVP`

## 17.12.2026 — Etappe 0, Bildspeicher
- PostgreSQL als Bildspeicher bestätigt. Formate, Größenlimits und Umgang mit externen Bildern bleiben offen.
- Datenmodell, Backup und Löschregeln abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify PostgreSQL storage for vehicle images`

## 17.12.2026 — Etappe 0, private Bild-Uploads
- Formate, WebP-Verarbeitung und konfigurierbare Größenlimits bestätigt. Bibliothekswahl und HEIC-Nachweis stehen aus.
- Produktregeln, Konfiguration, Speicher und Abnahmekriterien abgeglichen. `git diff --check` ohne Befund. Keine Bildverarbeitung in der Spezifikationsphase.
- Commit: `chore: specify image upload limits and WebP processing`

## 17.12.2026 — Etappe 0, lokale Wikimedia-Bilder
- Dauerhafte Speicherung ausgewählter Bilder bestätigt. Konkrete Lizenzregeln bleiben offen.
- Speicherung, Kontentrennung und Ausfalltests abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify persistent storage for selected Wikimedia images`

## 17.12.2026 — Etappe 0, Datenexport
- Persönlichen Export zurückgestellt. Kontolöschung bleibt offen.
- MVP-Umfang und Backup-Regeln abgeglichen. `git diff --check` ohne Befund.
- Commit: `chore: defer personal data export beyond the MVP`

## 17.12.2026 — Etappe 0, Kontolöschung
- Kontolöschung zurückgestellt. Die beschlossenen Papierkorbregeln bleiben bestehen.
- MVP-Umfang und Datenmodell abgeglichen. `git diff --check` ohne Befund.
- Commit: `chore: defer account deletion beyond the MVP`

## 17.12.2026 — Etappe 0, Navigation
- Desktop- und Smartphone-Navigation bestätigt. Visuelle Gestaltung bleibt offen.
- Menüziele, Zugriffsregeln und Abnahmekriterien abgeglichen. `git diff --check` ohne Befund. Keine UI-Tests in der Spezifikationsphase.
- Commit: `chore: specify responsive navigation and quick entry`

## 17.12.2026 — Etappe 0, Gestaltung
- Gestaltung und persönliche Designwahl bestätigt. Routing und Verwaltung von API-Daten bleiben offen.
- Frontend, Benutzermodell und MVP-Abnahme abgeglichen. `git diff --check` ohne Befund. Keine UI-Tests in der Spezifikationsphase.
- Commit: `chore: specify visual design and per-user theme preferences`

## 17.12.2026 — Etappe 0, Frontend-Bibliotheken
- Routing, API-Datenverwaltung, Formulare, Validierung und Diagramme bestätigt. Kontowechsel als Abnahmekriterium ergänzt.
- Architektur und Entscheidungsprotokoll abgeglichen. `git diff --check` ohne Befund. Keine Pakete installiert oder UI-Tests ausgeführt.
- Commit: `chore: specify frontend libraries and session cache isolation`

## 17.12.2026 — Etappe 0, Logging und Monitoring
- JSON-Logging, Health-Endpunkte und optionale OpenTelemetry bestätigt. Compose-Beispiel für den Betrieb bleibt offen.
- Start- und Ausfallregeln mit Betriebsprüfungen abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify structured logging and health checks`

## 17.12.2026 — Etappe 0, Compose-Varianten
- Drei Compose-Dateien und zwei Konfigurationsvorlagen spezifiziert. GHCR-Tags und Release-Automation bleiben offen.
- Varianten und Abnahmeplan abgeglichen. `git diff --check` ohne Befund. Keine Compose-Dateien erstellt oder gestartet.
- Commit: `chore: specify production and local Compose variants`

## 17.12.2026 — Etappe 0, GitHub Actions
- CI, Multi-Arch-Veröffentlichung und Image-Tags festgelegt. Versionsvergabe und Auslösung stabiler Releases bleiben offen.
- Auslöser, Testumfang und Tag-Regeln abgeglichen. `git diff --check` ohne Befund. Keine Workflows angelegt oder ausgeführt, keine Veröffentlichung.
- Commit: `chore: specify CI checks and multi-architecture GHCR releases`

## 17.12.2026 — Etappe 0, Versionierung
- SemVer, manuelle Tag-Freigabe und automatische Release Notes bestätigt. Owner und Sichtbarkeit bleiben offen.
- CI-Auslöser und Admin-Anzeige abgeglichen. `git diff --check` ohne Befund. Keine Tags oder Releases erstellt.
- Commit: `chore: specify semantic versioning and tag-based releases`

## 17.12.2026 — Etappe 0, GitHub und GHCR
- Öffentliche Sichtbarkeit unter dem persönlichen GitHub-Account bestätigt. Einrichtung und Veröffentlichung zurückgestellt.
- Lokale Git-Remotes und Dokumentation geprüft. `git diff --check` ohne Befund. Keine Remote-Aktionen.
- Commit: `chore: document planned public repository and container visibility`

## 17.12.2026 — Etappe 0, Quellcodelizenz
- MIT für den eigenen Quellcode bestätigt. Lizenzdatei mit Copyright-Vermerk und Prüfung der Drittinhalte vor Veröffentlichung ausstehend.
- Entscheidung und Veröffentlichungsvorgaben abgeglichen. `git diff --check` ohne Befund. Keine Veröffentlichung.
- Commit: `chore: specify MIT licensing for CarTrack source code`

## 17.12.2026 — Etappe 0, Deployment-Umfang
- Docker und Compose für das MVP bestätigt. Verzeichnisübersicht mit den vereinbarten Compose-Pfaden abgeglichen. Die Regel für überlappende Besitzzeiträume desselben Fahrzeugs ist noch offen.
- Dokumentation und Abnahmeplan geprüft. `git diff --check` ohne Befund. Keine Installation oder Veröffentlichung.
- Commit: `chore: define Docker and Compose deployment scope for the MVP`

## 17.12.2026 — Etappe 0, Besitzzeiträume
- Wiedererwerb, Überschneidungsregeln und bestätigten Typwechsel festgelegt. Vor dem Scaffold Arbeitsweise und technische Detailfragen klären.
- Besitzstatus, Garage, Statistik und Wiederherstellung abgeglichen. `git diff --check` ohne Befund. Keine Laufzeittests in der Spezifikationsphase.
- Commit: `chore: specify ownership overlap rules and same-day transitions`

## 17.12.2026 — Etappe 0, Spec-Review
- [14 Empfehlungen](REVIEW.md) als offene Vorschläge dokumentiert. Keine Änderung der beschlossenen Anforderungen. Als Nächstes die Abgrenzung von Fahrzeuglaufleistung und persönlicher Fahrstrecke klären.
- Nummerierung, lokale Review-Verweise und Git-Diff geprüft. Keine Laufzeittests bei reiner Dokumentation.
- Commit: `chore: document specification review recommendations`

## 17.12.2026 — Etappe 0, Entwicklungsstart
- Alle Spezifikationsdokumente gelesen. Repository auf `main` mit sauberem Arbeitsstand bei `2594f3b` geprüft; bisher ausschließlich Spezifikation. Entwicklung auf `main` und Katalogpersistenzvertrag in `CarTrack.Application` bestätigt.
- Lokale Werkzeuge geprüft: .NET SDK 10.0.401, Bun 1.4.4, Docker Engine 29.8.2, Compose 5.5.0, EF Core CLI 10.0.2. Docker-Daemon lesend mit erweiterter Berechtigung erreichbar. .NET-Vorlagen mit temporärem `DOTNET_CLI_HOME` verfügbar.
- Etappe 1 in kleine Checkpoints unterteilt. Nächster Schritt ist der Host-Scaffold. Weitere Review-Punkte vor dem jeweils betroffenen Slice entscheiden.
- Dokumentationsdiff und `git diff --check` geprüft. Es gibt noch keinen Anwendungscode für Laufzeittests.
- Commit: `chore: confirm development workflow and catalog persistence boundary`

## 17.12.2026 — Etappe 1, Host-Basis
- ASP.NET-Core-Host und fünf fachliche Klassenbibliotheken als `CarTrack.slnx` angelegt. Gemeinsame Build- und NuGet-Regeln, SDK 10.0.401, Lockfiles und Entwicklungsversion 0.1.0 eingerichtet. Host mit strukturierten JSON-Logs, ProblemDetails und unabhängigem Liveness-Endpunkt.
- `dotnet restore CarTrack.slnx`, `dotnet restore CarTrack.slnx --locked-mode` und Release-Build ausgeführt; 0 Fehler und 0 Warnungen im Build. Der Smoke-Test gegen den lokal gestarteten Host lieferte HTTP 200 (`Healthy`) unter `/health/live` und HTTP 404 für eine unbekannte API-Route.
- README mit dem tatsächlichen lokalen Start aktualisiert. PostgreSQL, Readiness, SPA und weitere Funktionen folgen. Nächster Schritt: Persistenz und Startmigration.
- Commit: `chore: scaffold the modular ASP.NET Core host`

## 17.12.2026 — Etappe 1, Sperrstrategie
- Review-Punkt 6 bestätigt: separate Importsperre über den ganzen Lauf, gemeinsame Sperre mit der Startmigration nur in der Datenbankphase. Schemakompatibilitätsprüfung und Verbindungsverlust berücksichtigt. Spezifikation und Abnahmetests entsprechend aktualisiert.
- Dokumentationsdiff und `git diff --check` geprüft. Laufzeittests der Sperren folgen im Persistenz- und Katalog-Slice.
- Commit: `chore: refine advisory locking for migrations and imports`

## 17.12.2026 — Etappe 1, Testframework und Upgrades
- xUnit v3 und Review-Punkt 13 bestätigt. Spezifikation für Test-Compose, Datenbankinitialisierung, Backup/Rollback, Ablehnung inkompatibler Schemas und Sitzungsinvalidierung nach Restore ergänzt.
- Dokumentationsdiff und `git diff --check` geprüft. Die Implementierung und Laufzeitprüfung folgen in den relevanten Slices.
- Commit: `chore: confirm xUnit v3 and safe upgrade workflow`

## 17.12.2026 — Etappe 1, PostgreSQL-Persistenz
- Gemeinsamen `CarTrackDbContext`, Startmigration vor dem Start der API und Readiness-Prüfung umgesetzt. Die erste Migration enthält `DataProtectionKeys`; die EF-Migrationshistorie liegt ebenfalls in `public`. Ein sitzungsgebundener Advisory Lock schützt die Schemaaktualisierung und wird bei Fehler und Abbruch freigegeben. Unbekannte angewandte Migrationen verhindern den Start.
- Paketversionen anhand des offiziellen NuGet-Feeds und der Kompatibilitätsangaben geprüft und per Central Package Management/Lockfiles fixiert: EF Core 10.0.16, Npgsql EF Provider 10.0.4, xUnit v3 4.0.4 mit Microsoft.Testing.Platform und Testcontainers.PostgreSql 4.17.0.
- Locked Restore, Release-Build (0 Warnungen, 0 Fehler), `dotnet ef migrations has-pending-model-changes` (keine Modelländerungen) und `dotnet test --solution CarTrack.slnx --no-build -c Release` ausgeführt. Sechs Tests bestanden, keine Fehler oder übersprungenen Tests gegen echtes PostgreSQL 16: paralleler Erststart/Neustart mit eingeschränkter Rolle, Timeout, Abbruch, Migrationfehler, inkompatibler Migrationsstand, Readiness bei fehlender Tabelle und davon unabhängige Liveness.
- Upgrade von einer bereits ausgelieferten früheren fachlichen Migration folgt mit der nächsten Migration. Die zweite Importsperre und Kombinationstests folgen in Etappe 3. Nächster Schritt: Bun-SPA und Integration in den Host.
- Commit: `feat: add PostgreSQL persistence and startup migrations`

## 17.12.2026 — Etappe 1, Frontend-Entwicklungsserver
- Begrenzten Bun-Dev-Proxy für API- und Authentifizierungsrouten bestätigt. Dadurch dieselbe Browser-Origin auch in der getrennten Entwicklungsumgebung.
- Architektur und Dokumentationsdiff geprüft; Implementierungs- und Laufzeittests folgen im Frontend-Slice.
- Commit: `chore: confirm same-origin frontend development proxy`

## 17.12.2026 — Etappe 1, SPA-Routing im Host
- Statische Dateien und UI-Fallback über ASP.NET Core eingerichtet. Unbekannte API-, Auth-, OIDC- und Health-Routen antworten mit HTTP 404. Fehlende statische Dateien werden ebenfalls mit HTTP 404 beantwortet.
- Release-Build mit 0 Fehlern und 0 Warnungen, alle zwölf Integrationstests gegen PostgreSQL 16 bestanden. Temporäre Testdateien prüften Auslieferung von HTML und JavaScript, Fallback für verschachtelte UI-Routen und fehlende Assets. Der echte Bun-Build folgt im nächsten Slice.
- Commit: `feat: serve SPA routes through the API host`

## 17.12.2026 — Etappe 1, Bun-SPA und Internationalisierung
- TypeScript 7 bestätigt. React 19.3.1, TypeScript 7.0.2, Tailwind 4.3.5, daisyUI 5.8.3, i18next/react-i18next und Testbibliotheken über Bun 1.4.4 mit Lockfile eingerichtet. Deklarative deutsche und englische Sprachressourcen, Browsersprachauswahl, Sprachwechsel im Speicher und englischer Fallback. Systemdesign, lokale Inter-Schrift und deren mitgelieferter Lizenztext.
- Bun-Build über die JavaScript-API mit Tailwind-Plugin generiert das `wwwroot` des ASP.NET-Core-Hosts. Separater lokaler Devserver mit begrenztem Proxy, der Redirects und Cookies erhält und fremde Forwarded-Header entfernt.
- `bun install --frozen-lockfile`, `bun run typecheck`, `bun run build` erfolgreich. Vier Tests mit `bun test` bestanden (Sprachauswahl und Wechsel, Proxy-Route, Redirects/Cookies und Header). HTTP-Smoke-Test des tatsächlichen Bun-Devservers mit lokalem Test-Backend: HTML, verschachtelte UI-Route und Health-Proxy jeweils HTTP 200; unbekannte API-Route HTTP 404. Die zwölf Host-Integrationstests des vorigen Checkpoints wurden ebenfalls erfolgreich ausgeführt.
- Anmeldung, dauerhafte persönliche Spracheinstellungen und fachliche Ansichten folgen. Nächster Schritt: gemeinsames Docker-Image und isolierte Test-Compose-Vorschau.
- Commit: `feat: scaffold the localized Bun frontend`

## 17.12.2026 — Etappe 1, PostgreSQL-Initialisierung für Compose
- Wiederverwendbares Datenbank-Initialisierungsskript unter `deploy/postgres/init-cartrack.sh` erstellt. Es nutzt die Bootstrap-Anmeldung für die Anlage der eingeschränkten Rolle `cartrack` und gibt ihr die benötigten Rechte auf `public` ohne Superuser-, Datenbankerstellungs- oder Rollenverwaltungsrechte. Das Passwort stammt aus der Umgebung.
- `sh -n` und Ausführung in einem kurzlebigen PostgreSQL-16.16-Testcontainer geprüft. Anwendungsrolle, eingeschränkte Rechte, `USAGE`/`CREATE` auf `public`, fehlendes `CREATE` auf Datenbankebene sowie erfolgreiche Tabellenanlage verifiziert. Testcontainer anschließend beendet.
- Commit: `feat: initialize the restricted PostgreSQL application role`

## 17.12.2026 — Etappe 1, Single-Image und Test-Compose
- Exakte Image-Tags ohne Digest-Pins und .NET-basierter Docker-Healthcheck bestätigt. Multi-Stage-Dockerfile mit `oven/bun:1.4.4`, `mcr.microsoft.com/dotnet/sdk:10.0.401-noble` und `mcr.microsoft.com/dotnet/aspnet:10.0.16-noble`, isolierte `compose.test.yaml` mit `postgres:16.16-trixie`, Konfigurationsvorlage und beschränkter Buildkontext. Die realen Manifestlisten enthalten Linux AMD64 und ARM64. Lokal nur ARM64 gebaut und ausgeführt; AMD64-Smoke-Test folgt in Etappe 7.
- Docker-Build mit Locked Restore, Bun-Typecheck, vier bestandenen Bun-Tests und Produktionsbuild erfolgreich. Beide Compose-Dienste gesund; finales Image `linux/arm64`, Runtime-UID 1654, kein Bun, Node oder .NET SDK im Runtime-Container. Echte SPA, verschachtelter Fallback, CSS/JS und Inter-Lizenz über ASP.NET per HTTP geprüft. Im Browser zwischen Deutsch und Englisch gewechselt; die Vorschau bleibt unter `http://127.0.0.1:8080/` geöffnet/erreichbar. Testkonfiguration `.env.test` mit zufälligen Testpasswörtern lokal erzeugt und von Git ausgeschlossen.
- Release-Build (0 Warnungen, 0 Fehler), alle 13 Integrationstests gegen exakt `postgres:16.16-trixie` erfolgreich. Test für statische Dateien bei bereits vorhandenem `wwwroot` auf Produktionsumgebung eingestellt. ASP.NET-Standardlogs mit Querystrings deaktiviert; generische Fehlerantwort und bereinigtes Fehlerlogging geprüft. Ein fiktiver Suchmarker erschien auch im laufenden Container nicht im Log.
- Testdatenbank kurz gestoppt: Liveness HTTP 200, Readiness HTTP 503, .NET-Healthprobe Exitcode ungleich 0. Nach Datenbankstart und erneutem Start von CarTrack Readiness HTTP 200, bestehende Migrationshistorie erhalten und Healthprobe erfolgreich. Testvolume beibehalten.
- Etappe 1 liefert die lauffähige Basis und die lokale Vorschau. Ein tatsächliches Upgrade zwischen zwei unterschiedlichen fachlichen Migrationsständen wird mit der nächsten Migration in Etappe 2 verifiziert. Produktions-Compose/Release-Workflows folgen Etappe 7; Authentifizierung bleibt offen.
- Commit: `feat: package the application and local Compose preview`

## 17.12.2026 — Etappe 2, Authentifizierungsentscheidungen
- Review-Punkt 7, validierte Access-Token-Rollen mit Client-Audience, instanzübergreifende Rotation, BFF-Routen und ASP.NET-Antiforgery bestätigt. Zentraler Logout mit client_id und registrierter Rücksprung-URI; kein zusätzliches gespeichertes ID-Token. Automatisierte Auth-Tests mit kurzlebigem realem Keycloak und fiktivem Realm, lokale Vorschau weiterhin mit externem Keycloak.
- Dokumentationsdiff geprüft, Implementierungs- und Laufzeittests folgen. Erster Schritt: Benutzerkern mit JIT-Persistenz, zweiter echter Migration und Upgrade-Test.
- Commit: `chore: confirm Keycloak session and CSRF contracts`

## 17.12.2026 — Etappe 2, Benutzerkern und Schema-Upgrade
- Fachliches Benutzermodell mit UUIDv7, exakter `(Issuer, Subject)`-Identität, optionalem Anzeigenamen und persönlichen Einstellungen. Der JIT-Persistenzvertrag in Application und die PostgreSQL-Implementierung verwenden einen atomaren Upsert und eindeutigen Index. Parallele Erstlogins erhalten dieselbe ID; spätere Logins aktualisieren Anzeigename und Anmeldezeit unter Erhalt persönlicher Einstellungen.
- Zweite Migration `AddUsers` im vorhandenen `CarTrackDbContext`, Schema `public`. Readiness prüft den Migrationsstand und das Vorhandensein aller vom Modell erwarteten Tabellen. Keycloak 26.8.3 für die kommenden automatisierten Authentifizierungstests bestätigt.
- `dotnet restore --locked-mode`, Release-Build (0 Warnungen, 0 Fehler), EF-Modellprüfung ohne ausstehende Änderungen und 17 PostgreSQL-Integrationstests bestanden. Darunter acht parallele Provisionierungen, Identitätsabgrenzung, Folgeanmeldung mit Präferenzen, ungeordnete Aktualisierungen sowie Upgrade vom alten Schema mit unverändertem Schlüsselring-Testdatensatz.
- Auch die bestehende lokale Test-Compose-Vorschau wurde neu gebaut und auf ihrem vorhandenen Volume von einer auf zwei angewandte Migrationen aktualisiert; Readiness HTTP 200. Damit ist der zuvor ausstehende echte Upgrade-Test abgeschlossen und die technischen Abnahmekriterien der Etappe 1 sind erfüllt. Die Authentifizierungsendpunkte und Sitzungsverwaltung folgen in Etappe 2.
- Commit: `feat: add local users and atomic provisioning`

## 17.12.2026 — Etappe 2, serverseitiger Sitzungsspeicher
- Migration `AddUserSessions` ergänzt den gemeinsamen DbContext. Data Protection mit persistentem PostgreSQL-Schlüsselring eingerichtet. Sitzungsspeicher verschlüsselt Refresh-Tokens, speichert ausschließlich relevante geprüfte Client-Rollen und berechnet Inaktivitäts-, absolute und Revalidierungsgrenzen per TimeProvider. Instanzübergreifender Advisory Lock pro Sitzung mit dauerhaftem Erneuerungsmarker schützt vor unklarer Rotation. Enden und Bereinigen der Sitzung erfolgen ohne Löschen des lokalen Benutzers.
- Locked Restore, Release-Build (0 Warnungen, 0 Fehler), EF-Modellprüfung ohne ausstehende Änderungen und 26 PostgreSQL-Integrationstests bestanden. Neue Prüfungen umfassen verschlüsselten Token, Entschlüsselung nach Hostwechsel, mehrere Sitzungen, Ablauf/Bereinigung, parallele Rotation, vollständige Rollenaktualisierung, temporären Provider-Ausfall, fehlende Berechtigung, unklare Rotation, Logout-Rennen und Abbruchmarker. Die Providerantworten hierfür sind kontrollierte Testantworten. Auch das Entschlüsseln über den tatsächlichen Schlüsselring nach Schema-Upgrade wird geprüft.
- Der Sitzungsspeicher wird im nächsten Slice mit dem echten OIDC-Adapter, Cookie-Sitzungen, Autorisierung, CSRF, geplantem Cleanup und realem Keycloak-Integrationstest verbunden. Lokale Compose-Vorschau läuft noch auf der vorherigen geprüften Benutzermigration.
- Commit: `feat: add encrypted persistent user sessions`

## 17.12.2026 — Etappe 2, OIDC und Cookie-Authentifizierung
- ASP.NET-Core-OIDC-Adapter mit Authorization Code und PKCE, validierten Access-Token-Client-Rollen einschließlich Audience und lokaler Provisionierung in einer Transaktion. Geschütztes Cookie enthält nur die Sitzungsreferenz, Rollen für den aktuellen Request stammen aus dem Sitzungsspeicher. Auth-Routen, native CSRF-Prüfung, zentraler Logout und periodische Sitzungsbereinigung registriert. Sichere Cookies, HTTPS-Issuer und HTTPS-öffentliche Origin vorausgesetzt, explizite Vertrauensliste für Reverse Proxys. Transitive Sicherheitsabhängigkeit Microsoft.Bcl.Cryptography auf 10.0.16 korrigiert (NuGet-Audit).
- Release-Build (0 Warnungen, 0 Fehler) und alle 35 PostgreSQL-Integrationstests bestanden. Neun Tests nutzen einen isolierten echten Keycloak 26.8.3 über TLS mit fiktivem Realm. Alle sechs Rollenkombinationen einschließlich fremder Client- und Realm-Rolle, echte Token-Erneuerung mit Rollenentzug und erneuter Freigabe, Kontodeaktivierung, Referenz-Cookie und CSRF-geschützter zentraler Logout geprüft. Statische Dateien und fehlende Assets weiterhin geprüft. Der Containerwechsel mit echtem Sitzungscookie, direkter Admin-Endpunkt, Sprachpersistenz und lokale Vorschau mit vorhandenem Keycloak stehen noch aus; die sichere Preview-Origin und Keycloak-Konfiguration müssen bestätigt werden.
- Commit: `feat: integrate Keycloak authentication`

## 17.12.2026 — Etappe 2, SPA-Anmeldung und Abmeldung
- Die SPA lädt die aktuelle Sitzung über `/api/v1/me`, bietet anonymen Nutzern die Anmeldenavigation und authentifizierten Nutzern ein CSRF-geschütztes POST-Logout-Formular. Deutsche und englische Texte, persönliche Sprachvorauswahl, signifikanter temporärer Fehlerzustand und erneuter Versuch. Sitzung und CSRF-Request-Token bleiben im Arbeitsspeicher der Seite.
- Bun-Typecheck, sieben Frontend-Tests (darunter drei neue Tests für Anmeldung, Sprachauswahl/Logout-Formular und temporäre Auth-Fehler) sowie Produktions-Build erfolgreich. Die serverseitige Sprachänderung und Browserprüfung mit realem Keycloak folgen nach Bestätigung der API-Routen bzw. Preview-Konfiguration.
- Commit: `feat: connect the frontend to user sessions`

## 17.12.2026 — Etappe 3, Analyse der originalen MeterApp-Releases
- Vor der Katalogimplementierung die konkreten Releases v2.155.0 und v2.154.0 mit Manifest und Archiv geprüft. GitHub-Asset-Digests für v2.155.0 stimmen; in beiden Ständen SHA-256, Zeilenanzahl und Eindeutigkeit sämtlicher 16 Tabellen-Primärschlüssel bestätigt. Gemessene Archivgröße 4.034.659 Byte, entpackte CSV-Nutzdaten 18.769.151 Byte. Schlüsselvergleich, tatsächliche Fahrzeugtypen, Identity-Typen und Datenlizenz in CATALOG-SYNC.md dokumentiert. Originaldaten befinden sich nur temporär außerhalb des Repositories.
- Offene Entscheidungen zu Identity-Umfang, Review-Punkt 10 und Attribution gestellt; dieser Checkpoint dokumentiert Fakten. Parser, Datenmodell und Datenbankimport folgen nach Beantwortung. Keine Codeänderungen in diesem Dokumentations-Slice.
- Commit: `chore: verify MeterApp release contracts`

## 17.12.2026 — Etappe 2, erweiterte reale Authentifizierungsprüfungen
- Access-Token-Issuer und -Audience exakt gebunden; OIDC-Backchannel folgt keinen HTTP-Weiterleitungen. Echter Keycloak-Test stellt den passenden CarTrack-Rollennamen ohne die erforderliche Audience aus und prüft die Ablehnung, zusätzlich abweichende konfigurierte Rollennamen.
- Zwei parallele App-Hosts mit derselben PostgreSQL-Datenbank und echtem Keycloak prüfen gleichzeitige erste Anmeldungen, identische lokale Benutzer-ID, zwei unabhängige Sitzungen, gültiges Cookie am zweiten Host, parallele fällige Token-Erneuerung, abgelehnte Cookie-Wiederverwendung nach Logout sowie Erhalt der anderen Sitzung. Release-Build (0 Warnungen, 0 Fehler), alle 38 PostgreSQL-Integrationstests bestanden, davon zwölf echte Keycloak-Tests. Der tatsächliche Docker-Containerwechsel bleibt Teil der Preview-Abnahme.
- Commit: `fix: enforce exact identity token audience`

## 17.12.2026 — Etappe 3, Manifest- und Archivprüfungen
- `MeterAppManifest` liest die tatsächliche Manifeststruktur, prüft Ressourcennamen, sichere Pfade, Schlüsselstruktur der sechs Core-Tabellen, SHA-256-Angaben sowie Duplikate. `MeterAppArchive` entpackt über .NET-Bordmittel gestreamt in einen isolierten temporären Ordner, prüft die tatsächliche Anzahl entpackter Bytes über sämtliche Dateien und jeden manifestierten SHA-256-Digest. Unbekannte, doppelte, fehlende oder unsichere Archiveinträge werden abgelehnt; temporäre Dateien bei Erfolg, Fehler und Abbruch bereinigt. Die spätere CSV-Feldvalidierung und der Download mit komprimiertem Größenlimit folgen separat.
- Release-Build (0 Warnungen, 0 Fehler), alle 52 Tests bestanden, davon 14 neue Archiv-/Manifesttests mit fiktiven Dateien (exaktes Größenlimit, Überschreitung um ein Byte, fehlende und doppelte Ressourcen, Path-Traversal, Symlinks, Hashfehler, fehlerhafter Manifestvertrag und Abbruch). Zusätzlich die beiden realen Referenzarchive mit den neuen .NET-Klassen temporär geprüft: je 16 Dateien, insgesamt 18.767.152 bzw. 18.769.151 Byte. Keine neue Bibliothek.
- Commit: `feat: validate and extract MeterApp snapshots`

## 17.12.2026 — Etappe 3, CSV-Feldvalidierung
- Streaming-Reader mit .NET `TextFieldParser` verarbeitet UTF-8, BOM, CSV-Quoting, mehrzeilige Werte, unveränderte Textfelder und 64-Bit-Ganzzahlen. Manifestheader, Feldtypen, Pflichtwerte und tatsächliche Zeilenanzahl werden bei vollständiger Enumeration geprüft; der Abgleich der Primär- und Fremdschlüssel mit Staging folgt mit der Datenbankphase.
- Release-Build (0 Warnungen, 0 Fehler), alle 66 Tests bestanden. 14 neue CSV-Fälle mit fiktiven Daten prüfen Unicode, Quotes, optionale Spalten, ungültige Zeilenzahl/Spalten, Integerüberlauf, ungültiges UTF-8 und Abbruch. Zusätzlich wurden mit dem .NET-Reader alle 16 Dateien beider tatsächlicher Referenzstände gelesen: 564.287 Zeilen in v2.154.0 und 564.354 in v2.155.0. Keine neue Bibliothek, keine realen Katalogdaten in Git.
- Commit: `feat: stream and validate MeterApp CSV rows`

## 17.12.2026 — Etappe 3, GitHub-Release-Transport
- Über IHttpClientFactory registrierter MeterApp-Client liest das stabile GitHub-Release mit ETag, prüft Release- und Asset-IDs, Größe und verfügbaren SHA-256-Digest. Der Download streamt die tatsächlich gelesenen Bytes, erzwingt die konfigurierte Grenze auch ohne Content-Length und akzeptiert Redirects nur zu bekannten HTTPS-GitHub-Assethosts; ein optionaler GitHub-Token bleibt beim API-Host. Metadaten-/Downloadzeit getrennt begrenzt, Rate-Limit-Zeitpunkte erfasst. Der Transport ist vorbereitet; erst der spätere Importdienst entscheidet über Fälligkeit bzw. Übernahme eines gesehenen Releases.
- Release-Build (0 Warnungen, 0 Fehler), alle 82 Tests bestanden, davon 16 neue fiktive HTTP-Tests. Zusätzlich echten öffentlichen Latest-Endpunkt und Asset-Downloads mit dem neuen .NET-Client temporär geprüft: GitHub lieferte v2.162.0, 4.037.630 Archivbytes, 16 verifizierte CSV-Ressourcen und 565.153 gelesene Zeilen. Unveränderte bedingte Anfrage lieferte tatsächlich HTTP 304. Keine Originaldaten eingecheckt.
- Commit: `feat: download and verify MeterApp release assets`

## 17.12.2026 — Etappe 3, zwei PostgreSQL-Sperren
- `CatalogImportLease` verwendet die bereits bestätigte alleinige Importsperre für den gesamten Lauf und erwirbt die gemeinsame Schemasperre erst für die Datenbankphase ohne Wartezeit. Beide bleiben an dieselbe offene PostgreSQL-Verbindung des Job-DbContext gebunden. Nach Schema-Sperrerwerb werden die angewandten Migrationen erneut exakt geprüft. Verlorene bzw. wiedergeöffnete Verbindungen, Abbruch und inkompatibles Schema beenden die Übernahme und geben die Sperren frei. Feste Schlüssel in CATALOG-SYNC.md dokumentiert.
- Release-Build (0 Warnungen, 0 Fehler), alle 89 Tests bestanden. Sieben neue reale PostgreSQL-16-Tests prüfen exklusive Importe, tatsächliche Migration während einer Downloadphase, Starttimeout während der Import-Datenbankphase, belegte Schema-Sperre, unbekannte Migration, terminierte und wiedergeöffnete Verbindung sowie Abbruch. Die spätere Import-Transaktion verwendet diese Infrastruktur.
- Commit: `feat: enforce catalog import and migration locks`

## 17.12.2026 — Etappe 3, erwartete Core-Schemata
- Manifestprüfung um die tatsächlich bekannten Pflichtspalten und Datentypen der sechs Core-Ressourcen ergänzt. Bekannte optionale Quellenspalten dürfen fehlen; bei vorhandenen Spalten bleibt deren Format verbindlich. Ein Manifest mit scheinbar gültigen Schlüsseln, aber fehlenden Pflichtspalten, geändertem Typ oder fehlender Pflichtfeldkennzeichnung wird abgelehnt.
- Release-Build (0 Warnungen, 0 Fehler), alle 92 Tests bestanden; drei neue Manifestfälle ergänzen bestehende Tests. Beide Referenzmanifeste v2.154.0 und v2.155.0 mit der erweiterten .NET-Prüfung erneut erfolgreich geprüft.
- Nächster Schritt: Die bestätigten, getesteten Komponenten in den fachlichen Katalogimport integrieren, sobald Identity-Umfang, Review-Punkt 10 und Attribution beantwortet sind. Für den Abschluss von Etappe 2 fehlen die Antworten zu den API-Routen und Preview-/Keycloak-Konfiguration sowie die SDK-Entscheidung. Alle derzeit offenen Rückfragen sind in DECISIONS.md festgehalten.
- Commit: `fix: reject incompatible MeterApp core schemas`

## 17.12.2026 — Etappe 3, typisierte Kerndaten für Staging
- Die sechs bestätigten MeterApp-Core-Ressourcen werden nun per vorhandener Manifest- und CSV-Prüfung in typisierte, gestreamte Zwischen-Datensätze der Application-Persistenzgrenze abgebildet. Externe IDs bleiben 64-Bit-Werte bzw. Quellenschlüssel. Die Zuordnung verläuft über die Spaltennamen des geprüften Manifests; optionale fehlende und leere Quellenspalten bleiben unterscheidbar. Das Archiv bleibt bis zum Ende der Enumeration geöffnet.
- Release-Build (0 Warnungen, 0 Fehler), alle 93 Tests bestanden. Neuer Test prüft die sechs Ressourcen einschließlich 64-Bit-Schlüsseln, Unicode, CSV-Zitierung, zusammengesetzter Modellidentität und fehlender/leerer optionaler Felder. Diese Zwischen-Datensätze bilden die Grundlage für PostgreSQL-Staging; die dauerhafte Katalogstruktur und optionalen Identity-Tabellen werden nach Freigabe abgebildet.
- Commit: `feat: map MeterApp core snapshot rows`

## 17.12.2026 — Etappe 3, PostgreSQL-Staging der Kerndaten
- Der Application-Vertrag `ICatalogCoreStaging` und seine PostgreSQL-Implementierung übernehmen die sechs Core-Ressourcen per binärem Npgsql-COPY in transaktionsgebundene temporäre Tabellen. Die bestehende Datenbankphase der Importsperre und eine aktive Transaktion desselben Job-DbContext sind Voraussetzung. Primärschlüssel und Fremdschlüssel schützen insbesondere die zusammengesetzte Modellidentität, konsistente Herstellerreferenzen der Modelljahre und Quellenzuordnungen. Staging-Tabellen werden bei Commit oder Rollback automatisch entfernt.
- Release-Build (0 Warnungen, 0 Fehler), alle 103 Tests bestanden. Zehn neue reale PostgreSQL-16-Tests prüfen 64-Bit-IDs, gleichnamige externe Modellschlüssel unterschiedlicher Typen, Unicode, Null/Leertext, transaktions- und sitzungsgebundene Sichtbarkeit, sieben Schlüsselkonflikte, Wiederholung nach Rollback, fehlende Sperre/Transaktion und Abbruch während COPY. In den bereits temporär geprüften Originaldaten von v2.155.0 sind sämtliche Core-Fremdschlüssel aufgelöst. Die Datenbanktests verwenden fiktive Daten.
- Commit: `feat: stage core catalog rows in PostgreSQL`

## 17.12.2026 — Etappe 3, Entfallschutz
- Die bereits bestätigte Entfallregel ist als gemeinsamer Application-Domänenvertrag umgesetzt. Hersteller, Modelle und Modelljahre werden getrennt anhand des zuvor aktiven Bestands und der darin fehlenden Datensätze geprüft. Der Grenzwert (standardmäßig 10 %) ist einschließlich, ohne Prozent-Rundung. Verletzungen liefern die betroffenen Gruppen, Ausgangszahlen, Entfälle und Grenzwert für Fehlerkategorie und Importhistorie. Die Regel wird beim späteren transaktionalen Delta-Merge auf die aus PostgreSQL ermittelten Zähler angewendet.
- Release-Build (0 Warnungen, 0 Fehler), alle 110 Tests bestanden. Sieben neue Regeltests prüfen exakte und überschrittene Grenzen je Gruppe, konfigurierten Grenzwert, fehlende Vergleichsbasis, mehrere gleichzeitig betroffene Gruppen sowie 64-Bit-Anzahlen. Der End-to-End-Abgleich mit neuen, reaktivierten und fehlenden Einträgen folgt nach Bestätigung des dauerhaften Datenmodells.
- Commit: `feat: enforce catalog retirement limits`

## 17.12.2026 — Etappe 3, Katalogzeitplan und Konfiguration
- `CatalogSyncOptions` erfasst die bestätigten Intervalle, Retry-Wartezeiten, Entfallgrenze, Repository und HTTP-/Importgrenzen zentral und validiert diese beim Hoststart. Einzelne Retry-Indizes sind über Konfiguration überschreibbar. `CatalogSyncSchedule` berechnet Fälligkeit, Erfolg, die drei Fehler-Wartezeiten, anschließendes reguläres Intervall und späteste erlaubte Fälligkeit bei Rate-Limits über TimeProvider. Die automatische Prüfung kann deaktiviert werden; der Zeitplan ist unabhängig von manuellen Starts. Der persistierte Laufzustand und das Verhalten bei belegten Sperren folgen nach den offenen Sync-Entscheidungen.
- Release-Build (0 Warnungen, 0 Fehler), alle 116 Tests bestanden. Sechs neue Tests prüfen kontrollierte Zeit, Wiederverwendung des Zustands in einer neuen Scheduler-Instanz, Reset nach Erfolg, reguläres Intervall nach erschöpften Retries, Rate-Limits, Deaktivierung und einzelne Konfigurationsüberschreibungen. Der tatsächliche persistente Neustarttest erfolgt nach Verdrahtung des Importdienstes.
- Commit: `feat: calculate catalog sync deadlines`

## 17.12.2026 — Etappe 3, Snapshot-Vorbereitung aus einem Release
- Der `MeterAppSnapshotLoader` verbindet den vorhandenen Release-HTTP-Adapter mit Manifest-, Archiv- und Core-CSV-Leser. Die ausgewählten Assets werden gestreamt in einen isolierten temporären Downloadordner geschrieben. Die Manifestgröße muss der Release-Angabe entsprechen, Manifestversion und Release-Tag müssen übereinstimmen. Archiv und entpackte CSV-Daten unterliegen den bestätigten Größenlimits; Asset- und CSV-Prüfsummen werden geprüft. Vorbereitete Snapshots halten die berechneten Asset-Fingerprints für den späteren Delta-Abgleich und stellen die typisierten Core-Zeilen gestreamt bereit. Download- und Extraktionsdateien werden bei Fehler und bei Freigabe des Snapshots bereinigt.
- Release-Build (0 Warnungen, 0 Fehler), alle 121 Tests bestanden. Fünf neue fiktive Ende-zu-Ende-Fälle prüfen Download, Release-Tag, Hashfehler, Archiv- und Extraktionsgrenze sowie Bereinigung. Der dauerhafte Katalogmerge und die Scheduler-Persistenz warten auf die bestätigten offenen Fachentscheidungen.
- Commit: `feat: prepare verified MeterApp snapshots`

## 17.12.2026 — Etappe 2/3, aktuelles Single-Image geprüft
- Lokaler Docker-Build des Stands `87d1dac` mit den bereits bestätigten Basis-Images erfolgreich: Bun-Typecheck und alle sieben Frontend-Tests, SPA-Produktionsbuild, Locked Restore und .NET-Publish. Die Bildprüfung lief auf Linux ARM64.
- Kurzlebiger, separater PostgreSQL-16-Testcontainer mit der eingeschränkten Anwendungsrolle aus dem Initialisierungsskript und ein Container des aktuellen CarTrack-Images mit fiktiver Auth-Konfiguration erfolgreich gestartet. Alle drei bestehenden Migrationen angewandt, `/health/live`, `/health/ready`, `/` und `/garage` HTTP 200; anonyme Zugriffe auf `/api/v1/me` und `/auth/csrf` HTTP 401. Integrierte .NET-Healthprobe erfolgreich. Laufzeit ASP.NET Core/.NET 10.0.16, Runtime-UID 1654, kein Bun oder Node im Runtime-Container. Isolierte Testcontainer/-netzwerk nach der Prüfung entfernt. Die laufende, ältere lokale Vorschau bleibt weiterhin bis zur Bestätigung des externen Keycloak und der öffentlichen Origin bereit.
- Commit: `chore: verify current single-image package`

## 17.12.2026 — Etappe 4, historische Datums- und Intervallregeln
- Die bereits bestätigte Fachregel zur Datumsgenauigkeit ist als Domänenwert `HistoricalDate` umgesetzt. Jahr, Monat und Tag bleiben exakt in der eingegebenen Präzision erhalten; früheste und späteste mögliche Tage werden nur für Berechnungen ermittelt. `ConfirmedDateInterval` prüft zulässige Chronologie und klassifiziert inklusive Intervalle als überschneidungsfrei, möglicherweise oder eindeutig überlappend. Ein ausdrücklich offenes bestätigtes Ende bleibt davon getrennt. Beobachtungen, bestätigte Tageswechsel, Datenbankabbildung und konkurrierende Schreibwege folgen im fachlichen Slice.
- Das spezifizierte eigene xUnit-v3-Projekt `CarTrack.UnitTests` mit zentraler Paketversion und Lockfile eingerichtet. Historische Datumsregeln und bestehende reine Entfallregel dort getestet. `dotnet restore --locked-mode`, Release-Build (0 Warnungen, 0 Fehler) und beide xUnit-Projekte erfolgreich: insgesamt 134 Tests, davon 20 Unit-Tests (13 neue Datums-/Intervallfälle) und 114 Integrationstests. Schaltjahre, Kalenderfehler, inklusive Grenzen, ungenaue Daten, nur zulässige Präzisierungen sowie offene bestätigte Intervalle geprüft.
- Commit: `feat: model historical date precision and interval overlap`

## 17.12.2026 — Etappe 4, FIN und metrische Einheiten
- Bestätigte FIN-Normalisierung im Domain-Projekt: Leerzeichen und sonstiger Whitespace entfernt, kulturunabhängig in Großbuchstaben umgewandelt; fehlender Wert bleibt unbekannt. Das moderne 17-stellige Format prüft exakt die erlaubten ASCII-Zeichen. Abweichende historische Werte bleiben für die spätere Warnung erhalten. Eindeutigkeit je Benutzer und historischer Bestätigungsdialog folgen bei der Fahrzeugpersistenz.
- Metrische Umrechnung für PS/kW und Liter/cm³ als exakte Dezimalarithmetik mit den bestätigten Faktoren umgesetzt. Rundung gehört zur späteren Anzeige.
- Release-Build (0 Warnungen, 0 Fehler), beide xUnit-Projekte erfolgreich, insgesamt 148 Tests (34 Unit- und 114 Integrationstests), davon 14 neue Unit-Tests mit fiktiven FINs und Messwerten.
- Commit: `feat: normalize vehicle identifiers and metric units`

## 17.12.2026 — Etappe 2, beantwortete Rückfragen
- Die Nutzerantworten in DECISIONS.md bestätigen HTTP für die lokale Entwicklungs-Vorschau, HTTPS-Terminierung am Reverse Proxy in Produktion, die vorgeschlagenen Routen für persönliche Spracheinstellungen und direkten Admin-Status sowie das Sicherheitsupdate von .NET SDK 10.0.401 auf 10.0.405. Die Entscheidungen wurden in den verbindlichen Abschnitt übernommen; das bestehende Keycloak-Issuer-/Client-Setup und die konkrete öffentliche Vorschau-Origin stehen weiter aus. Die entsprechenden Implementierungs- und Test-Slices folgen.
- Commit: `chore: confirm preview origin preferences and SDK update`

## 17.12.2026 — Etappe 2, bestätigtes .NET-Sicherheitsupdate
- Microsoft-Release-Metadaten für SDK 10.0.405 (Runtime 10.0.16) abgerufen, macOS ARM64 SDK-Archiv mit der offiziellen SHA-512-Prüfsumme erfolgreich geprüft und SDK separat in `~/.dotnet/cartrack-10.0.405` installiert. Bestehende SDK-Installationen und Shell-Profile erhalten. `global.json` und SDK-Stage des Dockerfiles auf 10.0.405 aktualisiert. Der genaue Microsoft-SDK-Image-Tag ist für AMD64 und ARM64 verfügbar; Runtime-Tag bleibt 10.0.16.
- Mit installiertem SDK 10.0.405: Locked Restore, Release-Build (0 Warnungen, 0 Fehler), alle 148 Unit-/Integrationstests bestanden. Der aktuelle Docker-Single-Image-Build mit dem neuen SDK-Tag war ebenfalls erfolgreich (ARM64). NuGet-Lockfiles unverändert.
- Commit: `chore: update dotnet SDK to 10.0.405`

## 17.12.2026 — Etappe 2, persönliche Sprache und direkter Admin-Status
- `PATCH /api/v1/me/preferences` aktualisiert ausschließlich die Sprache des authentifizierten lokalen Benutzers (Deutsch, Englisch oder Browsersprache mit `null`). Der API-Mutationsschutz verlangt einen gültigen CSRF-Token für die aktuelle Sitzung. Übermittelte fremde Benutzer-IDs und ungültige Sprachen werden verworfen. Ein atomarer EF-Core-Spaltenupdate bewahrt die übrigen Profildaten.
- `GET /api/v1/admin/status` prüft beide konfigurierten Client-Rollen und liefert Anwendungsversion, Git-Commit soweit im Build vorhanden und Datenbank-Bereitschaft. Release-Build (0 Warnungen, 0 Fehler), alle 149 Tests bestanden. Reale Keycloak-Tests prüfen die Admin-Route direkt für alle sechs Rollenkombinationen und beim Rollenentzug. Ein neuer realer Test prüft fehlenden/falschen CSRF-Token, ungültige Sprache, getrennte Einstellungen auch beim Admin, Ablehnung fremder Benutzer-ID, Erhalt bei erneuter Anmeldung und Rücksetzen auf Browsersprache.
- Commit: `feat: persist personal language and authorize admin status`

## 17.12.2026 — Etappe 2, persistente Sprachwahl in React
- Für angemeldete Nutzer speichert die Sprachwahl nun über `PATCH /api/v1/me/preferences` mit dem bereits geladenen CSRF-Request-Token. Die Auswahl der Browsersprache setzt die persönliche Präferenz explizit auf `null`. Die Oberfläche übernimmt das gespeicherte Ergebnis nach Erfolg, bewahrt die bisherige Sprache bei einem API-Fehler und zeigt den lokalisierten Fehler an. Anonyme Nutzer können die aktuelle Sprache weiterhin im Speicher wechseln.
- Bun-Typecheck, neun Frontend-Tests (zwei neue Fälle für Speichern/Browser-Fallback und Fehler) sowie Produktionsbuild erfolgreich.
- Commit: `feat: save language preferences from the frontend`

## 17.12.2026 — Etappe 2, HTTP-Entwicklungsvorschau und Reverse-Proxy-Grenze
- Bestätigte HTTP-Ausnahme ausschließlich für `Development` mit einer Loopback-Origin umgesetzt. Eigene HTTP-Entwicklungsnamen für Sitzungs- und Antiforgery-Cookies, HttpOnly und SameSite bleiben aktiv. OIDC verwendet lokal den Authorization-Code-Callback im Query-Modus mit Lax-Correlation-/Nonce-Cookies; der Keycloak-Issuer bleibt HTTPS. Produktion erlaubt ausschließlich eine öffentliche HTTPS-Origin, Secure-Cookies und explizit vertraute Proxy-Adressen für X-Forwarded-Proto.
- Test-Compose und `.env.test.example` für bestehenden Keycloak mit lokalem Client-Secret und expliziter Entwicklungsumgebung vorbereitet. Compose-Konfiguration einschließlich alternativen Port 8081 geprüft; die tatsächliche `.env.test` enthält bislang keine Keycloak-Daten. Die vorhandene Vorschau wurde deshalb noch nicht neu gestartet.
- Release-Build (0 Warnungen, 0 Fehler), alle 154 Tests bestanden. Neuer realer Keycloak-Flow prüft lokale HTTP-Anmeldung, Cookie-Eigenschaften, CSRF und zentralen Logout mit Query-Callback. Weitere vier Tests prüfen Ablehnung von HTTP außerhalb der lokalen Entwicklungs-Origin und X-Forwarded-Proto nur über einen konfigurierten vertrauenswürdigen Proxy.
- Commit: `feat: allow loopback HTTP authentication in development`

## 17.12.2026 — Etappe 2, tatsächlicher Containerwechsel und Sitzungscookie
- Ein reproduzierbarer optionaler Integrationstest verwendet ein lokal gebautes CarTrack-Image über `CARTRACK_TEST_APP_IMAGE`. PostgreSQL-Testfixtures besitzen ein eigenes Docker-Netzwerk, in dem Anwendungscontainer den Testdatenbankserver erreichen. Mit einem über echten Keycloak ausgestellten Cookie wurden zwei nacheinander gestartete aktuelle CarTrack-Container auf demselben isolierten Datenbankstand authentifiziert; die ursprüngliche lokale Benutzer-ID blieb identisch. Der Cookie wurde zuvor über den Testhost ausgestellt, und beide Container nutzten denselben persistenten Data-Protection-Schlüsselring. Das Testverfahren und der Befehl sind in README.md und PLAN.md dokumentiert.
- Aktuelles ARM64-Single-Image mit SDK 10.0.405 erfolgreich gebaut. Der isolierte Containerwechsel-Test einzeln bestanden; anschließend vollständige Suite mit aktiviertem `CARTRACK_TEST_APP_IMAGE=cartrack-validation:8bf3806` ausgeführt: alle 155 Tests bestanden, davon 121 Integrationstests und 34 Unit-Tests, keine übersprungenen Tests. Release-Build (0 Warnungen, 0 Fehler). Die Anmeldung an der vorhandenen externen Keycloak-Instanz für die persönliche lokale Vorschau wartet weiter auf deren Konfiguration.
- Commit: `feat: verify session cookies across container replacement`

## 17.12.2026 — Etappe 4, inklusive Enddaten und gemessene Tachodifferenz
- Bestätigte Intervalle wechseln erst nach dem letzten möglichen Tag ihrer erfassten Enddatumspräzision auf beendet. Gemessene Tachodifferenz aus zwei optionalen nicht negativen Ständen als reine Domänenberechnung umgesetzt; fehlende Stände ergeben einen unbekannten Wert, rückläufige Stände einen Warnhinweis ohne negative Strecke. Die Behandlung manueller Strecken/Korrekturkonflikte folgt nach Review-Punkt 9.
- Release-Build (0 Warnungen, 0 Fehler), alle 38 Unit-Tests (vier neue Fälle für Tages-, Monats- und Jahresende, offene Intervalle sowie optionale, rückläufige und negative Kilometerstände) bestanden. Der zuletzt vollständig ausgeführte Integrationsteststand beträgt 121 bestandene Tests.
- Commit: `feat: calculate measured mileage and inclusive interval ends`

## 17.12.2026 — Etappe 7, reale Sicherungs- und Rücksicherungsprüfung
- Die bereits bestätigte Backup-/Restore-Regel aus Review-Punkt 13 mit PostgreSQL 16 überprüft: `pg_dump` erzeugt ein Custom-Archiv der isolierten Testdatenbank, `pg_restore` übernimmt es mit der eingeschränkten Anwendungsrolle in eine zweite leere Datenbank. Die Archivdatei wird ausschließlich im kurzlebigen PostgreSQL-Testcontainer gespeichert und anschließend gelöscht. Datenbank-Schlüsselring und Sitzung vorhanden; nach der ausdrücklich vorgesehenen Session-Invalidierung wird das alte Cookie abgelehnt. Eine erneute echte Keycloak-Anmeldung erhält lokale Benutzer-ID und gespeicherte Sprache. Die Ausgangsdatenbank bleibt zugänglich.
- Release-Build (0 Warnungen, 0 Fehler), der neue Backup-/Restore-Test einzeln und alle 160 Tests der vollständigen Suite mit aktivem Containerwechsel-Test bestanden. Das erprobte Sicherungs-/Restore-Verfahren und die erforderlichen Datenbank-/TEMPORARY-Rechte sind in DELIVERY.md dokumentiert. Die endgültige Backup-Abnahme mit Fahrzeug-, Katalog- und Bilddaten folgt nach deren Umsetzung.
- Commit: `feat: verify database restore and session invalidation`

## 17.12.2026 — Etappe 7, drei separat geprüfte Compose-Varianten
- Die bereits bestätigten Produktionsvorlagen `compose.yaml` für eine vorhandene PostgreSQL-Instanz und `compose.standalone.yaml` mit eigener PostgreSQL-16-Instanz, persistentem Datenvolume, Healthcheck und getrenntem Bootstrap-/Anwendungsbenutzer ergänzt. Beide verwenden das über `CARTRACK_IMAGE` konfigurierte CarTrack-Image, eine externe Keycloak-Konfiguration und eine öffentliche HTTPS-Origin hinter dem Reverse Proxy. `.env.example` dokumentiert Platzhalter und freigegebene Konfiguration. Der interne HTTP-Bind-Host ist standardmäßig Loopback und konfigurierbar.
- Aktuelles ARM64-Single-Image mit bestätigten Basis-Images erfolgreich gebaut. Beide Produktionsvorlagen mit fiktiven Auth-Werten und demselben eigens für diese Prüfung angelegten PostgreSQL-Server tatsächlich gestartet: Bereitschaft HTTP 200, anonyme API HTTP 401, alle drei Migrationen vorhanden, eingeschränkte Anwendungsrolle verifiziert. Die externe Variante nutzte den zuvor isoliert initialisierten DB-Server als vorhandene Instanz; kein Datenbankdienst oder Datenvolume in der externen App-Konfiguration. Auch die aktuelle `compose.test.yaml` mit fiktiven Werten separat gebaut und gestartet: Bereitschaft HTTP 200, anonyme API HTTP 401, drei Migrationen. Temporäre Container, Netzwerke und Volumes vollständig entfernt, bestehende persönliche Vorschau weiterhin HTTP 200. Die Vorlagen enthalten keine Zugangsdaten, das lokale Image wurde nicht veröffentlicht.
- Commit: `feat: add verified production Compose variants`

## 17.12.2026 — Etappe 7, Versions- und Commit-Metadaten im Container
- Docker-Build und Test-Compose akzeptieren optionale Versions- und Commit-Angaben, die .NET beim Publish in die Assembly-Metadaten übernimmt. Der vorhandene Admin-Endpunkt meldet die Build-Version und den vollständigen Git-Hash; ohne Angaben bleibt die Entwicklungsversion 0.1.0 und der Commit unbekannt. README und DELIVERY dokumentieren beide Fälle und den erweiterten Containerwechsel-Test.
- Zwei lokale ARM64-Single-Images gebaut: einmal mit fiktiver Testversion 0.2.3 und fiktiver 40-stelliger Revision, einmal ohne Build-Argumente. In beiden Fällen Release-Build (0 Warnungen, 0 Fehler) und jeweils alle 160 .NET-Tests bestanden. Der echte Keycloak-Login und die Admin-Statusabfrage in jeweils zwei aufeinanderfolgenden Containern bestätigten die erwartete Version, Revision bzw. `null` und gesunde Datenbank. Keine Veröffentlichung.
- Commit: `feat: embed container build metadata`

## 17.12.2026 — Etappe 3, durchgängiger Test bis zum PostgreSQL-Staging
- Fiktive, miteinander verknüpfte CSV-Tabellen als geprüftes Manifest und Archiv über den MeterApp-Downloadpfad geladen. In einer realen PostgreSQL-16-Testdatenbank mit der eingeschränkten Rolle und beiden Importsperren zuerst eine fehlerhafte Quellreferenz über den FK abgelehnt und die Staging-Transaktion zurückgerollt. Ein anschließender Versuch mit gültigem Archiv verarbeitet alle sechs Kernressourcen und liefert über ihre Beziehungen Hersteller, Modell, Typ, Modelljahr und Quellen-/Lizenztext einschließlich großer externer Schlüssel, Umlauten und quotiertem Komma.
- Release-Build (0 Warnungen, 0 Fehler), alle 161 .NET-Tests inklusive des neuen Tests und des aktivierten Containerwechsel-Tests bestanden. Der dauerhafte Identity-Graph und Delta-Abgleich benötigen weiterhin die Katalogentscheidungen. Die Fragen nach Review-Punkt 5 (gleichzeitige Änderungen) und 8 (Zeitzone und Datumsgrenzen) sind in DECISIONS.md als offene Vorschläge festgehalten.
- Commit: `feat: verify catalog staging pipeline`

## 17.12.2026 — Etappe 5, erste Admin-Statusanzeige
- Rollenabhängige Admin-Komponente in der bestehenden React-Oberfläche zeigt den bestätigten Systemstatus-Endpunkt mit Anwendungsversion, vollständigem Git-Commit bzw. unbekanntem Commit sowie lokalisiertem Datenbankstatus an. Lade- und Fehlerzustände, Wiederholung und manuelles Aktualisieren enthalten; bei HTTP 401/403 verschwinden Status und vorherige Daten aus der Oberfläche. Ein normales Benutzerkonto fordert den Admin-Endpunkt nicht an. Die weitere Administration und Navigation folgen mit Katalog- und Fachfunktionen.
- Bun-Typecheck, alle 13 Frontend-Tests (vier neue Fälle für Admin-Status, fehlende Rolle, Wiederholung/Aktualisieren und entzogene Berechtigung) und Produktionsbuild erfolgreich. Die serverseitige Admin-Autorisierung und die Build-Metadaten wurden bereits separat mit echtem Keycloak und Anwendungscontainern geprüft. Die letzte vollständige .NET-Suite umfasst 161 bestandene Tests.
- Commit: `feat: display localized admin system status`

## 17.12.2026 — Freigabe des vollständigen Katalogimports und fachlicher Regeln
- Nutzer hat alle 16 belegten MeterApp-Ressourcen, Quellen-/Lizenzbelege und die Attribution in App und README sowie Review-Punkte 5, 8 und 10 vollständig bestätigt. DECISIONS, REVIEW, CATALOG-SYNC, ARCHITECTURE, PRODUCT und DATA-MODEL entsprechend aktualisiert. Die Quellenangabe steht in der README; die App-Attribution folgt im Implementierungsslice.
- Konkrete Keycloak-Anleitung für bestehenden Realm, vertraulichen Client, PKCE, Redirect-URIs, Client-Rollen, Audience-Mapper und lokale `.env.test` ergänzt. Einstellungen mit dem bereits getesteten Keycloak-Realm und der offiziellen Keycloak-Dokumentation abgeglichen. Die persönliche Vorschau benötigt noch die tatsächlichen Zugangsdaten in der lokalen Konfiguration.
- Dokumentationsdiff und Links geprüft. Keine Laufzeitänderung.
- Commit: `chore: confirm full catalog and history rules`

## 17.12.2026 — Etappe 3, vollständiges Manifest für den Identity-Graphen
- Manifestprüfung vom Kernkatalog auf alle 16 bestätigten MeterApp-Ressourcen erweitert. Fehlende Identity-, Markt- und Evidenzressourcen, inkompatible Schlüssel und Feldtypen sowie unbekannte Tabellen oder Spalten werden abgelehnt. Bekannte optionale Felder dürfen fehlen. Testfixtures entsprechend erweitert.
- Release-Build (0 Warnungen, 0 Fehler), alle 169 .NET-Tests inklusive acht neuer Manifest-Fehlerfälle und aktivem Containerwechsel-Test bestanden. Die echten bereits lokal geprüften Releases v2.154.0 und v2.155.0 erneut mit Produktionsparser entpackt und vollständig gelesen: jeweils 16 kompatible Schemata, 564.287 bzw. 564.354 CSV-Zeilen. Die vollständige relationale Übernahme folgt im nächsten Slice.
- Commit: `feat: validate full MeterApp graph schema`

## 17.12.2026 — Etappe 2, lokale Keycloak-Vorschau und bereinigte Fehlerdiagnose
- Externe Keycloak-Konfiguration lokal vom Betreiber ergänzt. Die Vorschau im bestehenden Test-Compose-Projekt erfolgreich neu gebaut und mit erhaltener Testdatenbank gestartet. SPA, Liveness, Readiness HTTP 200, anonyme API HTTP 401, OIDC-Weiterleitung zum konfigurierten Realm und Client erfolgreich. Der externe Keycloak akzeptierte die Pushed Authorization Request; lokale Anmeldeprüfung erreichte den Callback. Die erste Anmeldung scheiterte am fehlenden CarTrack-Client in der Access-Token-Audience. Betreiber hat die Anleitung zur Korrektur des Audience-Mappers erhalten. Bis zum erneuten Anmeldeversuch bleibt die persönliche Login-Abnahme offen.
- Interne Fehlerdiagnose unterscheidet Validierungsfehler, nicht übereinstimmenden Issuer bzw. Identität, falsche Authorized Party und fehlende Client-Rolle. Ausschließlich feste Meldungen und Exception-Typen ohne Token, Claimwerte oder Fehlermeldungsdetails. HTTP-Verhalten und Authentifizierungsregeln bleiben gemäß bestätigter Spezifikation. Troubleshooting in DELIVERY.md ergänzt.
- Release-Build (0 Warnungen, 0 Fehler), alle 169 .NET-Tests bestanden. Reale Keycloak-Tests prüfen die fehlende Audience, fehlende Client-Rollen und dass das ausgegebene Log den Access-Token nicht enthält.
- Commit: `fix: diagnose rejected Keycloak access tokens`

## 17.12.2026 — Etappe 2, bestätigte persönliche Vorschau-Anmeldung
- Betreiber hat den expliziten Audience-Mapper des vorhandenen Keycloak-Clients korrigiert und die erfolgreiche Anmeldung über die laufende lokale Vorschau bestätigt. Die lokale Konfigurationsfrage ist damit erledigt. Die tatsächlichen Client-Secrets und personenbezogenen Tokeninhalte bleiben außerhalb des Repositories. Start/Health/Redirect wurden zuvor von Codex geprüft; der abschließende Browser-Login wurde vom Betreiber bestätigt.
- Commit: `chore: record successful Keycloak preview login`

## 17.12.2026 — Etappe 3, vollständiges Mapping des Identity-Graphen
- Alle 16 Ressourcen über das bestehende lazy CSV-Mapping auf anwendungsinterne Staging-Datensätze abgebildet. Marktzuordnungen, überprüfte Märkte, Marktangebote, Identitäten, Links, Identitäts- und Herstelleraliase, visuelle Kompatibilitätsregeln und Evidenz enthalten die verifizierten Originalfelder. Strukturierte Felder als JSON-Arrays mit Text- bzw. 64-Bit-Integer-Elementen oder als JSON-Objekt validiert; fehlende Spalten, leere Werte und leere JSON-Arrays bleiben unterscheidbar. Keine Identitätsbeziehungen ergänzt oder erraten.
- Release-Build (0 Warnungen, 0 Fehler), alle 176 .NET-Tests inklusive sieben neuer Graph-/JSON-Fälle und aktivem Containerwechsel-Test bestanden. Die echten Releases v2.154.0 und v2.155.0 erneut vollständig mit dem neuen Reader gemappt: jeweils alle 16 Ressourcen mit 564.287 bzw. 564.354 Zeilen.
- Bei der Vorbereitung der relationalen Staging-Prüfung zeigen beide Referenzstände jeweils 27 Evidenzdatensätze mit einer in `sources` fehlenden externen `source_id`. Die Original-URL und der Belegtext sind vorhanden. Behandlung fehlender Quellmetadaten zur Bestätigung vorgelegt; keine erfundene Zuordnung. Die übrigen geprüften Graph-FKs einschließlich Evidenz-IDs, Modelljahren und Identity-Parent-Referenzen sind in beiden Ständen belegbar.
- Commit: `feat: map complete MeterApp identity graph`

## 17.12.2026 — Etappe 5, sichtbare Katalogattribution
- Die zweisprachige App zeigt die bestätigte Attribution für MeterApp und Mitwirkende sowie CC BY 4.0 mit Links zur Kompilation und zu den ursprünglichen Quellenbedingungen des verifizierten Referenzstands v2.155.0. Lokale Verarbeitung und ursprüngliche Quellenbedingungen werden genannt. Die Anzeige des tatsächlich angewandten Release- und Quellenstands folgt mit der persistenten Importhistorie.
- Bun-Typecheck, alle 14 Frontend-Tests (ein neuer Test für deutsche und englische Attribution und Links) sowie Produktionsbuild erfolgreich. Die README enthält die bestätigte Attribution bereits.
- Commit: `feat: display localized catalog attribution`

## 18.12.2026 — Etappe 3, Markt-Staging in PostgreSQL
- Den Stagingvertrag in CarTrack.Application auf Kern- und Marktressourcen erweitert und den vorhandenen Persistence-Dienst entsprechend benannt. Vier weitere temporäre Tabellen für Modelljahrmärkte, überprüfte Hersteller, Marktlinien und Marktangebote. Primärschlüssel und belegte Fremdschlüssel mit 64-Bit-externen IDs werden in PostgreSQL geprüft. Strukturierte optionale Werte bleiben erhalten. Alle COPY-Operationen verwenden weiterhin dieselbe gesperrte Datenbankverbindung und Importtransaktion.
- Release-Build (0 Warnungen, 0 Fehler), alle 182 .NET-Tests inklusive sechs neuer PostgreSQL-Fälle bestanden. Marktzuordnungen und Originalbedingungen geprüft; doppelte und nicht referenzierbare Zeilen rollen Kern- und Markt-Staging zurück, erneuter Versuch gelingt. Die Entscheidung zur Behandlung fehlender Evidenz-Quellmetadaten ist in DECISIONS.md offen dokumentiert.
- Commit: `feat: stage MeterApp market records`

## 18.12.2026 — Etappe 3, Identity-Graph-Staging in PostgreSQL
- Fünf weitere temporäre Tabellen für Identitäten, Links, Identitäts- und Herstelleraliase sowie visuelle Kompatibilitätsregeln. Originalfelder und strukturierte Gültigkeitsbedingungen bleiben erhalten. Identitäts-, Hersteller-, Typ- und Modelljahrreferenzen sind durch geprüfte Fremdschlüssel abgesichert. Parent-Beziehungen nach vollständigem COPY unabhängig von der CSV-Reihenfolge geprüft, fehlende Parents und Zyklen abgelehnt. Die abschließende Evidenz-Quellenentscheidung betrifft weiterhin die sechzehnte Tabelle und die Evidenz-FK-Auflösung.
- Release-Build (0 Warnungen, 0 Fehler), alle 194 .NET-Tests mit elf neuen synthetischen Fällen und aktiviertem zusätzlichen Referenzarchivtest bestanden. Das reale v2.155.0-Referenzarchiv wurde in 15 temporäre PostgreSQL-Tabellen kopiert und jede Zeilenanzahl gegen das Manifest geprüft; der isolierte Test dauerte 6,7 Sekunden. Rollback bei ungültigen Identity-Referenzen und anschließend erfolgreicher Retry verifiziert. README dokumentiert die optionale Wiederholung mit `CARTRACK_TEST_METERAPP_SNAPSHOT`.
- Commit: `feat: stage MeterApp identity relationships`

## 18.12.2026 — Etappe 3, dauerhafte Kernkatalogtabellen
- Nach der bestätigten Entscheidung typisierte externe Provider-Schlüssel und interne UUIDv7 für sechs dauerhafte Kernkatalogentitäten umgesetzt. Migration `AddCoreCatalog` legt Tabellen `CatalogSources`, `CatalogVehicleTypes`, `CatalogManufacturers`, `CatalogModels`, `CatalogModelYears`, `CatalogModelYearSources` in `public` an. Eindeutige Indizes auf Provider und externe Schlüssel, zusammengesetzte direkte FKs sichern Provider-/Schlüsselkonsistenz, keine Cascade-Löschung. Aktivstatus und SHA-256-ContentHash für den folgenden Delta-Abgleich sowie Original-Quellenfelder vorhanden.
- Release-Build (0 Warnungen, 0 Fehler), `dotnet ef migrations has-pending-model-changes` meldet keine offenen Modelländerungen. Aktuelles ARM64-Single-Image einschließlich 14 Frontend-Tests gebaut; alle 201 .NET-Tests mit echter PostgreSQL-Migration, Referenzarchiv und neuem Containerwechsel-Image bestanden. Sieben neue Tests prüfen UUIDv7, gleichnamige externe Schlüssel über Provider und Fahrzeugtypen, lesbare stillgelegte Referenzen und Ablehnung von falschen FKs, Duplikaten und ungültigem Hash. Dauerhafter Import und automatische Aktualisierung folgen.
- Commit: `feat: persist core catalog identities`

## 18.12.2026 — Etappe 3, permanente Marktinformationen
- Migration `AddCatalogMarkets` ergänzt vier dauerhafte Tabellen `CatalogModelYearMarkets`, `CatalogReviewedMakes`, `CatalogMarketLines` und `CatalogMarketOffers` in `public`. Typisierte Provider- und zusammengesetzte externe Schlüssel sind eindeutig; direkte FKs sichern dieselbe Hersteller-/Modelljahridentität über interne und externe Schlüssel. Originale Marktbedingungen, Aktivstatus und ContentHash erhalten.
- Release-Build (0 Warnungen, 0 Fehler), EF-Modell ohne offene Änderungen; neues ARM64-Single-Image gebaut. Alle 207 .NET-Tests mit aktivem Referenzarchiv- und Containerwechsel-Test bestanden. Sechs neue PostgreSQL-Fälle prüfen getrennte Provider, UUIDv7, unveränderte Marktbedingungen nach Stilllegung und Ablehnung konkurrierender Duplikate bzw. fehlerhafter Referenzen.
- Commit: `feat: persist catalog market records`

## 18.12.2026 — Etappe 3, persistenter Identity-Graph
- Migration `AddCatalogIdentities` ergänzt fünf dauerhafte Tabellen `CatalogIdentities`, `CatalogIdentityLinks`, `CatalogIdentityAliases`, `CatalogMakeAliases`, `CatalogVisualCompatibility`. Jede besitzt UUIDv7, bestätigte Provider-Schlüssel, Aktivstatus und ContentHash. Direkte FKs prüfen Hersteller, Typ, Modelljahr, parent-interne und parent-externe Identität sowie Alias- und Kompatibilitätsbeziehungen. Root-Identitäten bewahren leere bzw. unbekannte Parent-Angaben; aufgelöste Parents müssen konsistent sein. Originale Quellen-ID-Arrays verbleiben in den Graphdatensätzen bis zur abschließenden Evidenz-FK-Auflösung.
- Release-Build (0 Warnungen, 0 Fehler), EF-Modell ohne offene Änderungen; neues ARM64-Single-Image gebaut. Alle 215 .NET-Tests inklusive echtem MeterApp-Referenzarchiv und Containerwechsel bestanden. Acht neue PostgreSQL-Tests prüfen lesbare stillgelegte Hierarchien, UUIDv7, doppelte Schlüssel, fehlende Parent-Auflösung und abweichende Referenzen.
- Commit: `feat: persist catalog identity graph`

## 18.12.2026 — Etappe 3, Evidenz und vollständiges Staging
- Nutzerfreigabe zur Quelllücke umgesetzt und dokumentiert: Belege behalten Original-Quell-ID, URL und Text, aufgelöste Referenz nullable, fehlende Metadaten explizit erkennbar. Migration `AddCatalogEvidence` ergänzt die sechzehnte dauerhafte Tabelle mit UUIDv7, Provider-Schlüssel und optionaler zusammengesetzter Quellen-FK. Spätere Auflösung ohne Austausch der Evidenz-UUID geprüft.
- Vollständiger Staging-Einstieg verarbeitet alle 16 Ressourcen in derselben gesperrten Transaktion. Evidenz-IDs aus Identitäten, Links, beiden Aliasarten und Kompatibilitätsregeln werden gegen die Evidenztabelle geprüft; echte Quelllücken werden erhalten und gezählt. Doppelte Evidenz und nicht auflösbare Evidenzreferenzen führen zum Rollback.
- Release-Build (0 Warnungen, 0 Fehler), EF-Modell ohne offene Änderungen; neues ARM64-Single-Image gebaut. Alle 224 .NET-Tests inklusive neun neuer Fälle bestanden. Gegen das echte v2.155.0-Referenzarchiv wurden alle 16 Staging-Tabellen mit zusammen 564.354 Zeilen geprüft, einschließlich Erhalt der 27 Evidenz-Quelllücken. Der Referenztest dauerte 5,7 Sekunden. Dauerhafter Merge und Anzeige der tatsächlich fehlenden Metadaten folgen.
- Commit: `feat: preserve complete catalog evidence`

## 18.12.2026 — Etappe 3, transaktionaler Delta-Abgleich des Kernkatalogs
- Alle Staging-Zeilen erhalten eine interne UUIDv7 als Kandidat für neue persistente Datensätze. Der Delta-Dienst normalisiert die sechs Kernressourcen in derselben gesperrten Importtransaktion, löst direkte FKs auf und berechnet kanonische SHA-256-Hashes mit PostgreSQL-Bordmitteln ohne Extensions. JSON-Formatierung wird kanonisiert; fehlende Werte und leere Zellen bleiben unterscheidbar. Einfügen, Ändern, Reaktivieren, Stilllegen und unverändert zählen eindeutig. Identische Daten erhalten keinen UPDATE-Schreibzugriff; bestehende UUIDs bleiben erhalten.
- Vor Datenänderungen vollständige Kerndaten und Quellenbezüge für jedes Modelljahr prüfen, danach getrennte Entfallschutzgruppen und externe Modellschlüssel mit unerwartet anderem Hersteller ablehnen. Bei Konflikten bleibt der bisherige Katalog erhalten.
- Release-Build (0 Warnungen, 0 Fehler), alle 229 .NET-Tests inklusive fünf neuer Delta-Fälle und explizitem Referenz-/Containerwechsel-Test bestanden. Das echte v2.155.0-Referenzarchiv mit sämtlichen 16 Staging-Ressourcen erstmals in sechs dauerhafte Kerntabellen (549.306 Zeilen) übernommen und Insert-Statistiken geprüft. Der Referenztest dauerte 13,3 Sekunden. Wiederholung, unveränderte PostgreSQL-`xmin`, Update, Retirement, Reaktivierung mit derselben UUID, Provider-Isolation und vollständiger Rollback bei Grenzverletzung oder Identitätskonflikt getestet. Weitere zehn Ressourcen, persistente Importhistorie und BackgroundService folgen.
- Commit: `feat: apply core catalog deltas`

## 18.12.2026 — Etappe 3, vollständiger Graph-Delta-Abgleich
- Der Importabgleich verarbeitet alle 16 Ressourcen in derselben PostgreSQL-Transaktion. Marktinformationen, Identity-Hierarchien, Links, Aliase, Kompatibilitätsregeln und Evidenz erhalten UUIDv7 beim ersten Einfügen; Inhalt, Lebenszyklus und Referenzen werden konsistent aktualisiert. Quellen-FKs können ohne Änderung der Evidenz-ID aufgelöst werden, sobald belegte Quellen erscheinen. Bereits bekannte, später stillgelegte Quellen bleiben für Attribution referenzierbar. Ein unverändert gelieferter Snapshot schreibt keine fachlichen Änderungen; unerwartete Wiederverwendung einer Identity-ID für einen anderen Typ, Hersteller oder Identity-Kind wird abgelehnt.
- Release-Build (0 Warnungen, 0 Fehler), alle 233 .NET-Tests inklusive beider aktivierten echten Referenztests und Containerwechsel bestanden. Der reale Erstimport v2.155.0 übernahm alle 564.354 Zeilen mit 27 Evidenz-Quelllücken. Realer Wechsel v2.154.0 → v2.155.0: vier neue und zwei aktualisierte Modelle, je 21 neue Modelljahr-, Markt- und Quellenzuordnungsdatensätze, interne IDs erhalten. Erneute Übernahme desselben Releases ausschließlich unveränderte Datensätze. Drei neue synthetische Tests prüfen spätere Quellenauflösung, Retirement/Reaktivierung, Identity-Konflikte und vollständigen Rollback bei gezieltem Fehler im letzten Graph-Merge.
- Nutzer delegiert die API-Routengestaltung und bestätigt 60 Sekunden konfigurierbaren Sperr-Retry. Beide Antworten in DECISIONS festgehalten; BackgroundService, persistente Importhistorie und Status-API folgen.
- Commit: `feat: apply complete catalog graph deltas`

## 18.12.2026 — Etappe 3, kurze Datenbankphasen und Sperr-Retry
- Der Import kann die gemeinsame Schemasperre nach einer abgeschlossenen kurzen Datenbankphase freigeben, während die separate Importsperre erhalten bleibt. Vor erneutem Datenbankzugriff wird die Schemakompatibilität erneut geprüft. Bei aktiver Transaktion ist die vorzeitige Freigabe gesperrt.
- Bestätigtes `CatalogSync__LockRetryDelay` mit 60 Sekunden Standardwert, positiver Optionsvalidierung und Unterstützung in den Produktions-Compose-Dateien umgesetzt. Die Fehlerfolge bleibt bei Sperrkonflikten unverändert und bereits bestehende längere Backoff-Zeiten werden nicht verkürzt.
- Release-Build (0 Warnungen, 0 Fehler), alle 235 .NET-Tests inklusive beider Referenzarchivprüfungen und Containerwechsel bestanden. Neue Tests prüfen reale Sperrfreigabe/Reentry/Schemaveränderung sowie Zeitplan mit kontrollierter Uhr. Beide Produktions-Compose-Konfigurationen übergaben eine fiktive benutzerdefinierte Retry-Zeit von 20 Sekunden korrekt.
- Commit: `feat: retry occupied catalog locks safely`

## 18.12.2026 — Etappe 3, persistenter Importzustand und Historie
- Migration `AddCatalogSyncHistory` ergänzt `CatalogProviderStates` und `CatalogSyncRuns` in `public`. Zuletzt gesehenes und erfolgreich angewandtes Release mit IDs, Tag, Asset-IDs, Größen und Digests getrennt gespeichert. ETag, zuletzt geprüfter Stand, erfolgreicher Prüf-/Anwendungszeitpunkt, nächste Fälligkeit, Fehlerfolge und fehlende Evidenz-Quellmetadaten erhalten. HTTP 304 ohne beobachteten Stand ist ungültig; nach fehlgeschlagenem Import bleibt unveränderte Metadata weiterhin importpflichtig. Angewandte Digests müssen mit belegten Release-Digests übereinstimmen.
- Importläufe besitzen UUIDv7, Trigger, Status, Zeitpunkte, Release, Delta-Statistiken und bereinigte Fehlerkategorien. Persistenzvertrag in Application, Änderungen nur unter aktiver Datenbankphase. Unter neuer Importsperre lassen sich zuvor unterbrochene Läufe schließen; Historie ist stabil sortiert und paginierbar. Der eigentliche Job wird im nächsten Schritt an diese Persistenz angebunden.
- Release-Build (0 Warnungen, 0 Fehler), EF-Modell ohne offene Änderungen; neues ARM64-Single-Image gebaut. Alle 238 .NET-Tests inklusive beider Referenzarchivtests und Containerwechsel bestanden. Drei neue Tests prüfen fehlgeschlagenen Folgeimport, Neustart und HTTP-304-Wiederholung, echte persistierte Historie und sichere Beendigung unterbrochener Läufe sowie Ablehnung ungeprüfter Digests.
- Commit: `feat: persist catalog sync history and release state`

## 18.12.2026 — Etappe 3, durchgängiger ausführbarer Katalogimportjob
- Scoped Importjob verbindet die bestätigten Sperren, persistente Release-/Run-Metadaten, GitHub-ETag-Prüfung, verifizierten Download, vollständiges Staging und Delta-Merge. Der Provider-Schlüssel ist der kleingeschriebene konfigurierte GitHub-Repositoryname. Nach erfolgreicher kurzer Datenbankphase wird die gemeinsame Sperre während des Downloads freigegeben; nach Erwerb erneut Schema und bei geplanten Läufen Persistenz-Fälligkeit geprüft. Delta, angewandte Version, Zeitplan und Erfolgsstatistik werden gemeinsam in einer Transaktion gespeichert.
- Bei Fehlern den zurückgerollten EF-Status verwerfen, vorhandene Run-/Provider-Zeilen erneut lesen und bereinigtes Ergebnis separat speichern. Verlorene Commit-Antworten können anhand des gespeicherten Run-Status erkannt werden. Bei nicht erreichbarer Datenbank erfolgt lokale Wiederholung; bei belegter Sperre keine höhere Fehlerfolge. Eine noch nicht abschließbare Running-Zeile wird beim nächsten exklusiven Import als unterbrochen geschlossen. Logs enthalten Status, validiertes Release, Dauer, Zähler und Fehlerkategorien ohne externe URLs oder Geheimnisse.
- Release-Build (0 Warnungen, 0 Fehler), alle 243 .NET-Tests inklusive beider echter Referenzarchivtests und Containerwechsel bestanden. Fünf neue durchgängige Jobtests mit fiktivem GitHub und echter PostgreSQL-Datenbank prüfen Erstimport, HTTP 304 ohne erneuten Download, Retry einer fehlgeschlagenen Version trotz HTTP 304, ausgetauschtes Asset, parallele Importe, Schemasperre während Download, Abbruch und Rate-Limit-Backoff. Der Job ist in DI registriert; automatischer BackgroundService und API-Routen folgen.
- Commit: `feat: execute transactional catalog import jobs`

## 18.12.2026 — Etappe 3, integrierter BackgroundService
- Der Host startet den Katalogdienst nach den Datenbankmigrationen. Automatische Fälligkeit folgt persistiertem Providerzustand, lokale Wiederholzeiten überbrücken temporäre Fehler ohne Datenbankzugriff. Manuelle Anforderungen wecken denselben Worker auch bei deaktiviertem automatischem Abgleich. Pro Lauf eigener DI-Scope; lokale Koordination und PostgreSQL-Sperre verhindern parallele Importe. Fälligkeit nach Erwerb der Sperren erneut geprüft.
- Release-Build (0 Warnungen, 0 Fehler), ARM64-Single-Image gebaut; alle 246 .NET-Tests inklusive beider echter Referenzarchivtests und Containerwechsel bestanden. Drei neue realitätsnahe Tests prüfen Readiness während Download, manuelle Ausführung bei deaktiviertem Zeitplan sowie Abbruch und HTTP-304-Wiederholung beim Neustart. Status-API und Oberfläche folgen.
- Commit: `feat: run catalog imports in background`

## 18.12.2026 — Etappe 3, Modulgrenzen der Importorchestrierung
- Importjob nach `CarTrack.VehicleCatalog` verschoben. Die Katalogpersistenz stellt die gesperrte Datenbankphase und Transaktionen über konkrete Application-Ports bereit; MeterApp implementiert den Snapshot-Provider-Vertrag des Katalogmoduls. Der Host registriert die Implementierungen, Worker und Optionen. Die vorhandene Microsoft-Logging-Abstraktion (10.0.16) wird im Katalogmodul direkt referenziert; keine Versionsänderung der vorhandenen Abhängigkeiten.
- Im ersten vollständigen Testlauf bestand ein Neustarttest wegen unterschiedlich erzeugter TAR-Dateizeitstempel bei derselben fiktiven Release-ID nicht. Fiktive Archive erhalten jetzt feste Zeitstempel. Locked Restore, Release-Build (0 Warnungen, 0 Fehler) und vollständige Wiederholung mit allen 246 .NET-Tests inklusive echter Referenzen und Containerwechsel erfolgreich.
- Commit: `refactor: isolate catalog import orchestration`

## 18.12.2026 — Etappe 3, Katalogstatus und rollenabhängige Import-API
- Zugelassene Nutzer sehen ausschließlich den erfolgreich angewandten Release-Stand, Zeitpunkte, Anzahl der fehlenden Evidenz-Quellmetadaten und den passenden Lizenzlink. Administratoren mit beiden Client-Rollen können den Worker per CSRF-geschütztem POST auslösen und seine paginierte, bereinigte Historie lesen. Routen in CATALOG-SYNC dokumentiert. Mehrfachanforderung wird mit HTTP 409 quittiert; HTTP 202 erst bei tatsächlicher Annahme.
- Release-Build (0 Warnungen, 0 Fehler), alle 247 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Reale Keycloak-Rollentests erweitert; neuer End-to-End-API-Test mit fiktivem GitHub und echter PostgreSQL-Datenbank prüft Status vor Erstimport, CSRF/Rollen, manuellen Start, parallelen Konflikt, sichtbaren angewandten Release, Lizenzlink, Quelllücken, fehlerhaften Folgeimport und Pagination.
- Commit: `feat: expose catalog status and import controls`

## 18.12.2026 — Etappe 3/5, lokale Katalogstatusanzeige
- Angemeldete Nutzer sehen den aktuellen angewandten Release-Stand, Import- und letzten erfolgreichen Prüfzeitpunkt mit lokalisierten Formaten, den passenden Quellen-/Lizenzlink sowie die Anzahl der Belege mit fehlenden Quellenmetadaten. Vor Erstimport, bei Ausfall und bei entzogener Berechtigung gibt es entsprechende Anzeigezustände; manuelle Aktualisierung möglich.
- Bun TypeScript-Typecheck, alle 15 Frontend-Tests (ein neuer Katalogstatus-Fall) und Produktionsbuild erfolgreich. Frontend-Test prüft normalen Nutzer ohne Admin-Anfragen, leeren Katalog, Aktualisierung auf ein fiktives Release und dessen korrekten Lizenzlink. Testmocks auf Routen umgestellt, um parallele authentifizierte Abfragen zuverlässig abzubilden.
- Commit: `feat: display applied catalog status`

## 18.12.2026 — Etappe 5, Administrationsoberfläche für Katalogimporte
- Rollenabhängiger Importbereich mit CSRF-geschütztem manuellem Start, Annahme-/Sperrkonflikt-Feedback, paginierter Historie und automatischer Aktualisierung eines angezeigten laufenden Imports. Datenstand im Nutzerbereich wird bei neuem abgeschlossenen Lauf aktualisiert. Zeitpunkte, Trigger, Status, Delta-Zähler, Fehlerkategorien und geprüfte Entfallschutzdetails sind in Deutsch und Englisch aufbereitet. Bei Zugriffsentzug wird die Anzeige ausgeblendet.
- Bun TypeScript-Typecheck, alle 17 Frontend-Tests und Produktionsbuild erfolgreich. Zwei neue Komponententests prüfen CSRF-Header beim Start, aktualisierten Release-Stand, Importhistorie, Sperrkonflikt, lokalisierte Entfallschutzdetails und Pagination. Keine neuen Frontend-Abhängigkeiten.
- Commit: `feat: add catalog import administration`

## 18.12.2026 — Etappe 3, Echtimport in der lokalen Vorschau
- Neues ARM64-Gesamtimage aus dem aktuellen Repository erfolgreich gebaut. Das alte Image für einen möglichen Rollback lokal markiert. Bestehende Testanwendung gestoppt, Datenbank als geschütztes Custom-Archiv außerhalb von Git gesichert, Archivliste geprüft und vollständige Wiederherstellung unter der eingeschränkten Anwendungsrolle in neuer separater Datenbank ausgeführt. Dort alte Sitzungen invalidiert, die drei bisherigen Migrationen und Readiness mit altem Image verifiziert. Nur eigens angelegte Restore-Ressourcen danach entfernt; Sicherung lokal geschützt aufbewahrt.
- Lokale Vorschau mit existierender Datenbank und bestätigter Keycloak-Konfiguration neu gestartet. Acht Migrationen vorhanden, `/`, `/health/ready` HTTP 200, anonymer Katalogstatus HTTP 401. Der automatische BackgroundService importierte das tatsächlich von GitHub gelieferte stabile Release v2.165.0: 565.494 Datensätze eingefügt, 27 Evidenz-Quelllücken, keine Fehlerfolge. Nächste automatische Prüfung nach 24 Stunden. Betrieb des vollständigen lokalen Imports damit bestätigt; Such-API und private Fahrzeughistorie folgen.
- Commit: `chore: record live catalog preview validation`

## 18.12.2026 — Etappe 3, Modell- und Identity-Detailabfrage
- Zugelassene Nutzer können ein Katalogmodell anhand seiner internen UUID laden. Offizieller Hersteller, Modell, Typ, explizite Modelljahre, verknüpfte Identitäten und ihre belegte Hierarchie werden auf einem konsistenten PostgreSQL-Snapshot gelesen. Generationen/Visuals aus dem belegten Teilgraphen bleiben mit eigener Jahresbasis, Originalbedingungen, Baureihencodes, Parent-ID und direkten Modelljahrbezügen erhalten. Unverbundene Geschwister werden nicht automatisch zugeordnet. Stillgelegte Einträge bleiben lesbar, während die Auswahl aktiver Identitäten die aktiven Bezüge berücksichtigt.
- Release-Build (0 Warnungen, 0 Fehler), alle 248 .NET-Tests inklusive beider Referenzarchivprüfungen und Containerwechsel bestanden. PostgreSQL-Detailtest prüft Modelljahre, direkte Zuordnung, Generation, Facelift, fehlende Jahresangaben, stillgelegte Optionen und isolierte Geschwister. Realer Keycloak-API-Test erweitert um geschützten Detailabruf nach Erstimport. Persönliche Typfilter-Entscheidung noch ausstehend; Suche und Einstellungen folgen.
- Commit: `feat: read catalog model identity details`

## 18.12.2026 — Etappe 3, lokale EF-Core-Katalogsuche
- Der Katalogsuchdienst kombiniert alle per Leerraum getrennten Teilbegriffe über offizielle Hersteller-/Modellnamen und aktive belegte Aliase. PostgreSQL-ILIKE behandelt Groß-/Kleinschreibung unabhängig; `%`, `_` und Backslash als Benutzereingaben werden literal gesucht. Aktive Fahrzeugtypen, Hersteller, Modell-ID und Modelljahr schränken die Suchmenge ein. Treffer pro Modell bleiben eindeutig, vollständige exakte Treffer sowie exakte Einzelbegriffe stehen zuerst, danach stabile Sortierung über Hersteller, Modell und UUID. Kein Länderfilter und keine PostgreSQL-Extension. Gesamtzahl und Seite stammen aus demselben konsistenten Datenbankstand.
- Release-Build (0 Warnungen, 0 Fehler), alle 249 .NET-Tests inklusive beider Referenzarchivprüfungen und Containerwechsel bestanden. Der neue PostgreSQL-Suchtest prüft kombinierte Teilbegriffe, Hersteller- und Modellalias, exakte Treffer zuerst, Seitenwechsel, Typ-/Modell-/Jahresfilter, Stilllegung, Providergrenzen und Wildcard-Eingaben. Zusätzlich ergänzter und separat bestandener echter Referenztest v2.155.0: Suche `audi a4` liefert zuerst A4 und unterschiedliche stabile Modell-IDs auf beiden Seiten. Die Anbindung der Search-API folgt nach Bestätigung der persönlichen Typfilter-Speicherung.
- Commit: `feat: search active local catalog models`

## 18.12.2026 — Etappe 3, Quellen und Evidenz beim Detailabruf
- Modelljahr-Details enthalten die zugeordneten Originalquellen einschließlich Lizenz und Lebenszyklus. Die Identitätsoptionen und Modelljahr-Links verweisen auf eine deduplizierte Liste ihrer gespeicherten Evidenzbelege. Belege ohne aufgelöste Quellenmetadaten behalten Original-ID, Quell-ID, URL, Abrufdatum und Belegtext und sind durch `hasSourceMetadata` gekennzeichnet. Die Metadaten werden im selben konsistenten Katalogsnapshot gelesen und auch für stillgelegte Referenzen erhalten.
- Release-Build (0 Warnungen, 0 Fehler), alle 249 .NET-Tests inklusive beider Referenzarchivprüfungen, realer Suche und Containerwechsel bestanden. Der PostgreSQL-Detailtest prüft Modelljahr-Lizenz, direkte Identitäts- und Linkbelege, belegte und fehlende Quellenmetadaten. Die reale Keycloak-API-Prüfung bestätigt nullable Quellen beim importierten fiktiven Katalog.
- Commit: `feat: expose catalog source provenance`

## 18.12.2026 — Etappe 4, fachliche Kalenderbasis
- Bestätigte Anwendungszeitzone über `App__TimeZone` (Standard `Europe/Berlin`) konfigurierbar; bei ungültiger Zeitzone Startabbruch. `HistoryCalendar` berechnet den aktuellen lokalen Kalendertag aus `TimeProvider` und prüft, ob der frühestmögliche Tag eines ungenauen Datums in der Zukunft liegt. Technische Zeitpunkte bleiben UTC. Alle drei Compose-Vorlagen und Umgebungsbeispiele unterstützen die konfigurierte Zeitzone.
- Release-Build (0 Warnungen, 0 Fehler), alle 255 .NET-Tests inklusive Referenzarchive und Containerwechsel bestanden. Fünf neue Unit-Fälle für lokale Mitternacht im Sommer/Winter, Schaltjahr, Monats-/Jahresgrenze sowie ungenaue Zukunftsdaten; neuer Starttest für ungültige Zeitzone. Beide Produktions-Compose-Varianten übergaben die fiktive Zeitzone `America/New_York`, lokale Testvorlage `Asia/Tokyo`; Runtime enthält `Europe/Berlin`.
- Commit: `feat: configure historical calendar time zone`

## 18.12.2026 — Etappen 3/4, bestätigte fachliche Entscheidungen
- Separate Benutzer-/Katalogtyp-Zuordnung mit expliziter Aktivierung bestätigt. Review-Punkte 4 und 9 vollständig übernommen (Löschvorgangs-ID, Erhalt früherer Löschfristen, bewusste Bestätigung besonderer FIN-Formate, überlappender Fahrten und Ersatz manueller Strecken). DECISIONS, REVIEW, PRODUCT und DATA-MODEL aktualisiert. Umsetzung dieser betroffenen Slices folgt; die Antworten ändern keine vorhandenen Daten.
- Commit: `chore: confirm catalog preferences and history rules`

## 18.12.2026 — Etappe 2/5, persönliche Designeinstellung
- Die schon vorhandene persönliche Theme-Spalte lässt sich über `PATCH /api/v1/me/preferences/theme` mit System, Light oder Dark aktualisieren. Die API verlangt Benutzerberechtigung und CSRF-Token, prüft die erlaubten Werte und ändert ausschließlich die Designeinstellung des authentifizierten Kontos. Die SPA wendet die bewusste Auswahl an; System nutzt automatisch die CSS-Systemvorauswahl. Bei Abmeldung wird die explizite Darstellungswahl entfernt, ein fehlgeschlagenes Speichern erhält den bisherigen Zustand.
- Release-Build (0 Warnungen, 0 Fehler), alle 256 .NET-Tests inklusive realer Referenzen und Containerwechsel bestanden. Reale Keycloak-Integration prüft CSRF, ungültigen Wert, getrennte Benutzer, erneute Anmeldung und Zurücksetzen. TypeScript-Typecheck, alle 19 Frontend-Tests (zwei neue Design-Fälle) sowie Bun-Produktionsbuild bestanden.
- Commit: `feat: persist personal theme preferences`

## 18.12.2026 — Etappe 3, persönliche Fahrzeugtyp-Zuordnung
- Migration `AddCatalogTypePreferences` ergänzt die bestätigte Tabelle `UserCatalogVehicleTypePreferences` mit zusammengesetztem Primärschlüssel aus Benutzer- und Katalogtyp-UUID, Fremdschlüsseln und expliziter Aktivierung. Ohne individuelle Abweichung sind die verifizierten MeterApp-IDs 1 (Motorcycle), 2 (Passenger Car), 3 (Truck), 7 (MPV) aktiv. Weitere Typen bleiben zunächst deaktiviert. Atomarer Upsert verhindert doppelte Präferenzzeilen bei parallelen Erständerungen. Stillgelegte Typen erscheinen nicht in der Auswahl; gespeicherte Abweichungen bleiben bei Reaktivierung erhalten.
- Release-Build (0 Warnungen, 0 Fehler), EF-Modell ohne offene Änderungen; neues ARM64-Gesamtimage gebaut. Alle 258 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Zwei neue PostgreSQL-Tests prüfen die vollständige Standardauswahl, unbekannte Typen, explizit leere Auswahl, Providergrenzen, Kontentrennung, Retirement/Reaktivierung und konkurrierende Upserts. Die geschützte Such- und Einstellungs-API folgt.
- Commit: `feat: persist personal catalog type selections`

## 18.12.2026 — Etappe 3, geschützte Suche und persönliche Typ-Einstellungen
- `GET /api/v1/catalog/search` verbindet den lokalen Suchdienst mit der persönlichen Fahrzeugtyp-Auswahl; Filter für Hersteller-, Modell-ID und Modelljahr, stabile Pagination, begrenzte Eingabegröße und bereinigte Fehlercodes. `GET /api/v1/me/preferences/vehicle-types` liefert aktive Typen und die wirksame persönliche Einstellung. CSRF-geschützter `PUT /api/v1/me/preferences/vehicle-types/{id}` aktualisiert genau die Einstellung des angemeldeten Kontos; inaktive/unbekannte Typen werden abgelehnt. Leere Auswahl bleibt bewusst leer.
- Release-Build (0 Warnungen, 0 Fehler), alle 259 .NET-Tests inklusive echter Referenzen, realer Suche und Containerwechsel bestanden. Reale Keycloak-API-Prüfung mit sieben fiktiven Typen, Standardauswahl vier, individueller De-/Aktivierung, unveränderter Auswahl eines zweiten Kontos mit Adminrolle, explizit leeren Ergebnissen, CSRF, fehlenden Typen und ungültiger Pagination. Zugriffsprüfungen in der bestehenden Rollentheorie ergänzt.
- Commit: `feat: expose personalized catalog search`

## 18.12.2026 — Etappe 5, persönliche Fahrzeugtyp-Auswahl in der SPA
- Angemeldete Nutzer können jeden angebotenen Katalogtyp einzeln aktivieren oder deaktivieren. Die Anzeige lädt die persönliche Auswahl, speichert ausschließlich den betroffenen Typ mit CSRF, zeigt Fehler ohne Verlust bisheriger Einstellungen und macht eine bewusst leere Auswahl sichtbar. Bei fehlendem Katalog bzw. entzogenen Berechtigungen entsprechende Anzeigezustände. Automatische Abbruchsignale sichern Kontowechsel und Neuladen ab. Bekannte Typen sind auf Deutsch und Englisch benannt.
- Bun TypeScript-Typecheck, alle 20 Frontend-Tests (ein neuer Komponententest zur expliziten Deaktivierung und CSRF) und Produktionsbuild bestanden. Die Katalogsuche in der SPA folgt.
- Commit: `feat: add personal catalog type controls`

## 18.12.2026 — Etappe 3/5, lokale Katalogsuche in der SPA
- Angemeldete Nutzer können Hersteller-/Modell-Teilbegriffe und Modelljahr eingeben, den Hersteller aus einem Treffer als zusätzlichen Filter setzen und die stabile Trefferliste seitenweise anzeigen. Suchanfragen starten nach 300 ms, ausstehende Requests werden bei Änderungen und Kontowechsel abgebrochen. Persönliche Typänderungen und ein neuer beobachteter Kataloglauf aktualisieren die Suchergebnisse. Modell-Detailanzeige mit belegten Modelljahren, aktiven Generationen/Visuals, Original-Jahresbasis, Baureihencodes, Quellenlizenzen und sichtbarer Kennzeichnung fehlender Evidenz-Quellmetadaten. Keine externen Datenabfragen aus der Suche.
- Bun TypeScript-Typecheck, alle 22 Frontend-Tests (zwei neue Fälle) und Produktionsbuild bestanden. Tests prüfen 300-ms-Verzögerung mit schnellem Folgebegriff, nur die aktuelle Anfrage, Detail-/Beleganzeige sowie Aktualisierung auf leere Trefferliste nach Typ-Abwahl. Private Fahrzeugerfassung und Integration der Suche in die Schnellaufnahme folgen.
- Commit: `feat: add live catalog search interface`

## 18.12.2026 — Etappe 4, bestätigte Regeln zur Fahrstrecke
- Domain-Wert `DrivingDistance` berechnet die bekannte Strecke aus plausiblen Start-/Endständen oder aus einer eingegebenen manuellen Distanz. Ein bestätigter Wechsel von der manuellen Distanz zu Tachoständen entfernt die alte Distanz dauerhaft; bei später fehlenden Ständen bleibt die Strecke unbekannt. Rückläufige Tachostände bleiben mit Warnkennzeichen und gegebenenfalls separater manueller Distanz verfügbar. Negative Werte abgewiesen, null und 0 km bleiben verschieden.
- Release-Build der gesamten Solution (0 Warnungen, 0 Fehler), alle 46 Unit-Tests einschließlich drei neuer Fälle bestanden. Die neue Regel ist unabhängig von Datenbank/Persistenz; die private Fahrereignis-Implementierung folgt.
- Commit: `feat: enforce manual driving distance replacement rules`

## 18.12.2026 — Etappe 3, aktualisierte Vorschau mit Suche und Typauswahl
- Lokales Gesamtimage aus sauberem Commit-Stand der Katalogsuche mit tatsächlichen Build-Metadaten (Version 0.1.0, Git-Commit des Builds) erstellt. Vor Upgrade das bisherige Image markiert, die laufende App gestoppt, die Testdatenbank einschließlich Katalog als geschütztes Custom-Archiv außerhalb von Git gesichert, Archiv und Wiederherstellung in separater Datenbank geprüft. Acht Migrationen, angewandtes Release v2.165.0, invalidierte Restore-Sitzungen sowie Readiness des alten Images verifiziert. Nur eigens angelegte Restore-Ressourcen anschließend entfernt.
- Neue Vorschau mit der bestehenden Testdatenbank erfolgreich gestartet. Neun Migrationen, `/health/ready` HTTP 200, anonyme Suche HTTP 401. Release v2.165.0, 27 Evidenz-Quelllücken und 51.856 aktive Modelle blieben erhalten. Der Betreiber kann die neue Suche in seiner bereits eingerichteten Keycloak-Vorschau nutzen.
- Nutzer bestätigt getrennte nullable Jahr-, Monat- und Tag-Spalten pro historischem Datumsfeld. DECISIONS und DATA-MODEL ergänzt; private Fahrzeugpersistenz folgt.
- Commit: `chore: record catalog search preview and date storage decision`

## 18.12.2026 — Etappe 4, privates Fahrzeugprofil und Datenbankregeln
- Migration `AddPrivateVehicles` ergänzt `Vehicles` in `public`. UUIDv7 für Fahrzeug und Versionskennung, lokale User-FK und zusammengesetzte Eigentümerreferenz für künftige Kindobjekte. Pflichtnamen, optionale Profildaten und Katalogreferenzen, historische Erstzulassung in drei geprüften Spalten, normalisierte VIN mit bestätigtem historischem Format, Löschzeitpunkt und gemeinsame Löschvorgangs-ID. Partielle Eindeutigkeit aktiver VINs je Konto erlaubt Wiederverwendung nach Papierkorb. Restriktive Katalog-FKs schützen die privaten Daten; zusammengesetzte Modelljahr-FK verhindert eine fremde Modellzuordnung. EF-Concurrency-Token ermöglicht Konflikterkennung bei Bearbeitungen.
- Release-Build (0 Warnungen, 0 Fehler), EF-Modell ohne offene Änderungen; neues ARM64-Gesamtimage gebaut. Alle 269 .NET-Tests inklusive wahrer Referenzarchive und Containerwechsel bestanden. Vier neue Domain-Fälle und drei echte PostgreSQL-Tests prüfen minimale manuelle Profile, historische VIN-Bestätigung, Löschvorgang, Datumskomponenten/Schaltjahr, getrennte VINs je Benutzer, Wiederverwendung/Restore-Konflikt, optimistische Paralleländerung und Modelljahr-FK. Private API und die Kindobjekte folgen.
- Commit: `feat: persist private vehicle profiles`

## 18.12.2026 — Etappe 4, Delegation verbleibender Entscheidungen
- Betreiber hat die verbleibenden Umsetzungsentscheidungen delegiert und eine zusammengefasste Dokumentation zur späteren Abnahme angefordert. `IMPLEMENTATION-DECISIONS.md` sammelt ab jetzt die Entscheidungen, Begründungen und Prüfnachweise; DECISIONS und REVIEW führen die Delegation und daraus abgeleiteten Empfehlungen als Umsetzungsentscheidungen. Die bereits bestätigte Architektur und Freigaben gelten weiter.
- Commit: `chore: document delegated implementation decisions`

## 18.12.2026 — Etappe 4, private Fahrzeug-API
- Authentifizierte Nutzer können manuelle oder katalogbezogene Fahrzeuge erstellen, paginiert lesen und vollständig bearbeiten. Alle Abfragen sind auf die lokale Benutzer-ID beschränkt, auch bei Admin-Rolle. Geprüfte Katalogoptionen, unveränderte historische Snapshots, fachliche Zukunftsvalidierung, Warnung bei Erstzulassung vor Baujahr, bestätigungspflichtige historische VIN und stabile Fehlercodes. ETag/If-Match verwendet die UUIDv7-Version; PostgreSQL erkennt parallele Änderungen und doppelte aktive VINs. Ein Duplikat verweist nur auf das vorhandene Fahrzeug im eigenen Konto.
- Release-Build (0 Warnungen, 0 Fehler), alle 270 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Reale Keycloak-API-Prüfungen testen anonyme und fremde Zugriffe (auch Admin), CSRF, VIN-Normalisierung/Bestätigung, Duplikatverweis, gleiche VIN beim zweiten Benutzer, Zukunftsvalidierung, partielle Registration, ETag-Konflikt. Bestehender Import-API-Test erweitert um katalogbezogenes privates Fahrzeug sowie unveränderten Snapshot nach erfolgreichem Modell-Delta. Delegierte API- und Snapshot-Entscheidungen in IMPLEMENTATION-DECISIONS aktualisiert.
- Commit: `feat: add private vehicle profile endpoints`

## 18.12.2026 — Etappe 4, persistente Fahrereignisse
- Migration `AddDrivingEvents` speichert ein Ereignis pro Fahrt bzw. zusammenhängendem Nutzungszeitraum. Beginn/Ende behalten unabhängige Datumspräzision; ein Enddatum setzt einen bekannten Beginn voraus, und eindeutig umgekehrte Zeiträume werden abgelehnt. Composite-FK auf privates Fahrzeug/eigenen Benutzer, UUIDv7-Version, optionale Tachostände/manuelle Distanz und Nutzungsart, Kennzeichen der bestätigten Überschneidung, Löschzeitpunkt und Löschvorgangs-ID. Datenbank-Constraints schützen Datums- und Distanzinvarianten und die Kontentrennung.
- Release-Build (0 Warnungen, 0 Fehler), EF-Modell ohne offene Änderungen; neues ARM64-Gesamtimage gebaut. Alle 274 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Drei neue Domain-Fälle sowie PostgreSQL-Test für mehrtägige und undatierte Ereignisse, Originalpräzision, bewusste Distanzersetzung, falschen Eigentümer-FK und unzulässige Datum-/Distanzänderungen. Die geschützte Fahrereignis-API folgt.
- Commit: `feat: persist personal driving events`

## 18.12.2026 — Etappe 4, geschützte Fahrereignis-API und parallele Änderungen
- Paginierte Fahrereignisliste pro Fahrzeug sowie geschütztes Anlegen/Detail/Bearbeiten. Pro Schreibvorgang gemeinsame Fahrzeugzeile in PostgreSQL sperren, danach aktive Ereignisse desselben Fahrzeugs auf mögliche oder eindeutige Überschneidungen prüfen. Bestätigungsdialog erhält die IDs konfliktbetroffener Ereignisse des eigenen Fahrzeugs. ETag/If-Match und CSRF schützen Bearbeitungen. Bestätigter Ersatz einer manuellen Distanz, Warnungen bei rückläufigem Tachostand und Überschneidung, ungenaue/future Datumsangaben und Nutzungsart berücksichtigt. Gemeinsame gekapselte Private-API-Hilfen und Fahrzeug-Transaktionssperre stehen für Besitz-/Papierkorbregeln bereit.
- Release-Build (0 Warnungen, 0 Fehler), alle 275 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Reale Keycloak-API-Prüfung mit zwei parallelen Hosts und demselben Fahrzeug erzwingt genau eine erste Speicherung und einen Bestätigungskonflikt; fremder Admin-Zugriff, CSRF, manuelle Distanzersetzung mit nachträglicher Entfernung, veraltete Version, Rücklauf, undatierte und zukünftige Fahrt geprüft.
- Commit: `feat: add private driving event endpoints`

## 18.12.2026 — Etappe 4, Besitzzeiträume und Kilometerstände
- Migration `AddOwnershipHistory` ergänzt private Besitzzeiträume mit eigenem Lebenszyklus, optionalen Datumsgrenzen und Besitztypen sowie bestätigtem Übergangspaar/-tag. Die effektive Aktualität berücksichtigt das inklusive geplante Ende; beendet mit unbekanntem Datum bleibt vom offenen Intervall unterscheidbar. Kilometerstände mit eigener UUIDv7-Version, optionalem Datum und Typ Übernahme/Zwischenstand/Abgabe. Composite-FKs erzwingen dieselbe Kontozugehörigkeit, maximal ein aktiver Übernahme- bzw. Abgabestand pro Zeitraum. Laufleistungsberechnung aus relevanten Messwerten, bei zeitlich nicht eindeutig sortierbaren Zwischenständen bleibt der jüngste Stand unbekannt.
- Release-Build (0 Warnungen, 0 Fehler), EF-Modell ohne offene Änderungen; neues ARM64-Gesamtimage gebaut. Alle 280 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Vier neue Domain-Fälle und PostgreSQL-Test prüfen geplante Endgrenzen, unbekanntes Ende, Tageswechsel, Laufleistung, Originalpräzision, Eigentümer-FKs und Eindeutigkeit der Endpunkt-Ablesungen. Geschützte Besitz-/Messstand-API folgt.
- Commit: `feat: persist ownership periods and odometer readings`

## 18.12.2026 — Etappe 4, geschützte Besitz- und Kilometerstands-API
- Besitz- und Messstand-Endpunkte pro privatem Fahrzeug mit Version/ETag, CSRF, Pagination, effektiver aktueller Statusberechnung, Laufleistung und Warnungen. Gemeinsame Fahrzeugzeile serialisiert Änderungen. Maximal ein aktueller Besitz auch bei unbekanntem Beginn; definitive Überschneidungen abgelehnt, mögliche gewarnt. Expliziter tagesgenauer Wechsel speichert Vorgänger/Tag und beendet den vorangehenden Zeitraum. Verschiedene Typen und optionale Sonstiges-Angabe geprüft. Messstände bleiben je Zeitraum getrennt; negativer Wert bzw. doppelter Übernahme-/Abgabestand wird abgelehnt.
- Release-Build (0 Warnungen, 0 Fehler), alle 284 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Drei neue Regeltests und reale Keycloak-API-Prüfung für bestätigten Typwechsel, zweiten aktuellen Besitz, Laufleistung 47.500 km, doppelten Mess-Endpunkt und fremden Admin-Zugriff. Delegierte Detailentscheidungen dokumentiert.
- Commit: `feat: add private ownership history endpoints`

## 18.12.2026 — Etappe 4, internationale Kennzeichenbasis
- Fixierte ISO-Ländercodes aus gemeinfreier IANA-tzdb-Liste; Kennzeichennormalisierung trennt Originalschreibweise, Suchwert und nur bei belegter Gliederung eindeutige Identität. Gewöhnliche deutsche Kennzeichen werden mit erhaltener Bezirksgrenze kanonisiert. Mehrdeutige, historische und andere internationale Formate bleiben suchbar und werden nicht automatisch zusammengeführt. Quellen und Entscheidung in IMPLEMENTATION-DECISIONS dokumentiert.
- Release-Build (0 Warnungen, 0 Fehler), alle 67 Unit-Tests einschließlich sieben neuer Fälle bestanden. Persistenz von Kennzeichen, bestätigten Zuordnungen und Beobachtungen folgt.
- Commit: `feat: normalize private license plate candidates`

## 18.12.2026 — Etappe 4, persistente Kennzeichen und Beobachtungen
- Migration `AddPlateHistory` ergänzt private Kennzeichenidentitäten, bestätigte Zeiträume und einzelne Beobachtungen an Fahrereignissen. Partielle Eindeutigkeit nur kanonisch belegter Identitäten je Benutzer/Land; mehrere gleiche Suchwerte bleiben zulässig. Eigentümerbezogene Composite-FKs, Versionskennung, Löschvorgang, belegte ursprüngliche Datumspräzision und bestätigter Übergangstag. Korrektur eines Kennzeichens kann dieselbe Zuordnungs-ID erhalten. Eine Beobachtung verweist auf das Fahrereignis und besitzt keine eigene angenommene Gültigkeitsperiode. Eingabelänge für Kennzeichen technisch auf 128 Zeichen begrenzt.
- Release-Build (0 Warnungen, 0 Fehler), EF-Modell ohne offene Änderungen; neues ARM64-Gesamtimage gebaut. Erster Testlauf zeigte eine überlagerte Eindeutigkeits-/FK-Verletzung im fiktiven Fremdbeobachtungstest; fiktive Testdaten korrigiert, sodass der Eigentümer-FK unabhängig geprüft wird. Vollständiger Wiederholungslauf mit zusätzlichem API-Slice: alle 298 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. PostgreSQL-Tests bestätigen getrennte gleichlautende Suchwerte, kanonische Eindeutigkeit je Benutzer, separate Beobachtungen und Besitzer-FKs.
- Commit: `feat: persist private plate assignments and observations`

## 18.12.2026 — Etappe 4, bestätigte zeitliche Kennzeichenzuordnungen und Beobachtungs-API
- Geschützte Endpunkte für bestätigte Zuordnungen und separate Beobachtungen pro privater Fahrt. Gemeinsames Fahrzeug und dann betroffene Kennzeichen in stabiler Reihenfolge sperren, eindeutige Identität atomar wiederverwenden. Vor Updates alle betroffenen Zuordnungen unter Sperre prüfen. Definite Überschneidung zwischen verschiedenen Fahrzeugen abgelehnt, tagesgenau belegter Übergang nur nach Bestätigung, mögliche Überschneidung mit Warnung. Hauptkennzeichenwechsel hebt die andere aktive Markierung auf. Versionskennung, CSRF, eigene Referenzen und getrennte Beobachtung ohne Gültigkeitsintervall.
- Release-Build (0 Warnungen, 0 Fehler), alle 298 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Reale Keycloak-API-Prüfung mit zwei parallelen Hosts und identischem Kennzeichen erzwingt genau eine erste Zuordnung. Bestätigter Tageswechsel, Hauptkennzeichen, Fremdzugriff auch für Admin und doppelte Beobachtung geprüft. Zwei neue Regeln-Tests für mehrtägige und mögliche Überschneidungen. Suche nach FIN/Kennzeichen und Papierkorb folgen.
- Commit: `feat: add private plate history endpoints`

## Arbeitsprotokoll (von Codex fortführen)
Pro Slice: Datum, Etappe, Änderungen, beantwortete/noch offene Fragen, tatsächlich ausgeführte Checks und Ergebnis, Commit-Subject, Blocker, nächster Schritt. Commit-Hash im Nutzerbericht nach Commit; nicht den eigenen Hash im selben Commit erzwingen. Kein Erfolg ohne Verifikation.

## 18.12.2026 — Etappe 4, privater FIN- und Kennzeichen-Lookup
- Suche per POST mit privaten Daten im Request-Body. Exakter Treffer einer aktiven eigenen FIN; Kennzeichentreffer nach Land, belegter Identität und Datum in bestätigte, frühere, mögliche und undatierte Zuordnungen gegliedert. Bestätigte Tageswechsel zeigen beide Zuordnungen; Beobachtungen bleiben gesondert mit dem tatsächlichen Fahrdatum. Persönliches Standardland und ISO-Länderliste verfügbar.
- Release-Build (0 Warnungen, 0 Fehler), alle 299 .NET-Tests inklusive realer Keycloak-/PostgreSQL-Prüfungen und Containerwechsel bestanden. Lookup mit Wechsel, Beobachtung, ungenauem Datum, fremdem Admin-Konto und persönliche Länderpräferenz geprüft.
- Commit: `feat: add private vehicle lookup and country preference`

## 18.12.2026 — Etappe 4, persistente technische Fahrzeugprofile
- Migration `AddVehicleTechnicalDetails` ergänzt einen optionalen, privat zugeordneten Datensatz je Fahrzeug. Nullable metrische Werte mit Dezimalpräzision, unabhängige Antriebs-/Getriebekategorien, mehrere eindeutige Energieträger als PostgreSQL-Textarray und separate Freitextfelder pro Sonstige-Kategorie. Eigentümerbezogener Composite-FK, UUIDv7-Version und Datenbank-Constraints gegen negative Messwerte oder unzulässige Kategorien. Endgültiges Löschen des Fahrzeugs entfernt das technische Profil.
- Release-Build (0 Warnungen, 0 Fehler), EF-Modell ohne offene Änderungen; neues ARM64-Gesamtimage gebaut. Alle 302 .NET-Tests inklusive realer Referenzen und Containerwechsel bestanden. Zwei Domain-Fälle und ein realer PostgreSQL-Test für Mischantrieb, unbekannte Werte, getrennte Freitexte, Fremd-FK, negative Werte und doppelte Energiearten bestanden.
- Commit: `feat: persist vehicle technical details`

## 18.12.2026 — Etappe 4, geschützte technische Profil-API
- Technische Details unabhängig vom privaten Fahrzeugprofil anlegen, lesen und aktualisieren. Eigene ETag-Version, CSRF, Fahrzeugzeilen-Sperre und nur eigener aktiver Fahrzeugbezug. Enum-Kategorien im JSON als benannte Werte, alle Felder und (bei mehreren Energieträgern) die Liste wieder leerbar.
- Release-Build (0 Warnungen, 0 Fehler), alle 303 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Reale Keycloak-API-Prüfung mit Plug-in-Hybrid, zwei Energieträgern, fehlenden Kategorien, null/Dezimalwerten, Version, CSRF und fremdem Admin-Konto.
- Commit: `feat: add private technical details endpoints`

## 18.12.2026 — Etappe 4, atomare Schnellaufnahme
- Eine geschützte Anfrage erfasst ein neues oder explizit ausgewähltes eigenes Fahrzeug zusammen mit einer Fahrt oder einem Besitzzeitraum. Optional eine einzelne bestätigte Kennzeichenzuordnung oder bei einer Fahrt eine Beobachtung. Die bestehende Datums-, VIN-, Besitz-, Fahrstrecken-, Überschneidungs- und Kennzeichenprüfung wird innerhalb einer gemeinsamen Transaktion angewendet. Katalogauflösung erfolgt vor dem privaten Schreibvorgang.
- Release-Build (0 Warnungen, 0 Fehler), alle 304 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Reale PostgreSQL-/Keycloak-Prüfung bestätigt Rollback eines neuen Fahrzeugs und Kinder bei Kennzeichenkonflikt, ungültigem Zeitraum und fehlendem Kennzeichenbezug. Explizite Fahrzeugauswahl, undatierte Minimalerfassung und Verweigerung fremder Admin-Zugriffe geprüft.
- Commit: `feat: add atomic vehicle capture`

## 18.12.2026 — Etappe 4, Garage und persönliche Zeitleiste
- Garage gruppiert die Besitzzeiträume je aktivem privaten Fahrzeug. Aktueller Besitz wird am konfigurierten Anwendungsstichtag bestimmt, einschließlich unbekannter Grenzen; der aktuelle Typ ist für den Filter maßgeblich. Ehemalige Fahrzeuge bleiben auch bei unbekanntem Abgabedatum sichtbar. Fahrzeugliste und Garage zeigen bevorzugt das aktive Hauptkennzeichen, mit Kennzeichnung der sicheren Datumszuordnung.
- Zeitleiste vereinigt Fahrt und Besitzzeitraum in einer paginierten, stabil sortierten PostgreSQL-Abfrage. Beginn bzw. bei unbekanntem Besitzbeginn das bekannte Ende dient der chronologischen Anordnung. Vollständig undatierte Einträge sind gesondert abrufbar, Filter nach Nutzungsart, originale Datumspräzision und bekannte Fahrstrecke bleiben erhalten.
- Release-Build (0 Warnungen, 0 Fehler). Erster gezielter Test zeigte einen Typkonvertierungsfehler beim SQL-Union der als Text persistierten Enums. Die einheitliche Textprojektion behob ihn; realer Keycloak-/PostgreSQL-Test für Typwechsel, frühere Garage, Hauptkennzeichen, ungenaue/undatierte Einträge, Distanz null/0 und fremde Konten bestanden. Im anschließenden Gesamtlauf alle 305 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden.
- Commit: `feat: add garage and personal timeline`

## 18.12.2026 — Etappe 4/5, lokale globale Suche
- Geschützte globale Suche verarbeitet freie Eingaben im POST-Body. Eigentümerbezogene Treffer nach kombinierten Hersteller-/Modell-/Spitznamenbegriffen, normalisierter FIN und allen aktiven Kennzeichenzuordnungen/Beobachtungen werden je Fahrzeug einmal ausgegeben. Öffentliche Modelle in einer getrennt paginierten Treffergruppe mit persönlicher Fahrzeugtypauswahl. Keine externen Anfragen und keine freien privaten Werte in URLs.
- Release-Build (0 Warnungen, 0 Fehler), alle 305 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Reale Keycloak-/PostgreSQL-Prüfung mit kombinierten Suchbegriffen, FIN, Kennzeichenbeobachtung, Spitzname, Escapezeichen, CSRF, bewusst leerer Typauswahl und fremdem Adminkonto. Die Leistungsmessung mit realistischer Datenmenge folgt bei der Abnahme.
- Commit: `feat: add local global search`

## 18.12.2026 — Etappe 4, Löschvorschau und persönlicher Papierkorb
- Fahrzeug oder einzelnes Historienobjekt mit Versionsprüfung in den persönlichen Papierkorb verschieben. Versionskennung der Löschvorschau umfasst die Versionen aller betroffenen aktiven Objekte und des optionalen technischen Profils; bei zwischenzeitlichen Änderungen muss die Vorschau neu geladen werden. Fahrzeuglöschung gruppiert die zu diesem Zeitpunkt aktiven Kinder mit neuer UUIDv7-Löschvorgangs-ID. Fahrereignisse umfassen ihre Beobachtungen, Besitzzeiträume ihre Kilometerstände. Frühere Löschvorgänge bleiben getrennt. Papierkorbliste enthält eigene Gruppen, Frist und gegebenenfalls den blockierenden Eltern-Eintrag.
- Release-Build (0 Warnungen, 0 Fehler), EF-Modell ohne offene Änderungen; gezielte reale Keycloak-/PostgreSQL-Prüfung mit veralteter Vorschau, falscher Elternreferenz, unabhängig gelöschter Fahrt, gemeinsamer Fahrzeuglöschung, ausgeblendeter Historie, FIN-/Kennzeichenwiederverwendung und Kontentrennung bestanden. Im anschließenden Gesamtlauf alle 306 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Wiederherstellung und endgültiges Löschen folgen.
- Commit: `feat: add grouped private recycle bin deletion`

## 18.12.2026 — Etappe 4, transaktionale Wiederherstellung
- Gruppenweise Wiederherstellung mit ETag, Auswahl der gleichen Löschvorgangs-ID und gemeinsamer Fahrzeug-/Kennzeichen-Sperre. Korrekturen für FIN, Kennzeichenzuordnungen und Beobachtungen, Besitz, Fahrereignisse und Kilometerstände; Prüfung gegen aktive und gemeinsam wiederherzustellende Einträge. Mehrere Konflikte werden gemeinsam gemeldet. Bei Fehlern bleiben die ursprünglichen gelöschten Daten und Fristen erhalten. Ein unabhängig gelöschtes Kind verweist auf den gelöschten Eltern-Eintrag. Bestätigte Besitzwechsel und zuvor akzeptierte Überschneidungen innerhalb einer Gruppe bleiben dokumentiert.
- Release-Build (0 Warnungen, 0 Fehler), gezielte reale Keycloak-/PostgreSQL-Prüfungen für doppelte FIN und Kennzeichen gleichzeitig, teilweise Korrektur mit vollständigem Rollback, erfolgreiche Gesamtkorrektur, unabhängige Fahrt samt Beobachtung, Besitzwechsel und gemeinsam wiederhergestellte Kilometerstände. Im ersten erweiterten Test war der Kilometerstand in der verschachtelten API-Antwort falsch adressiert; nach Korrektur bestanden. Im korrigierten Gesamtlauf sind alle 317 .NET-Tests einschließlich echter Referenzen und Containerwechsel bestanden.
- Commit: `feat: restore private recycle bin groups atomically`

## 18.12.2026 — Etappe 4, endgültige und automatische Löschung
- Endgültige Löschvorschau umfasst sämtliche physisch betroffenen Datensätze, einschließlich früher separat gelöschter Kinder. Geschützter POST mit ausdrücklicher Bestätigung und aktueller ETag-Version; gruppierte Kinder können ausschließlich als Gruppe endgültig gelöscht werden. Transaktionale Entfernung mit Löschen verwaister privater Kennzeichen und Bereinigung von Übergangsbezügen, ohne verbleibende Zeiträume oder andere Fahrzeuge zu entfernen.
- Integrierter BackgroundService prüft beim Start und alle 15 Minuten abgelaufene Einträge in 100er-Batches; eigener DI-Scope je Löschung, Fahrzeug-/Kennzeichen-Sperren und erneute Fristprüfung bei konkurrierenden Hosts. `RecycleBin__RetentionDays` standardmäßig 30 Tage.
- Release-Build (0 Warnungen, 0 Fehler). Reale Prüfungen für Bestätigung, Kontentrennung, Kaskade, verwaiste und gemeinsam genutzte Kennzeichen, Übergänge sowie automatische Bereinigung mit zwei Hosts und 30- bzw. 10-Tage-Frist bestanden. Erster Gesamtlauf erschöpfte in fünf anderen Tests die PostgreSQL-Verbindungsslots: die separaten Bootstrap-Pools pro Testdatenbank wurden deaktiviert, die realen Anwendungs-Testpools behalten kurze Idle-Fristen. Im erneuten Gesamtlauf alle 317 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden.
- Commit: `feat: purge expired private recycle bin entries`

## 18.12.2026 — Etappe 5, Jahresdistanz und Datumspräzision
- Domain-Berechnung verteilt belegte Kilometerstandsdifferenzen zeitanteilig innerhalb eindeutig geordneter Messintervalle, bei Monats-/Jahrespräzision anhand ihrer rechnerischen Mitte. Überlappende Datumsbereiche oder rückläufige Werte lassen betreffende Abschnitte offen. Mehrjährige Fahrereignisse mit tagesgenauen Grenzen werden über die inklusiven Kalendertage aufgeteilt. Undatierte Fahrten bleiben in der Gesamtstatistik; unklare Jahresanteile bleiben als Lücken sichtbar. Die Summe der ungerundeten Teilbeträge entspricht der Ausgangsdistanz.
- Release-Build (0 Warnungen, 0 Fehler), vier neue Domain-Fälle im vollständigen 317-Test-Lauf bestanden: 30.000 km in zwei Jahren, unklare Reihenfolge und Rücklauf, Mittelwerte, Fahrt über Silvester sowie fehlende/0-km-Werte.
- Commit: `feat: calculate annual distance allocations`

## 18.12.2026 — Etappe 5, persönliche Statistik-API
- Eine konsistente PostgreSQL-Lesesicht der aktiven eigenen Fahrzeuge, Fahrereignisse, Besitzzeiträume, Ablesungen und technischen Profile. Private Fahrzeug-ID maßgeblich; separate persönliche Distanz und Fahrzeuglaufleistung, Jahreswerte mit Kennzeichen geschätzter und nicht zuordenbarer Anteile. Filter nach Kalenderjahren, Hersteller, Fahrzeugtyp, Nutzungsart und Besitzbezug. Verteilungen mit unbekannten Werten/Mehrfachenergieträgern, technische Rekorde nach belegten Werten, längster Besitz, höchste dokumentierte persönliche Strecke bzw. Laufleistung, häufigstes gefahrenes Fahrzeug, durchschnittliche/gesamte berechenbare Besitzdauer mit nur einmal gezähltem Übergangstag.
- Release-Build (0 Warnungen, 0 Fehler), alle 318 .NET-Tests inklusive echter Referenzen und Containerwechsel bestanden. Drei neue Statistik-Regeltests sowie reale Keycloak-/PostgreSQL-Prüfung mit zwei Benutzern, Mehrfachfahrten, Hybrid, Baujahr/Modelljahr, null/0 km, Jahresaufteilung, Nutzungsart-, Zeit- und Besitzfilter sowie gelöschter Fahrt.
- Commit: `feat: expose private filtered statistics`

## 18.12.2026 — Etappe 5, persönliche SPA und responsive Navigation
- Angemeldete Oberfläche mit eigenem flüchtigem TanStack-Query-Cache pro Konto, Desktop-Seitenleiste, Smartphone-Navigation, globaler POST-Suche mit 300-ms-Verzögerung, Dashboard, Garage, Fahrzeugliste, chronologischer Historie, Schnellerfassung (manuell oder Katalog, bestätigte private Kandidaten, optionale Kennzeichen), grundlegender Fahrzeugdetailansicht, Statistikseite mit Recharts, Papierkorbliste und Lösch-/Wiederherstellungsdialog sowie Einstellungen und Administration. Deutsch/Englisch, lokalisierte Länder/Datums- und Zahlenformate. Detailbearbeitung, vollständige Konfliktkorrektur im Papierkorb, Bilder und E2E-Abnahme folgen.
- Geprüfte exakte Versionen: React Router 8.5.5, TanStack Query 5.108.8, React Hook Form 7.93.0, Zod 4.6.7, Recharts 3.11.3, React Is 19.3.1 und Lucide React 1.94.0 (MIT bzw. ISC). Bun-Lockfile aktualisiert. TypeScript-Typecheck, alle 25 Bun-Tests einschließlich neuer Garage-/Navigation-, globaler Such- und atomarer Erfassungstests, Produktionsbuild bestanden.
- Commit: `feat: add personal vehicle history spa`

## 18.12.2026 — Etappe 5, Kontowechsel und Anwendungsdatum in der SPA
- SPA bindet jede API-Anfrage an die erwartete lokale Kontokennung. Backend prüft einen mitgeschickten `X-CarTrack-User`-Header gegen die aktuelle Sitzung, auch bei zwischen Tabs ausgetauschtem Sitzungscookie; bei Abweichung HTTP 401 mit stabiler Kennung. Session-Neuladen ersetzt den privaten Query-Cache, abgebrochene/verspätete Ergebnisse werden nicht dem neuen Konto angezeigt. `/api/v1/me` liefert den Stichtag der konfigurierten Anwendungszeitzone für die Datumsfelder.
- Release-Build (0 Warnungen, 0 Fehler), alle 319 .NET-Tests inklusive echter Referenzen und Containerwechsel; neuer realer Keycloak-Kontobindungstest. Bun Typecheck, alle 26 Bun-Tests einschließlich Kontowechsel mit altem/neu geladenem Fahrzeugbestand, Produktionsbuild bestanden.
- Commit: `fix: bind browser requests to the active account`

## 18.12.2026 — Etappe 5, Fahrzeugprofil und technische Detailbearbeitung
- Fahrzeugdetails können mit eigener Version vollständig ergänzt, bearbeitet und wieder geleert werden. Katalogbezug, Modelljahr/Generation/Facelift, manuelle Eingaben, ISO-Datumspräzision, historische FIN-Bestätigung und technische Kategorien einschließlich Mehrfachenergieträgern. Eingabe von Leistung in kW/PS und Hubraum in cm³/Liter, Anzeige in beiden Einheiten. Unabhängige technische Detailabschnitte. Fahrzeuglöschung mit aktueller Löschvorschau und bestätigtem Papierkorb-Vorgang.
- Bun Typecheck, alle 27 Bun-Tests einschließlich neuem Profil-/Technikbearbeitungstest mit Versionsheader, unabhängigen Profilen und PS-Umrechnung, Produktionsbuild bestanden.
- Commit: `feat: edit vehicle and technical profiles in spa`

## 18.12.2026 — Etappe 5, persönliche Historienbearbeitung
- Fahrzeugdetail mit paginierten Fahrereignissen und Besitzzeiträumen, Editieren/Anlegen/Löschen aller Historieneinträge, Messstände je Besitzperiode und Beobachtungen je Fahrt. Besitzstatus und geplantes Ende separat, zuletzt sicher bekannter Stand, Warnungen und bestätigte Zeitwechsel. Kennzeichenidentitäten bei unveränderter Eingabe erhalten, Hauptkennzeichen explizit wählbar. Schnellerfassung schlägt bei belegtem Besitz „Eigenes Fahrzeug“ vor, ermöglicht Übergang in beide Richtungen und filtert Facelift-Stände anhand des belegten Identity-Graphen.
- Bun Typecheck, alle 28 Bun-Tests einschließlich neuem Besitzverkauf-/Messstands-Test, Produktionsbuild bestanden.
- Commit: `feat: edit driving ownership and plate history in spa`

## 18.12.2026 — Etappe 5, Konfliktkorrekturen im Papierkorb
- Wiederherstellungsdialog lädt versionierte Gruppendetails und zeigt Konflikte samt betroffenen Datensätzen. FIN kann korrigiert/geleert werden; Kennzeichen, Daten, Hauptkennzeichen, Besitzstatus, Übergänge, Kilometerstand und Überschneidungsbestätigung bleiben korrigierbar. Mehrere Korrekturen werden gemeinsam an die atomare API gesendet und beim nächsten Konflikt im Dialog erhalten. Endgültiges Löschen benötigt separate Vorschau und Bestätigung.
- Bun Typecheck, alle 29 Bun-Tests einschließlich neuem FIN-/Kennzeichen-Doppelkonflikt mit gemeinsamer Korrekturanfrage und Versionsheader, Produktionsbuild bestanden.
- Commit: `feat: resolve recycle bin conflicts in spa`

## 18.12.2026 — Etappe 6, Bildformat- und Verarbeitungsprüfung
- Geprüfter Bildprozessor mit Ubuntu-libvips-Tools und dynamischem libheif/libde265-Decoder im bestehenden Runtime-Image. JPEG, PNG, WebP und HEIC anhand der Dateisignatur; Mehrbild-/Animationsmarker, Pixelzahl, Eingabedateigröße, parallel laufende Konvertierungen und Prozesszeit begrenzt. Ausrichtung vor der Konvertierung, Qualität 85, Maximalgröße und Thumbnail, keine EXIF/XMP/IPTC-Metadaten. Temporäre Eingaben in privatem Verzeichnis mit anschließender Entfernung.
- Release-Build (0 Warnungen, 0 Fehler), alle 82 Unit-Tests (zwei neue Signatur-/Animationsfälle) bestanden. Kompilierter .NET-Processor in isoliertem ASP.NET-Runtime-Image auf Linux ARM64 und AMD64 als Non-Root mit synthetischen JPEG/PNG/WebP/HEIC-Dateien, Orientierung und fiktiven GPS-Metadaten, übergroßer Pixelzahl und Timeout erfolgreich geprüft. Verifizierte Ubuntu-Versionen auf beiden Architekturen: libvips-tools und libvips42t64 8.15.1-1.1build4, libheif1 und Decoder 1.17.6-1ubuntu4.11, libde265-0 1.0.15-1ubuntu0.2. Persistenz und Upload-API folgen.
- Commit: `feat: process bounded vehicle images with libvips`

## 18.12.2026 — Etappe 6, Bildpersistenz
- Migration 15 legt private Bildzuordnungen mit Eigentümer-FK und WebP-/Thumbnail-Daten sowie deduplizierte öffentliche Bildinhalte an. Öffentliche Zuordnungen behalten eigene vollständige Attribution. Eindeutiger expliziter Hauptbildindex je Fahrzeug. Papierkorb-Vorschau enthält Bildanzahl und Versionen; endgültige Löschung bereinigt gemeinsam genutzte Inhalte erst nach Entfernen der letzten Referenz.
- Release-Build (0 Warnungen, 0 Fehler), EF-Modell ohne offene Änderungen, Docker-Build und alle 322 .NET-Tests einschließlich realer PostgreSQL-Prüfungen für Eigentümer-FK, Hauptbildindex und gemeinsame Inhalte bestanden. Bun Typecheck, 29 Tests und Produktionsbuild bestanden.
- Commit: `feat: persist private and attributed vehicle images`

## 18.12.2026 — Etappe 6, private Bild-API
- Authentifizierte Galerie mit getrenntem WebP-/Thumbnail-Abruf, ohne HTTP-Cache. Rohbyte-Upload mit Größen-, Zeit-, Kapazitäts- und Parallelitätsgrenzen, CSRF, Fahrzeug-Eigentümerprüfung und finaler Kapazitätskontrolle unter Fahrzeugsperre. Versionsgeschütztes Setzen/Entfernen eines Hauptbildes und Löschen einzelner Bilder. Das zuerst gespeicherte eigene Foto wird ohne explizites Hauptbild bevorzugt.
- Release-Build (0 Warnungen, 0 Fehler), echtes Application-Image inklusive libvips gebaut. Gezielter echter Keycloak-/PostgreSQL-/Container-Test für JPEG/PNG/WebP/HEIC, EXIF-Orientierung und Metadatenentfernung, Pixelgrenze, fehlendes CSRF, fremden Admin, Hauptbildwechsel und veraltete Löschversion bestanden. Anschließender Gesamtlauf: alle 323 .NET-Tests bestanden.
- Commit: `feat: expose private vehicle image gallery api`

## 18.12.2026 — Etappe 6, lizenzierte Wikimedia-Modellbilder
- Eigenes Modul `CarTrack.VehicleImages` mit gemeinsamem Bildprozessor. Server sucht anhand belegter öffentlicher Hersteller-/Modell-/Generations-/Facelift-Namen in Wikidata und Commons. Maximal sechs Vorschläge, lokal konvertierte Vorschaubilder, keine dauerhafte Speicherung bei der Suche. Nur geprüfte CC BY/CC BY-SA (2.0, 2.5, 3.0, 4.0) und CC0 1.0; kanonische Lizenzlinks, erforderlicher Urheber, Quellen- und Bearbeitungsangaben. Konten-/Fahrzeug-/Versionsbindung der zeitlich begrenzten Auswahltokens, erneute Prüfung von Lizenzangaben und Datei-SHA1 vor Speicherung.
- Konfigurierbarer öffentlicher Betreiberkontakt nach Wikimedia-User-Agent-Regel; alle drei Compose-Vorlagen mit Bildoptionen validiert. Begrenzte Downloads, ausschließlich feste HTTPS-Wikimedia-Hosts, keine Weiterleitungen, Cookies oder privaten Inhalte im Suchtext.
- Locked Restore, Release-Build (0 Warnungen, 0 Fehler), Anwendungsimage und alle 335 .NET-Tests bestanden. Reale PostgreSQL-/Keycloak-Integration mit kontrollierten Wikimedia-Antworten prüft fehlende / unzulässige Lizenz, fremdes Ziel und Token, Lizenz-/Dateiänderung, öffentliches Suchwort, explizite Auswahl, Deduplizierung, Offline-Anzeige und privaten Zugriff. Die direkte externe MediaWiki-API-Abfrage war über das Recherchewerkzeug nicht erreichbar; ein Live-Test mit realem Betreiberkontakt steht aus.
- Commit: `feat: add attributed wikimedia image selection`

## 18.12.2026 — Etappe 6, Fahrzeuggalerie in der SPA
- Galerie im Fahrzeugdetail mit Mehrfachauswahl lokaler Dateien, Größen-/Anzahlprüfung vor Upload, geschütztem lokalem WebP-Abruf, Hauptbildwechsel und bestätigter Einzelbildlöschung. Modellbildvorschläge werden erst auf Button-Druck geladen und nur durch ausdrückliche Auswahl gespeichert; Quelle, Urheber, Lizenz und Änderungen erscheinen an der Vorschau und gespeicherten Zuordnung. Bildabruf bindet erwartetes Konto, verwendet kurzlebige Object-URLs und Platzhalter bei Fehlern.
- Bun Typecheck, alle 30 Bun-Tests einschließlich Auswahl-/Upload-/Hauptbild-/Löschablauf und Produktionsbuild bestanden. Erste Testausführung korrigierte die fiktive Antwort (fehlendes `sourceTitle`); lokaler Proxytest benötigt Netzwerkberechtigung, danach erfolgreich.
- Commit: `feat: add vehicle image gallery to spa`

## 19.12.2026 — Etappe 6, Hauptbilder in Listen und vollständige Lösch-/Limitprüfungen
- Hauptbild-ID wird kontogebunden und in einer gebündelten PostgreSQL-Abfrage für Fahrzeugliste, Garage, Zeitleiste und private globale Suchtreffer bestimmt. Die SPA lädt Thumbnails separat und bei Sichtbarkeit, mit lokalem Platzhalter. Expliziter Vorrang vor eigenen Fotos und öffentlichen Modellbildern; ohne explizite Markierung eigene zuerst.
- Release-Build (0 Warnungen, 0 Fehler), Anwendungsimage erstellt, 339 .NET-Tests bestanden; dieser Lauf verwendete wegen eines übersehenen xUnit-Analyzer-Fehlers noch ältere Integrationstest-Binaries. Die vollständigen erweiterten Prüfungen wurden im folgenden 343-Test-Gesamtlauf erneut kompiliert und bestanden. Erweiterte PostgreSQL-Prüfungen für den Hauptbildvorrang, Bildzugriff bei Papierkorb-Löschung und Wiederherstellung sowie konkurrierenden letzten Bildplatz (Standard 20 und konfiguriert 2). Vier Byte-Limit-Testfälle einschließlich exakt 20 MB bei bekannter und unbekannter Streamlänge. Tatsächlicher Container liefert gewähltes Hauptbild in allen vier Ansichten und enthält Bilddaten anderer Konten nicht. Bun Typecheck, 30 Tests und Produktionsbuild bestanden.
- Commit: `feat: show primary vehicle images in personal views`

## 19.12.2026 — Etappe 5, Chromium-Abnahme
- Eigenes Playwright-.NET-Testprojekt in der Solution. Lokaler ASP.NET-Kestrel-Host mit gebauter SPA, echter isolierter Keycloak und PostgreSQL 16. Desktop und Smartphone prüfen Browser-Login, Tastatur-/Fokus und Fehlermeldung, manuelle Erfassung, erneute Fahrt desselben Fahrzeugs, Kauf/Verkauf, Kennzeichenwechsel, Garage, Statistik, keine horizontale Seitenüberbreite sowie fremdes Adminkonto über UI und direkte API.
- Playwright 1.66.0, Chromium Headless Shell 160.0.8195.19. Beide Tests bestanden (Desktop 8,25 s, Smartphone 10,16 s, Gesamtlauf 31,8 s). Im ersten Lauf bestand Smartphone, Desktop benötigte einen eindeutig auf den Hauptbereich beschränkten Link-Selektor. Anschließend beide erfolgreich; Screenshots von Garage und Statistik auf beiden Bildschirmgrößen visuell überprüft. Beim erstmaligen Gesamtbuild wurden zwei xUnit-Analyzer-Fehler behoben (Fixture-Konstruktor und gefiltertes Assert.Single). Locked Restore, korrigierter Release-Build (0 Warnungen, 0 Fehler) und vollständige 343 .NET-Tests einschließlich beider Bildanzahlgrenzen und Chromium ohne übersprungene Tests bestanden.
- Commit: `feat: add real chromium acceptance tests`

## 19.12.2026 — Etappe 5, Jahreswerte in der Statistikansicht
- Diagramm und Tooltip zeigen geschätzte persönliche Distanz und Fahrzeuglaufleistung mit ≈; die Jahresübersicht enthält auch die Zahl besessener Fahrzeuge. Gesamte und durchschnittliche Besitzdauer als getrennte Kennzahlen. Diagrammbalken ohne verzögerte Animation, Tabellen bleiben auf schmalen Bildschirmen horizontal scrollbar.
- Bun Typecheck, 30 Tests und Produktionsbuild bestanden. Beide echten Chromium-Abläufe erweitert: 20.000 km Übernahme und 50.000 km Rückgabe über zwei Jahre, 30.000 km Gesamtlaufleistung und ≈ 15.000 km Jahreswerte einschließlich SVG-Markierung, Zeitfilter und unveränderte getrennte persönliche Strecke. Beide bestanden (Gesamtlauf 44,9 s). Aktualisierte Statistik-Screenshots geprüft.
- Commit: `fix: mark estimated annual statistics in charts`

## 19.12.2026 — Etappe 7, CI und koordinierte Versionstags
- CI mit fest gepinnten Actions, nativer AMD64-Prüfung aller Backend-/Frontend-/Chromium-Tests und ARM64-Container-/Auth-Prüfung. Referenzkataloge werden außerhalb des Repositories runtergeladen und gegen vier bekannte SHA-256-Prüfsummen geprüft. Pull Requests verwenden nur isolierte Testdaten und Leserechte. Erst ein erfolgreicher Push-Lauf stellt einen Commit-/Ref-Kandidaten für den separaten Release-Workflow bereit.
- Release-Workflow prüft Kandidat, vollständige CI-Commit-ID und aktuelle Git-Referenz. Multi-Arch-Build nach Digest, erneute Prüfung vor beweglichen Tags, koordinierte Queue, unveränderliche exakte Versionstags und numerische Auswahl der höchsten passenden stabilen Version für Minor, Major und latest. GitHub-Release mit generierten Hinweisen erst nach den Tags.
- Sechs Python-Simulationstests bestanden, darunter Wartungsrelease 1.5.3 nach 2.0.0, veralteter edge-Build, falscher Commit, fremde Ref und unveränderlicher exakter Tag. Beide Workflow-Dateien mit actionlint 1.7.12 geprüft (gezielte Ausnahme für den offiziellen, dort noch nicht erkannten `concurrency.queue`-Schlüssel). Beide öffentlichen Referenzarchive und Manifeste durch das CI-Skript erfolgreich heruntergeladen und SHA-256 geprüft. Keine Ausführung auf GitHub oder Veröffentlichung; diese setzt die gesondert freizugebende Repository-Einrichtung voraus.
- Commit: `chore: configure verified multiarch delivery workflows`

## 19.12.2026 — Etappe 5, Antwortzeiten und Sperrwartezyklen
- Geprüfter echter Katalog v2.155.0 (51.812 Modelle), 300 fiktive Fahrzeuge, 6.000 Fahrten, 120 Besitzzeiträume/Zuordnungen, 240 Kilometerstände. Bei 60 Anfragen je Vorgang und vier parallel war die ursprüngliche Katalogsuche im p95 mit 1.008 ms deutlich zu langsam. Alias- und Phrasentreffer als unabhängige PostgreSQL-Sets statt wiederholter korrelierter Joins; anschließend p95 370 ms. Das bestehende 100-ms-Sperrpolling führte bei parallelen Anfragen derselben Sitzung zu bis zu 300 ms vermeidbarer Wartezeit. Blockierender Advisory Lock mit verknüpfter Abbruchfrist beseitigt die Zyklen unter Erhalt der Sperrinvarianten.
- Dritter isolierter Messlauf p95: Katalog 75,5 ms, globale private/öffentliche Suche 84,4 ms, Garage 5,9 ms, Statistik 46,8 ms, Fahrt speichern 3,7 ms. Alle fünf Ziele erreicht. Hardware, Cachezustand, Datenumfang, Messmethode und Zwischenstände in [PERFORMANCE.md](PERFORMANCE.md) dokumentiert.
- Locked Restore, Release-Build (0 Warnungen, 0 Fehler), ARM64-Image und alle 345 .NET-Tests inklusive echter Referenzen, Schema-/Sitzungssperren, paralleler Keycloak-Rotation, Containerwechsel und Chromium bestanden. Testdaten im Messlauf ausschließlich fiktiv.
- Commit: `fix: accelerate catalog search and advisory lock acquisition`

## 19.12.2026 — Etappe 7, optionale OpenTelemetry und Konfigurationsabgleich
- Explizit konfigurierbarer HTTP-Protobuf-OTLP-Endpunkt. Ein DI-gebundener OpenTelemetry-Provider entsteht nur mit konfiguriertem Ziel. HTTP-Dauerhistogramm verwendet eine statische Routenvorlage, erlaubte Methode und Statuscode. Keine automatischen SQL-, Header-, Token- oder Request-Inhalts-Exporte. JSON-Logging und Health-Endpunkte bleiben unabhängig vom Monitoring.
- Die drei Compose-Vorlagen und Umgebungsbeispiele unterstützen den Metrikendpunkt und die bereits implementierte `RecycleBin__RetentionDays`-Einstellung, deren Name in der Betriebsanleitung korrigiert wurde.
- OpenTelemetry SDK und OTLP Exporter 1.22.0 mit Locked Restore. Erster Test konnte eine erst beim Host-Bau bereitgestellte Konfiguration nicht in der vorgezogenen Registrierung sehen; Provider-Erstellung auf die DI-Lebensdauer verschoben. Danach echter isolierter HTTP-Protobuf-Collector-Test samt Prüfung übertragener Routenvorlage, fehlender fiktiver privater Inhalte und Betrieb ohne Collector bestanden. Release-Build und vollständige 345 .NET-Tests erfolgreich.
- Commit: `feat: export optional privacy-preserving otlp metrics`

## 19.12.2026 — Etappe 6, reale Commons-Medien-URLs
- Ein direkter Live-Test mit einem öffentlichen Modellnamen zeigte, dass Commons aktuell an Bild-URLs UTM-Parameter anhängt und Vorschaubilder auch über `thumb.wikimedia.org` ausliefert. Die drei belegten Marketingparameter werden entfernt; andere Query-Parameter bleiben unzulässig. Nur der exakte Commons-Thumbnailpfad ist auf dem zweiten Host gestattet.
- Im wiederholten Live-Test des kompilierten Providers sechs lizenzierte Vorschläge mit sechs lokal konvertierten Vorschauen, erneute Abfrage und SHA1-Prüfung einer CC-BY-3.0-Datei sowie WebP-Verarbeitung (2560 × 1709) erfolgreich. Kein privater Suchtext und keine persistente Bildzuordnung im Test. Release-Build und echter Keycloak-/PostgreSQL-Test mit aktualisierter kontrollierter Commons-Antwort bestanden. Im parallel geprüften neuen Datenbank-Wiederanlauftest trat ein separater Fehler auf, der im folgenden Testslice bearbeitet wird.
- Commit: `fix: accept current wikimedia media urls`

## 19.12.2026 — Etappe 7, Lizenzlieferumfang
- MIT-Lizenztext im Repository und im Image, paketgenaue Hinweise in `THIRD-PARTY-NOTICES.md`. Der Bun-Build kopiert die tatsächlichen Lizenztexte von 55 npm-Paketen einschließlich Tailwind CSS und daisyUI in die statische SPA. NuGet-Lizenzdateien und Paketmetadaten sowie native Ubuntu-Paket-/Quellversionen werden mit dem Runtime-Image geliefert.
- Beide Linux-Images (ARM64 nativ, AMD64 lokal emuliert) erfolgreich gebaut einschließlich Typecheck, Bun-Tests und Produktionsbuild. Je Architektur Non-Root UID 1654, 105 NuGet-Dateien, 205 installierte Ubuntu-Paketversionen, statischer npm-Lizenzbestand und Inter-Lizenz bestätigt. Echter ARM64-Containerwechseltest liest die React-Lizenz über HTTP und prüft Version, Commit und Health. Der Komponenten-Test für die Galerie nutzt gezielt den Ausfall-Platzhalter und lässt unter CPU-Emulation eine längere Testfrist zu.
- Commit: `chore: package application and third-party licenses`

## 19.12.2026 — Etappe 5, Fehlertexte der privaten Funktionen
- Fehlende serverseitige Fehlercodes einschließlich privater Validierungs-, Versions-, Konflikt-, Papierkorb-, CSRF- und Konto-Fehler in der deutschen und englischen Übersetzung ergänzt. Die Fehlerlisten beider Sprachen werden im Komponententest auf Übereinstimmung geprüft.
- Bun Typecheck, 31 Tests (191 Assertions), Produktionsbuild und beide Architektur-Builds bestanden.
- Commit: `fix: localize private api errors`

## 19.12.2026 — Etappen 2, 6 und 7, getrennte API-Testabnahme und Wiederherstellung
- Drittes Backend-Testprojekt `CarTrack.Api.Tests` gemäß vereinbarter Architektur; HTTP-, OIDC-, Performance- und Telemetrietests aus dem Integrationstestprojekt übernommen. Gemeinsame Fixtures verlinkt, Katalog-Tempverzeichnisse pro Prozess abgegrenzt. CI und Performance-Anleitung an den neuen Projektpfad angepasst.
- Echte PostgreSQL-Sicherung und Wiederherstellung mit fiktivem Benutzer, Katalog, Fahrzeug, Fahrt, Besitz, Kilometerstand und eigenen/lizenzierten Bildern erweitert. Invalidierte Sitzungen müssen neu authentifiziert werden, gespeicherte Bilder und Daten bleiben abrufbar. Echte PostgreSQL-Unterbrechung zeigt HTTP 200 live/503 ready und nach Neustart wieder 200 ready. Der erste Wiederanlauftest scheiterte auf OrbStack, da automatisch gebundene Hostports bei Containerneustart wechseln (separat reproduziert); gezielte feste Portbindung im Test behebt das Problem.
- Release-Build (0 Warnungen, 0 Fehler). API-/Integrationstests einschließlich tatsächlichem Containerwechsel und DB-/Upstream-Ausfall bestanden. Erweiterte Container-Bildprüfung auf ARM64 und emuliertem AMD64 bestanden: JPEG, PNG, WebP und HEIC jeweils 1200×600 und 600×1200, kleines 320×240-Bild in beiden Renditionen unvergrößert, EXIF-Orientierung und Metadatenentfernung, Thumbnailgrößen aus tatsächlicher WebP-Datei. Der separat erweiterte Theme-Test wird im eigenen Slice abgeschlossen.
- Commit: `refactor: isolate api tests and verify full recovery`

## 19.12.2026 — Etappe 5, Systemdesign und drei Bildschirmgrößen
- Echte Chromium-Prüfung bei 1440 × 900, 820 × 1180 und 390 × 844. Hell/Dunkel folgt dem Systemwechsel; dauerhaft gewähltes helles Design bleibt nach Reload bei dunklem System erhalten. Anschließend Rückkehr zu Systemdesign und Schnellerfassung über die untere Navigation geprüft.
- Alle sechs Darstellungen fotografiert und visuell geprüft, Seiten ohne horizontale Überbreite. Kontrast der beiden Basis-Hintergründe mit Text sowie Primärfarbe mit Primärtext jeweils mindestens 4,5:1. Erste erweiterte Kontrastmessung unterstützte minifizierte dreistellige Hexfarben noch nicht; nach Korrektur neuer gezielter Test erfolgreich (1/1). Release-Build erfolgreich.
- Commit: `feat: verify responsive themes in chromium`

## 19.12.2026 — Etappe 5, Kontentrennung im Browserverlauf
- Beim Einfrieren eines Browserdokumentes für den Back/Forward-Cache wird dessen Inhalt verborgen. Bei Wiederherstellung wird der alte private React-Baum vor erneuter Anzeige abgebaut und die Sitzung frisch geladen. Schnellaufnahme speichert nur noch die Fahrzeug-ID im Router-Verlauf und lädt das Fahrzeug mit aktueller kontogebundener API-Berechtigung; frühere Navigationseinträge mit privatem Snapshot werden ebenfalls anhand der ID neu geprüft.
- Bun Typecheck, alle 33 Tests (203 Assertions) und Produktionsbuild bestanden. Tests simulieren verspätete Antwort des alten Kontos, Back/Forward-Cache-Wiederherstellung mit noch ausstehender Sitzungsprüfung und fremden historischen Navigationseintrag. Drei echte Chromium-Testfälle bestanden; Desktop führt zusätzlich tatsächlichen Keycloak-Logout, Anmeldung als anderes Konto im selben Browserkontext und Zurücknavigation zur vorherigen Schnellaufnahme mit anschließendem 404-Zustand aus.
- Commit: `fix: protect private state across browser history`

## 19.12.2026 — Technische MVP-Abnahme und finale lokale Vorschau

Code-Stand `d7d7c1f9f7752f5792d48f0e2e102b8f6085c9db` (Entwicklungsversion 0.1.0). Beide Linux-Architektur-Images sind mit dieser Commit-ID und Version gebaut. Die Abnahme verwendet fiktive persönliche Testdaten, echte isolierte PostgreSQL-16-/Keycloak-26.8.3-Container und die SHA-256-geprüften MeterApp-Referenzstände v2.154.0 und v2.155.0.

| Etappe | Prüfnachweis |
|---|---|
| 0 – Klärung | Architektur und Entwicklungswerkzeuge bestätigt, Nutzerentscheidungen in DECISIONS und delegierte Entscheidungen zur Betreiberabnahme in IMPLEMENTATION-DECISIONS dokumentiert. Lokale Git-Checkpoints auf `main`. |
| 1 – Basis | Locked Restore und Release-Build ohne Warnungen/Fehler. Ein `CarTrackDbContext`, Migrationen in `public`, PostgreSQL ohne zusätzliche Extensions, eingeschränkte Rolle, paralleler Start/Neustart/Upgrade, Sperr-Timeout und Fehler-/Schemaabbruch. `dotnet ef migrations has-pending-model-changes` meldet keine offenen Modelländerungen. Produktions-SPA im einzigen App-Image. |
| 2 – Auth | Reale Keycloak-API-Tests für Client-Rollen/Audience, JIT, isolierte Sitzungen, Rotation/Rollenentzug, Deaktivierung, CSRF, Logout, Wiederherstellung und Containerwechsel; kontrollierte Uhr für Sitzungsgrenzen und temporäre Fehler. Tatsächlicher Login der vorhandenen lokalen Keycloak-Vorschau bereits vom Betreiber bestätigt. Die finale Browserabnahme testet Konto-Wechsel mit Zurücknavigation. |
| 3 – Katalog | Reale Referenzimporte aller 16 Ressourcen und Wiederholungs-/Delta-Test mit stabilen IDs, Alias-/Typ-/Modelljahr-Suche, Quellenbedingungen, Ausfall-, Retirementschutz-, Import-/Migrationssperr-, Limits- und Retry-Prüfungen. Manuelle Admin-Importsteuerung und Laufhistorie. |
| 4 – Fahrzeughistorie | Domänen-, PostgreSQL- und authentifizierte API-Prüfungen für manuelle und katalogbezogene Profile, historische Daten/FIN, optionale Technik, Fahrstrecken, Besitz, Kennzeichen/Beobachtungen, atomare Schnellaufnahme, konkurrierende Schreibvorgänge, Versionskonflikte, gruppierte Löschung, Konfliktkorrektur, endgültige Löschung und konfigurierbare Bereinigung. Eigentümergrenzen auch bei Adminzugriff. |
| 5 – SPA | 33 Bun-Tests mit Typecheck, Produktionsbuild und drei echte Chromium-Abnahmefälle ohne Überspringen. Desktop 1440 × 900 und Smartphone 390 × 844 mit Kernabläufen; Tablet 820 × 1180 und beide Designs ebenfalls visuell und anhand der Basiskontraste geprüft. Jahreswerte und Schätzkennzeichen in Diagrammen, lokale Suche mit 300-ms-Verzögerung, getrennte persönliche Summen, responsive Navigation, DE/EN und Browser-Kontentrennung. Alle fünf vereinbarten p95-Messziele erreicht, siehe PERFORMANCE.md. |
| 6 – Bilder | ARM64 und emuliertes AMD64: tatsächliche JPEG-/PNG-/WebP-/HEIC-Uploads in Hoch-/Querformat einschließlich Orientierung, 320 × 240 ohne Hochskalierung und Metadatenentfernung. Byte- und Anzahlgrenzen, Deduplizierung, Hauptbild, Papierkorb, lokale Bildauslieferung und private API-Zugriffsgrenzen. Reale Commons-Abfrage mit sechs Vorschauen und erneuter Lizenz-/Hash-Prüfung; kontrollierte Antworten für Lizenzwechsel, Ausfall, Auswahl und dauerhafte Attribution. |
| 7 – Delivery | Beide Architektur-Images mit Version/Git-Commit und Non-Root-UID 1654. Alle drei Compose-Varianten mit finalem Image isoliert gestartet (Liveness/Readiness/SPA/Lizenzmanifest 200, anonyme private API 401, getrennte Test-/Produktionsvolumes). JSON-Logs, PostgreSQL-Unterbrechung/Wiederanlauf, Upstream-Ausfall und optionaler OTLP-Collector geprüft. Backup/Restore einschließlich Sitzungsinvalidierung und Versionskompatibilität. Sechs Release-Planungstests und actionlint 1.7.12 mit dokumentierter Queue-Ausnahme bestanden. |

**Gesamtergebnis:** 347 .NET-Tests erfolgreich, 0 Fehler, 0 übersprungen (83,447 s). 33 Bun-Tests erfolgreich, 0 Fehler, 203 Assertions bei lokaler Ausführung; beide Architektur-Builds führen Typecheck und dieselben Frontend-Tests aus. Zwei zusätzliche echte AMD64-Container-Smoke-Tests erfolgreich (emuliert). Sechs Release-Simulationen erfolgreich. Die ursprünglichen Fehlläufe für den Testport beim PostgreSQL-Neustart und den CSS-Kontrastparser sind in den einzelnen Checkpoints dokumentiert und wurden korrigiert.

**Vorschau:** Vor dem Imagewechsel geschütztes Custom-Backup außerhalb des Repositories erstellt und mit `pg_restore` in einer getrennten Datenbank wiederhergestellt. Die Zeilenzahlen aller `public`-Tabellen stimmten überein. Alte Sitzungen ausschließlich in der Wiederherstellungsdatenbank invalidiert, passendes vorheriges Image gestartet und Readiness 200 sowie anonyme API 401 geprüft. Anschließend die Vorschau mit dem finalen ARM64-Image auf dem vorhandenen Volume neu gestartet. Liveness, Readiness, SPA und Lizenzmanifest HTTP 200; anonyme private API HTTP 401. 15 Migrationen bis `20261218223945_AddVehicleImages`, angewandter öffentlicher Katalog v2.169.0 mit 51.869 aktiven Modellen und 27 gekennzeichneten Quellenlücken. Vorschau erreichbar unter `http://127.0.0.1:8080/`.

**Betreiberabnahme:** Die delegierten Entscheidungen sind in IMPLEMENTATION-DECISIONS.md zusammengefasst. Ein öffentlicher Betreiberkontakt aktiviert die optionale Wikimedia-Suche der konkreten Installation. Externe GitHub-/GHCR-Ausführung, tatsächliche Veröffentlichung, Prüfung der korrespondierenden nativen Quellpakete für die veröffentlichten Images und die öffentliche englische Dokumentation erfolgen im gesondert freizugebenden Veröffentlichungsschritt. Persönlicher Datenexport, Kontolöschung, persönlicher Massendatenimport, FIN-Decoder und PWA sind gemäß MVP-Abgrenzung zurückgestellt.

- Commit: `chore: document verified mvp acceptance`

## Betreiberabnahme und öffentliche README
- Der Betreiber hat das MVP und die dokumentierten Umsetzungsentscheidungen ausdrücklich abgenommen. Die README in englischer Sprache für interessierte GitHub-Besucher ausgearbeitet: Funktionsumfang, Architektur, Keycloak, lokale Vorschau, Self-Hosting, Konfiguration, Tests und Attribution. Verweise aus Third-Party Notices und PLAN an die englischen Überschriften angepasst.
- Markdown-Dateiverweise, aktualisierte README-Anker, Konfigurations- und CI-Variablennamen sowie `git diff --check` geprüft. Es wurden ausschließlich Dokumentationsdateien geändert.
- Commit: `chore: prepare public project readme`

## 20.12.2026 — Erster GitHub-CI-Lauf und Release-Vorbereitung
- GitHub-Lauf 50615362341: Frontend, Release-Planung, beide Architektur-Builds, ARM64-Authentifizierung und 346 von 347 .NET-Tests erfolgreich. Der erste Desktop-Chromium-Login scheiterte beim Warten auf das Keycloak-Benutzerfeld nach 15 Sekunden. Die nachfolgenden Browserfälle bestanden. AMD64-CI führt die Testprojekte deshalb sequenziell aus; der Browser wartet bei der Anmeldung bis zu 60 Sekunden auf das Loginfeld und die angemeldete Anwendung.
- Lokaler Release-Build mit SDK 10.0.405 (0 Warnungen, 0 Fehler), sechs Release-Planungstests und actionlint 1.7.12 mit der bereits dokumentierten Queue-Ausnahme bestanden. Sequenzieller Gesamttest: alle 344 Unit-, Integrations- und API-Tests bestanden. Die drei Browserfälle konnten zunächst wegen der lokal fehlenden Chromium-Revision 1259 nicht starten. Nach Installation der gepinnten Chromium-Version wurden alle drei Browserfälle separat erfolgreich ausgeführt (0 Fehler, 0 übersprungen). Die GitHub-CI muss die Korrektur noch bestätigen.
- Beide lokalen Acceptance-Images enthalten je 205 native Ubuntu-Binärpakete. Für die zusammen 146 unterschiedlichen Quellpaketversionen wurden die `.dsc`-Dateien und zugehörigen Quellarchive geprüft: 145 im regulären Ubuntu-Archiv, die ältere AMD64-Perl-Version im Ubuntu-Snapshot vom 19.12.2026. README und Drittanbieterhinweise an die freigegebene Veröffentlichung als 1.0.0 angepasst.
- Commit: `fix: stabilize ci browser authentication`

## 20.12.2026 — Native Release-Builds und gezielte Wiederholung
- Die GitHub-CI-Läufe für `main` (50618403440) und `v1.0.0` (50618403784) waren vollständig erfolgreich. Das lokal gebaute ARM64-Image `cartrack:1.0.0` bestand den isolierten Keycloak-/PostgreSQL-Containerwechseltest einschließlich Version, Commit und Lizenzabruf. Die native Paketliste entsprach der geprüften Acceptance-Liste.
- Beide daran anschließenden Release-Läufe (50619142790 und 50619221741) scheiterten im parallelen Multiarch-Docker-Build an denselben drei Bun-Test-Timeouts. Der Release-Workflow verteilt die Produktion jetzt auf native AMD64-/ARM64-Runner. Beide Images werden nach Digest veröffentlicht und anschließend unter der bestehenden Veröffentlichungssperre mit Version und Commit zu einem OCI-Index zusammengeführt. Alle bisherigen Tests im Dockerfile bleiben aktiv.
- Der Release-Workflow kann manuell anhand eines bereits erfolgreichen Push-CI-Laufs aus derselben Repository-Workflow-Datei erneut ausgeführt werden. Kandidat und aktueller Ref werden weiterhin geprüft. So bleibt der schon geprüfte erste Release-Tag unverändert. Acht Python-Planungs-/Validierungstests und actionlint 1.7.12 mit der bekannten Queue-Ausnahme erfolgreich.
- Commit: `fix: build release images on native runners`

## 20.12.2026 — Öffentliches Release 1.0.0 und stabile SPA-Prüfungen
- [Release-Lauf 50619770088](https://github.com/timia2109/cartrack/actions/runs/50619770088) vollständig erfolgreich. Beide nativen Builds veröffentlichten ihre Digests, der abschließende Veröffentlichungsjob erzeugte den gemeinsamen OCI-Index. [GitHub-Release v1.0.0](https://github.com/timia2109/cartrack/releases/tag/v1.0.0) veröffentlicht. Der unveränderte Release-Commit ist `3f303d3834f4b2ffa3d4473cfeee75ed7686fc50`.
- `ghcr.io/timia2109/cartrack:1.0.0`, `:1.0`, `:1` und `:latest` anonym geprüft: derselbe Index `sha256:41de69fe9fd586b288bd52a3fa6de205536e233ce7f45d7b2addcc844fa646cd` mit Linux AMD64/ARM64, Version 1.0.0 und vollständiger Commit-Annotation. Beide Varianten tatsächlich heruntergeladen; ihre je 205 nativen Paketzeilen stimmen exakt mit den zuvor geprüften Acceptance-Inventaren überein.
- Im neuen `main`-CI-Lauf 50619758713 traten im nativen Docker-Build zwei weitere Bun-Test-Timeouts auf. Die SPA-Tests erhalten deshalb ein einheitliches 30-Sekunden-Limit und DOM-Abfragen bis zu fünf Sekunden. Die beiden betroffenen Admin-Tests verwenden gezielte Bereichsabfragen und warten auf tatsächliche DOM-Entfernung beziehungsweise die abgeschlossene React-Aktion. Alle bisherigen fachlichen Prüfungen bleiben enthalten.
- Lokaler Typecheck, alle 33 Bun-Tests und Produktionsbuild bestanden. Der Proxytest benötigt lokale Loopback-Portbindung und wurde deshalb einmal außerhalb der Sandbox wiederholt. Beide Docker-Frontend-Stages einschließlich ARM64 und emuliertem AMD64 liefen mit 33 erfolgreichen Tests und Produktionsbuild durch; die abschließend ergänzte direkte Abwesenheitsprüfung im Admin-Test bestand separat.
- Commit: `fix: stabilize frontend checks during container builds`

## 21.12.2026 — Erweiterungen nach Version 1.0 spezifiziert
- Betreiber hat die fachlichen Anforderungen für zeitlich passende Dashboard-Kennzeichen, persönliche API-Schlüssel und Kilometerstands-API, portablen Fahrzeugprofilimport/-export, gemeinsamen Fahrzeugbesitz und einzeln geteilte Fahrten bestätigt.
- Als erste zusätzliche technische Katalogquelle ist die EEA vorgesehen. Die Entscheidung setzt eine Machbarkeitsprüfung der tatsächlichen Abfrage und des effizienten Variantenimports voraus. Der Endpunktabruf wurde in der Spezifikationsrecherche noch nicht bestätigt.
- Anforderungen, technische Entwurfsvorschläge und Abnahmekriterien in [POST-MVP.md](POST-MVP.md) festgeschrieben. Nutzerentscheidungen im Entscheidungslog ergänzt und bestehende Dokumentation mit dem zukünftigen Umfang verknüpft. Die Funktionen sind noch nicht implementiert. Die Umsetzungsplanung steht aus.
- Dokumentationsdiff, Verweise auf die Erweiterungsspezifikation einschließlich Anker und hinzugefügte Inhalte auf versehentliche Geheimnisse geprüft. Nur Markdown-Dateien geändert.
- Commit: `chore: document post-release requirements`

## 21.12.2026 — API-Dokumentation, Logo und iPhone-Homescreen spezifiziert
- Betreiber bestätigt die öffentliche Verfügbarkeit von OpenAPI und Scalar auch in Produktion, ein eigenständiges modernes minimalistisches CarTrack-Logo und die Installation als Online-Web-App auf dem iPhone-Home-Bildschirm.
- [Erweiterungsspezifikation](POST-MVP.md) um den bestätigten Umfang, technische Entwurfsvorschläge, offizielle Integrationsreferenzen und Abnahmekriterien ergänzt. Der Entscheidungslog enthält die drei Nutzerentscheidungen. Die Funktionen und das Logo sind noch nicht implementiert.
- Dokumentationsdiff, lokale Spezifikationslinks und versehentlich enthaltene Geheimnisse geprüft. Nur Markdown-Dateien geändert.
- Commit: `chore: specify api documentation and app branding`

## 21.12.2026 — Inkrementelle Umsetzung nach Version 1.0 geplant
- Die geplanten Etappen 8–18 in [PLAN.md](PLAN.md#erweiterungen-nach-version-10) ordnen alle bestätigten Erweiterungen nach ihren Abhängigkeiten, weisen prüfbare Ergebnisse und lokale Commit-Checkpoints aus und beschreiben die reale PostgreSQL-Migration sowie die neue Berechtigungsmatrix.
- Die frühe EEA-Machbarkeitsprüfung bleibt unabhängig von den übrigen Etappen. Der Umbau des gemeinsamen Fahrzeugmodells und seiner Zugriffspfade geht der gemeinsamen Kilometerstandshistorie und den Freigabefunktionen voraus. Die öffentliche API-Dokumentation wird bei späteren API-Änderungen fortgeführt.
- Verbleibende fachliche und betriebliche Detailentscheidungen mit Vorschlägen sind den betroffenen Etappen zugeordnet. Die Umsetzung ist noch nicht begonnen; die Reihenfolge ist zur Freigabe vorgesehen.
- Dokumentationsdiff, fortlaufende Etappennummern, Commit-Checkpoints, lokale Spezifikationsverweise und hinzugefügte Inhalte auf versehentliche Geheimnisse geprüft. Nur Markdown-Dateien geändert.
- Commit: `chore: plan post-release implementation stages`

## 21.12.2026 — Etappe 8: Historische Dashboard-Kennzeichen
- SDK 10.0.405 aus der bestehenden lokalen Testinstallation, Bun 1.4.4 und verfügbarer Docker-Daemon geprüft. Der Upgrade-Ausgangsstand ist `v1.0.0` mit der Migration `AddVehicleImages`.
- Das Dashboard zeigt aktuelle Fahrzeuge mit dem bisherigen Hauptkennzeichen sowie zeitlich belegte Kennzeichen bei Fahrereignissen. Die serverseitige Auswahl berücksichtigt Beobachtungen, mehrtägige und ungenau datierte Ereignisse, Primärkennzeichen und Mehrdeutigkeit. Die bestehende Zeitleisten- und Garage-Paginierung bleibt erhalten.
- Release-Build der Integrationstests und API-Tests ohne Warnungen/Fehler; gezielter PostgreSQL-16-Test und API-Test mit echtem Keycloak bestanden (je 1/1). Bun-Typecheck und gezielter Dashboard-Komponententest bestanden.
- Commit: \`feat: show contextual plates on dashboard\`

## 21.12.2026 — Etappe 8: EEA-Quellenprüfung
- Finaler Datenstand 2024Fv30 und CC BY 4.0 belegt. Hilfeseite und beide begrenzten Abfragen des Discodata-Dienstes meldeten HTTP 503. Konkrete Spalten, JSON-Format, Ergebnismenge und Effizienz konnten nicht validiert werden. Keine Rohdaten importiert oder gespeichert.
- Prüfbericht in [CATALOG-SYNC.md](CATALOG-SYNC.md#machbarkeitsprüfung-vom-21122026). Etappe 17 bleibt gemäß Plan offen bis zur erfolgreichen Quellenprüfung beziehungsweise Anbieterentscheidung. Unabhängige Etappen werden fortgesetzt.
- Commit: \`chore: document EEA source feasibility\`

## 21.12.2026 — Zwischenstand des Dashboard-Checkpoints korrigiert
- Eine gleichzeitig vorbereitete Import-Schaltfläche war bereits im ersten Dashboard-Commit enthalten. Der vorgezogene JSX-Import wird in einem eigenen Folgecommit aus dem Git-Zwischenstand entfernt; die vollständige Implementierung bleibt für Etappe 16 im Arbeitsbaum erhalten. Der geprüfte Dashboard-Slice ist damit eigenständig buildbar.
- Commit: \`fix: keep dashboard checkpoint self-contained\`

## 21.12.2026 — Etappe 9: Bildmarke und installierbare Online-Web-App
- Eigenständige blau-anthrazitfarbene Bildmarke und abgeleitete lokale Icons, Manifest, Favicon und Apple-Touch-Icon in Entwicklung sowie Produktionsbuild, einschließlich Manifest-MIME-Typ und iOS-Sicherheitsabständen. Installationsanleitung in README ergänzt.
- Bun-Typecheck, 37 Tests und Produktionsbuild bestanden. Release-Build ohne Warnungen/Fehler; Chromium mit echtem PostgreSQL und Keycloak prüft ausgelieferte Icons, Manifest, Standalone-Einstellung, sichtbares Logo und mobilen Viewport (1/1). Ein echtes iPhone steht nicht zur Verfügung; tatsächliche Installation, Start und Safari-Bedienung bleiben offen.
- Commit: \`feat: support home screen web app\`

## 21.12.2026 — Etappen 10–11: Persönliche API-Schlüssel und öffentliche Referenz
- Benannte, optional befristete API-Schlüssel lokal in PostgreSQL verwaltet; einmalige Anzeige, Widerruf, unabhängige Bearer-Authentifizierung und Berechtigungsprüfung über die gemeinsame Benutzer-ID. Browser- und Administrationsfunktionen verlangen weiterhin Browser-Anmeldung; erfolgreiche Bearer-Aufrufe persönlicher Routen benötigen keinen CSRF-Token.
- OpenAPI und Scalar mit lokaler Paket- und Lizenzlieferung im Produktionshost registriert; typisierte fachliche Antwortschemata, Bearer-/Cookie-/CSRF-Hinweise und Fehler-/Versionsmetadaten ergänzt. README und Wiederherstellungshinweise aktualisiert.
- Isolierter Git-Index: Locked Restore, Release-Build (0 Warnungen/Fehler), beide realen API-/Keycloak-/PostgreSQL-Prüfungen, Bun-Typecheck und 3 Frontendtests bestanden. Chromium prüfte den tatsächlichen Scalar-Bearer-Eingabedialog samt Send-Button, HTTP 200 über dieselbe Origin, lokale Assets, keine externen Requests und leeres Tokenfeld nach Reload. Zwei zusätzliche MVP-Authentifizierungsregressionstests bestanden. Vollständige kombinierte Abnahme folgt in Etappe 18.
- Commit: \`feat: add personal API keys and public API reference\`

## 21.12.2026 — Etappe 12: Physische Fahrzeugidentität und Migration
- Separate physische Fahrzeugidentität mit alter persönlicher Fahrzeug-ID als Startreferenz. Die additive Migration übernimmt auch gelöschte Fahrzeuge, bestehende FIN-Konfliktregeln und sämtliche persönlichen Kindreferenzen. Neue Fahrzeuge erhalten atomar eine eigene Identität; endgültige Löschung bereinigt verwaiste physische Referenzen. Historien- und Profiländerungen verwenden die physische und persönliche Zeilensperre in derselben Transaktion.
- Reale PostgreSQL-Migration aus `AddVehicleImages` mit parallelen Hosts, fiktiven identischen FINs in zwei Konten, historischen Datumsbestandteilen, privaten Texten, Fahrt und Löschgruppe. Original-IDs, Versionskennungen und Kontengrenzen geprüft. Isolierter Git-Index: Locked Restore, Release-Build (0 Warnungen/Fehler), 5 PostgreSQL-Integrationstests für Upgrade, Fahrzeugpersistenz und Kennzeichenausgabe bestanden. Gemeinsame Mitgliedschaften folgen getrennt.
- Commit: \`refactor: introduce physical vehicle identity\`

## 21.12.2026 — Etappe 13: Fahrzeugkilometerstände
- GET und POST `/api/v1/vehicles/{vehicleId}/odometer` lesen den letzten bestimmbaren Kilometerstand und ergänzen eine zeitgestempelte Fahrzeugmessung. Vorhandene Besitzmesswerte bleiben in persönlichen Perioden erhalten und erscheinen mit ursprünglicher historischer Datumsgenauigkeit in der gemeinsamen Übersicht. Wiederholungs-ID verhindert doppelte Speicherung. Die SPA zeigt Messverlauf und Erfassungsdialog.
- Realer PostgreSQL-Test für fehlende/fremde Daten, parallele idempotente Speicherung, widersprüchliche Wiederholung, Rückdatierung/Rücklauf und mehrdeutige Reihenfolge. Typecheck und gezielter Bun-Komponententest bestanden; gemeinsame Mitglieder werden zusätzlich in Etappe 14 geprüft.
- Commit: \`feat: track physical vehicle odometer history\`

## 21.12.2026 — Etappen 14–16: Freigaben, Historische Fahrzeugstände und Profilaustausch
- Lokale Benutzersuche, persistierte Einladungen und transaktionale Annahme, Ablehnung und Rücknahme. Gemeinsame Fahrzeugprojektionen replizieren Profil, Technik, Kennzeichen und Galerie unter derselben physischen Zeilensperre. Persönliche Notizen und Spitznamen bleiben separat. Gemeinsame Kilometerstände erscheinen bei aktiven Besitzern; das Besitzende trennt ein historisches Fahrzeug einschließlich Bild- und Kilometerstandsreferenzen ab. Reguläre Löschung bleibt dem letzten Mitglied vorbehalten. Gemeinsam entfernte Bilder erscheinen in der persönlichen Papierkorbprojektion der aktiven Besitzer. Wiederherstellung und Purge werden innerhalb der bestehenden Recycling-Mechanismen synchronisiert.
- Die Annahme einer Fahrteinladung überträgt genau eine Ereignis-ID. Die Fahrerzuordnung erscheint in der rechtmäßig zugänglichen ursprünglichen Fahrzeugchronik. Der bestätigte Fahrer besitzt sein unabhängiges historisches Profil und seine persönliche Fahrtstatistik. Explizit ausgewählte Bilddaten und belegte Kennzeichen bleiben darin unabhängig erhalten.
- Portabler ZIP-Export und transaktionaler Import mit optionaler FIN/Kennzeichen, lokalem Katalogabgleich, optimierten Bildern und Attribution. Private Texte, Freigaben, Personenreferenzen und Historie werden nicht übertragen. Dokumentiert in [PROFILE-EXCHANGE.md](PROFILE-EXCHANGE.md).
- Release-Build (0 Warnungen/Fehler), 2 reale PostgreSQL-Integrationstests für die Einladungs-, Profil-, Papierkorb-, Bildsnapshot- und Purge-Szenarien, 2 Keycloak-/API-Prüfungen mit Bearer und Cookie sowie ZIP-/Backup-Roundtrip-Prüfungen gegen zwei getrennte PostgreSQL-Datenbanken (2/2) bestanden. Vollständige kombinierte Abnahme folgt in Etappe 18.
- Commit: `feat: add shared ownership and portable historical profiles`

## 21.12.2026 — Etappen 14–16: Bedienoberfläche und Browserprüfung
- Benutzerverzeichnis, eingehende und ausgehende Einladungen, Fahrerzuordnung, Besitzliste, Besitzende, historischer Profilstand, gemeinsamer Bildpapierkorb und portabler ZIP-Austausch in der deutsch- und englischsprachigen SPA integriert.
- Bun-Typecheck, 42/42 Tests mit 272 Assertions und Produktionsbuild bestanden. 7/7 echte Chromium-Fälle mit PostgreSQL und Keycloak (42,296 s, keine Überspringung) einschließlich Eigentümerwechsel, gemeinsamer Messwerte, eingefrorenem Besitzstand, Fahrteinladung und ZIP-Download/-Import. Der Mobilablauf wurde in deutscher Sprache geprüft und ein Screenshot visuell kontrolliert.
- Commit: `feat: add sharing and profile exchange interface`

## 21.12.2026 — Etappe 17: Wiederholte EEA-Quellenprüfung
- Die öffentliche Discodata-Hilfeseite sowie beide begrenzten Abfragen wurden wiederholt. Alle Antworten blieben HTTP 503; die einzelnen Laufzeiten sind in [CATALOG-SYNC.md](CATALOG-SYNC.md) festgehalten. Der verifizierte Datenzugang für den Import fehlt weiterhin. Etappe 17 bleibt bis zur erfolgreichen Quellenprüfung beziehungsweise Anbieterentscheidung offen.
- Commit: `chore: record repeated EEA source outage`

## 21.12.2026 — Etappe 14: Geplantes Besitzende und gemeinsamer Papierkorb
- Vor direkten Papierkorbabfragen und vor der persönlichen Papierkorbliste werden fällige gemeinsame Mitgliedschaften unter derselben physischen Fahrzeugsperre getrennt. Der ehemalige Besitzer verliert so sofort den Zugriff auf vor der Trennung gemeinsam gelöschte Ressourcen. Aktive Besitzer können diese weiterhin wiederherstellen und permanent löschen.
- Release-Build (0 Warnungen/Fehler), beide erweiterten PostgreSQL-Fälle bestanden (2/2). Die kontrollierte Uhr überschreitet das geplante Besitzende; Bildwiederherstellung, synchronisierter Bild-/Kennzeichen-Purge, fremde Direkt-ID, historisches Bild und Messwerte wurden geprüft.
- Commit: `fix: enforce scheduled ownership end in recycle bin`

## 21.12.2026 — Etappen 15–16: Erweiterte Transfer- und Archivprüfungen
- Die ZIP-Einträge werden zusätzlich gegen die CRC32-Prüfsumme des Verzeichniseintrags validiert. Ein verändertes Manifest-CRC führt zum vollständigen Abbruch. Die OpenAPI-Tests prüfen die ZIP-Medientypen, Antwortschemata, Statuscodes und den persönlichen Bearer-Zugriff. Nativer WebP-Decoder und bereitgestelltes Produktionsimage wurden mithilfe einer portablen Bilddatei geprüft.
- Ein zusätzlicher PostgreSQL-Fall überträgt eine Fahrt an einen bereits aktiven Mitbesitzer desselben Fahrzeugs einschließlich FIN-Kollision mit dessen lebendem Profil. Wiederholte Annahme liefert dieselbe Fahrtprojektion. Die Chronik zeigt beide Fahrer; Fahrtenzahl und persönliche Fahrstrecke verbleiben beim jeweiligen Fahrer.
- Release-Build (0 Warnungen/Fehler), 2/2 gezielte ZIP-/OpenAPI-/Keycloak-Tests (20,2 s), 1/1 erweiterter PostgreSQL-Transferfall und nativer AMD64-Bilddecoder-Containerfall bestanden. Die abschließende Gesamtprüfung steht in Etappe 18.
- Commit: `fix: validate portable archive checksums and transfer coverage`

## 21.12.2026 — Etappe 16: Abbruch während der Importtransaktion
- Der reale ZIP-/Keycloak-/PostgreSQL-Test bricht die HTTP-Anfrage kontrolliert ab, nachdem ein SaveChanges-Interceptor eine tatsächliche Datenbankschreiboperation innerhalb der Importtransaktion beobachtet hat. Die Zahl der Fahrzeuge, physischer Identitäten, technischen Datensätze, Kennzeichenzuordnungen und Bilddaten bleibt exakt unverändert. Zwei unmittelbar folgende konkurrierende vollständige Importe erzeugen genau ein neues Fahrzeug; damit ist auch der Wiederanlauf nach dem Abbruch geprüft.
- Release-Build (0 Warnungen/Fehler), erweiterter API-Test 1/1 erfolgreich (22,334 s).
- Commit: `fix: verify rollback after interrupted profile import`

## 21.12.2026 — Etappe 18: Berechtigungsmatrix mit sechs Konten
- Reale PostgreSQL-/Keycloak-API-Prüfung mit A und B als aktiven gemeinsamen Besitzern, C als ehemaligem Besitzer, D als bestätigtem Fahrer, E als unbeteiligtem Administrator und F mit offener Einladung. Alle sechs Konten verwenden reguläre Cookie-Sitzungen und persönliche Bearer-Schlüssel.
- Private Direkt-IDs, technische Daten, Kennzeichen, Bilder und binäre Inhalte, Kilometerstände, Benutzer-/Fahrzeughistorie, Suche, Statistik, Export, Besitzende, Einladungsinformationen und Papierkorb geprüft. Persönliche Fahrtnotizen des bestätigten Fahrers erscheinen ausschließlich in dessen persönlichem Datensatz. Aktive gemeinsame Änderungen verändern weder den Fahrzeug- noch den Bildstand der historischen Referenzen. Die abgelehnte Einladung erteilt keine Berechtigung. Eine gemeinsame Bildreferenz wird per API-Schlüssel wiederhergestellt und gelöscht sowie per Cookie endgültig bereinigt; die historischen Bilddaten von C und D sind danach unverändert verfügbar.
- Release-Build (0 Warnungen/Fehler), 1/1 Matrix-Test (20,807 s, keine Fehler oder Überspringung). README sowie Datenmodell an die implementierte Benutzersuche, gemeinsamen Bildpapierkorb und Austauschformat angepasst.
- Commit: `fix: verify shared access across six accounts`

## 22.12.2026 — Etappe 18: Lokale kombinierte Abnahme nach Version 1.0

Die produzierbaren Artefakte dieser Prüfung wurden aus dem Code-Commit `2058105b5a39eeab58ff7b748e3683fda783e198` gebaut. Die nachfolgenden Checkpoints `ab13374` und `4982013` ergänzen Testfälle und Dokumentation zum gleichen Anwendungscode. Eine neue Produktversion, ein Git-Tag und die Veröffentlichung sind nicht Bestandteil dieser lokalen Prüfung.

| Etappe | Prüfnachweis und verbleibende Punkte |
|---|---|
| 8 – Dashboard | Kontextabhängige historische Kennzeichenanzeige, gezielter PostgreSQL- und API-Test und Frontend-Komponententest bestanden. |
| 9 – Web-App | Manifest, Icons und Standalone-Ansicht im Produktionsimage und Chromium mit Desktop-/Mobilviewport geprüft. Physische iPhone-Installation, Safari-Anmeldung/Abmeldung, Kontowechsel, Bildschirmtastatur und Verbindungsabbruch auf einem echten Gerät bleiben offen. Die lokale CoreDevice-Geräteinventur zeigte vier bekannte iPhones als nicht verbunden, kein iPhone am USB-Anschluss. |
| 10–11 – API-Schlüssel und Referenz | Persönliche Schlüssel über Browserverwaltung, Cookie-/Bearer-API-Zugriffe, öffentliche lokale OpenAPI und Scalar geprüft. Die Wiederherstellung invalidiert alte Schlüssel und Sitzungen entsprechend der dokumentierten Betriebsregel. ZIP-Schemata und Autorisierungsmetadaten zusätzlich geprüft. |
| 12–13 – Physische Identität und Messungen | Reale additive PostgreSQL-Migration aus Version 1.0, Parallelität und Kontentrennung geprüft. Historische und neue Messwerte, Zeitgenauigkeit, Reihenfolge, Wiederholungs-ID und Konflikte geprüft. |
| 14–15 – Freigaben | PostgreSQL, Chromium und reale Keycloak-Sechs-Konten-Matrix mit Cookie/Bearer. Gemeinsame Änderungen, geplantes Ende, eingefrorene Profile und Bilder, getrennte private Fahrtnotizen und Fahrstrecken, fremde Direkt-ID, Suche, Export und Papierkorb/Purge geprüft. Der historische Ablösungsstand bei rückwirkender Korrektur eines Besitzzeitraums ohne vorhandene Profildatierung ist als fachliches Detail zur Abnahme offen (siehe IMPLEMENTATION-DECISIONS). |
| 16 – Austauschformat | Zwei getrennte PostgreSQL-Datenbanken, unterschiedliche Katalog-IDs, manuelles Fallback, selektive FIN/Kennzeichen, Bildbytes und Attribution, CRC-/Größen-/Format-/Pfadprüfung, Duplikat- und Parallelkonflikt sowie kontrollierter HTTP-Abbruch nach Datenbankschreiboperation und Wiederholung bestanden. Nativer Decoder im AMD64-Produktionsimage geprüft. |
| 17 – EEA | Offen. Mehrere öffentliche Testabrufe der Hilfeseite und begrenzter SQL-Abfragen ergaben HTTP 503. Die alternative offizielle Jahresstand-Abfrage lieferte ebenfalls 503. Der Elastic Data Viewer und der dokumentierte Proxy scheiterten bei der TLS-Verbindung; der EU-Datenkatalog lieferte nur Metadaten und Links. Feldsemantik, Paging, Deduplizierung und Referenzdataset bleiben unbelegt. Der MeterApp-Betrieb bleibt unabhängig davon verfügbar. |
| 18 – Betrieb | Locked Restore aller 11 Projekte und Release-Build (0 Warnungen, 0 Fehler), 97/97 Unit- und 214/214 echte PostgreSQL-Integrationstests (89,534 s, keine Skips), 42/42 Bun-Tests mit 272 Assertions und Produktionsbuild, auch in beiden Architektur-Images. Zwei Linux-Produktionsimages (AMD64 und ARM64, Non-Root-UID 1654) mit korrektem Git-SHA gebaut. Die Paketlisten mit je 205 nativen Zeilen entsprechen den zuvor geprüften veröffentlichten 1.0.0-Inventaren. Alle drei Compose-Varianten isoliert gestartet: Liveness, Readiness, SPA, Lizenzmanifest, OpenAPI, Scalar und PWA-Ressourcen 200; anonyme persönliche API 401. Während DB-Unterbrechung Liveness 200, Readiness 503, nach Wiederanlauf Readiness 200. Separate Test-/Standalone-Volumes geprüft. |

**Gesamtläufe und Wiederholungen:** Ein früherer vollständiger Keycloak-API-Lauf umfasste 44 Fälle (43 bestanden, ein Metadatenfehler, keine Skips). Der Containerwechseltest erwartete fälschlich den Entwicklungswert `postrelease-local`, den der Host als ungültige Git-SHA nicht ausgibt. Mit vorliegenden echten Git-Commit-Metadaten wurden der Containerwechsel und der native Profilaustausch in der finalen AMD64-Variante erneut ausgeführt und bestanden (2/2, 56,940 s). Die anschließend gezielt erweiterten ZIP-/OpenAPI-, Abbruch- und Sechs-Konten-Fälle bestanden separat. Im früheren vollständigen Chromium-Projektlauf waren 8/8 Fälle erfolgreich (44,170 s); der abschließende Chromium-Lauf bestand ebenfalls mit 8/8 Fällen (43,681 s, keine Skips). Im erweiterten API-Gesamtlauf bestanden 44/45 Fälle; die hinzugekommene Matrix hatte einen bereits absichtlich deaktivierten Keycloak-Testbenutzer als Fahrer wiederverwendet. Der Fahrer verwendet jetzt ein eigenes, von den Deaktivierungsprüfungen unabhängiges Fixture-Konto. Die vollständige Wiederholung mit dem korrekten ARM64-Produktionsimage und der isolierten Test-Fixture bestand: 45/45 reale API-/Keycloak-Fälle (77,822 s).

**Gesamtergebnis:** 364/364 .NET-Tests erfolgreich, keine Fehler und keine Skips (97 Unit, 214 PostgreSQL, 45 API/Keycloak, 8 Chromium), 42/42 Bun-Tests mit 272 Assertions, 8/8 Release-Planungsfälle und 2/2 zusätzliche AMD64-Runtime-Fälle. Für den neuen Code sind damit die beschriebenen automatisierten und betrieblichen Abnahmedurchläufe abgeschlossen. Die tatsächliche iPhone-Abnahme, Etappe 17 und das aufgeführte historische Detail bleiben aus den genannten Gründen offen.

- Commit: `fix: isolate sharing fixture and document acceptance`

## 22.12.2026 — Etappe 14: Rückwirkend bestätigter historischer Fahrzeugstand
- Das in der bisherigen Abnahme noch offene Detail ist umgesetzt. Die bisherige Beendigungsroute unterstützt nun auch ein rückwirkendes tagesgenaues Datum mit expliziter historischer Profilauswahl. Der ehemalige Besitzer bestätigt aktuelle Profil- und Technikangaben als zum Abgabedatum bekannt oder übernimmt nur die minimale Fahrzeugidentität. Bilder werden bei Bestätigung einzeln ausgewählt, fremde Bild-IDs abgelehnt. Persönliche Texte bleiben erhalten. Eindeutig nach dem Datum liegende oder zeitlich nicht belegbare gemeinsame Messwerte und Kennzeichenzuordnungen werden nicht übernommen. Das zu diesem Zeitpunkt nicht belegte Hauptkennzeichen und spätere Gültigkeitsenden bleiben unbekannt. Die aktiven gemeinsamen Projektionen behalten ihre Daten. Bei einer rückwirkenden oder undatierten Auflösung über die allgemeinen Besitzperioden bleibt die Mitgliedschaft bis zur ausdrücklichen Entscheidung über den historischen Stand bestehen.
- Deutsche und englische Benutzeroberfläche verlangt bei Rückdatierung eine aktive Auswahl. Die heutige oder geplante Abgabe bleibt unverändert. Kein neuer Datenbank-Migrationsschritt erforderlich.
- Release-Build (0 Warnungen/Fehler), 4/4 gezielte PostgreSQL-Sharing-Fälle (einschließlich bestätigtem und unbekanntem Profil, getrennter Datenlage, fremder Bild-ID und allgemeiner Historienroute), 1/1 API-/Keycloak-/Bearer-Fall mit fehlender Bestätigung und erfolgreicher Rückdatierung, Bun-Typecheck, 4/4 gezielte Sharing-Komponentenfälle und Produktionsbuild bestanden. Der vollständige Wiederholungslauf der Etappe 18 folgt für den aktualisierten Code-Commit.
- Commit: `fix: preserve confirmed retroactive ownership snapshots`

## 23.12.2026 — Etappe 18: Vollständige erneute Abnahme nach rückwirkender Besitzabgabe

Geprüfter Produktionscode `1dc3d1d75581ee03ecba43510e00ab855c2027dd`. Nach dem Neustart der lokalen Umgebung wurden das SDK 10.0.405, die gepinnte Chromium-Revision und die beiden MeterApp-Referenzarchive v2.154.0 und v2.155.0 erneut bereitgestellt. Beide Referenzarchive einschließlich Datapackage bestanden die SHA-256-Prüfung. Das ARM64- und AMD64-Produktionsimage wurde jeweils aus einem Git-Archiv dieses Commits erneut gebaut.

| Prüfbereich | Ergebnis |
|---|---|
| Build und Frontend | Locked Restore aller 11 Projekte, Release-Build mit 0 Warnungen/Fehlern, Bun-Typecheck, 43/43 Bun-Tests mit 278 Assertions und Produktionsbuild erfolgreich. |
| .NET-Unit- und Integrationstests | 97/97 Unit-Tests (0,113 s), 216/216 PostgreSQL-Integrationstests (80,619 s), einschließlich der zwei neuen Rückdatierungsfälle mit bestätigtem beziehungsweise unbekanntem historischen Profil. Echte Referenzimporte, Migration, Sperren, Konflikte, Messwerte, gemeinsame Ressourcen und Papierkorb geprüft. |
| API und Authentifizierung | 45/45 reale API-/Keycloak-Tests (74,158 s) einschließlich Sechs-Konten-Berechtigungsmatrix, HTTP-Rückdatierungsanfrage, fehlender Bestätigung, eingefrorenem Fahrzeugstand, ARM64-Containerwechsel, nativem Bilddecoder, Profiltransfer und Backup/Restore mit Schlüssel- und Sitzungsinvalidierung. |
| Chromium | 8/8 Browserfälle (39,980 s), einschließlich Desktop-/Mobilansicht, Anmeldung, Kontentrennung, Freigaben, historischer Ansicht und ZIP-Austausch. |
| Betriebsimages | Beide Images Linux/ARM64 und Linux/AMD64 mit UID 1654 und korrekter Commit-ID geprüft. Je 205 native Paketzeilen entsprechen exakt den bereits abgenommenen Vorgängerimages. Zusätzlich 2/2 AMD64-Containerwechsel- und native Decoder-/ZIP-Tests (58,086 s). |
| Compose und Ausfall | Alle drei Compose-Varianten isoliert gestartet. Liveness, Readiness, SPA, Lizenzmanifest, OpenAPI, Scalar, Web-App-Manifest und sämtliche geprüften Icons lieferten HTTP 200; anonyme persönliche API HTTP 401. Getrennte Test-/Produktionsvolumes. Kontrollierter PostgreSQL-Stopp ergab Liveness 200 und Readiness 503; Wiederanlauf erneut Readiness 200. |
| Release-Planung | 8/8 Simulationstests erfolgreich. Workflow-Dateien seit vorheriger Abnahme unverändert. |

**Gesamtergebnis:** 366/366 .NET-Tests erfolgreich, 0 Fehler und 0 übersprungen; 43/43 Bun-Tests, 8/8 Release-Planungstests und 2/2 zusätzliche AMD64-Runtime-Tests erfolgreich. Die rückwirkende Besitzabgabe ist damit implementiert und geprüft. Als offene externe Abnahmepunkte verbleiben Etappe 17 (EEA-Datenzugang nicht verifizierbar) und die reale iPhone-Installation aus Etappe 9. Die Veröffentlichung eines neuen Releases benötigt die gesonderte Betreiberfreigabe.

- Commit: `chore: verify retroactive ownership acceptance`

## 26.12.2026 — Freigabe von Version 1.1.0

- Der Betreiber hat die Veröffentlichung von `v1.1.0` freigegeben. Seit dem geprüften Produktionsstand `1dc3d1d` wurden ausschließlich Dokumentationsänderungen für die Abnahme und Versionierung vorgenommen. Die README nennt das versionierte Image für das Upgrade. Der Git-Tag liefert die Produktionsversion.
- 8/8 lokale Tests der Release-Planung bestanden. Die Veröffentlichung und die Prüfung der Images folgen nach der GitHub-CI. Die EEA-Anbindung bleibt wegen der ausgefallenen Quelldienste zurückgestellt. Die Installation auf einem echten iPhone steht noch aus.
- Commit: `chore: prepare CarTrack 1.1.0 for release`

## 26.12.2026 — Zeitabhängige CI-Prüfungen bei der Freigabe

- Die ersten beiden CI-Läufe für `v1.1.0` und der erste Lauf für `main` meldeten zwei statt drei Fahrzeuge nach dem Upgrade. Beide Testhosts bereinigen beim Start den Papierkorb. Das Testfahrzeug mit Löschdatum 02.01.2025 lag außerhalb der 30-Tage-Frist und konnte vor der Abfrage entfernt werden. Die Migration übernimmt alle Fahrzeug-IDs. Der Test verwendet jetzt einen aktuellen UTC-Zeitpunkt und prüft weiterhin alle drei Fahrzeuge einschließlich der gelöschten Gruppe.
- Im ersten Tag-Lauf zerstörte der ausgelöste Seitenwechsel den Chromium-Ausführungskontext von `history.go()`. Der Kontowechseltest öffnet den zuvor verifizierten Verlaufseintrag jetzt direkt über die Chromium-Sitzung und prüft weiter den gesperrten Zugriff und die Abwesenheit des fremden Fahrzeugs.
- Isolierte Prüfung der beiden Teständerungen auf Basis von `968d5a1`: Locked Restore, Release-Build (0 Warnungen, 0 Fehler), 1/1 PostgreSQL-Migrationsfall und 2/2 Chromium-Fälle mit Keycloak und PostgreSQL bestanden. Anwendung, Schema und Tag bleiben auf ihrem bisherigen Stand.
- Commit: `fix: stabilize migration retention and browser history checks`
