# Entscheidungen und offene Fragen

Stand 17.12.2026. Nutzerentscheidungen verbindlich; Vorschläge erst nach Freigabe als entschieden markieren. Neue Antworten mit Datum und Begründung dokumentieren. Keine Wiederholung bereits entschiedener Fragen.

## Festgelegt durch Nutzer / Gespräch
- CarTrack dokumentiert gefahrene konkrete Autos und Besitzzeiträume, kein tägliches Fahrtenbuch eigener Autos.
- Wiederholte Fahrten mit demselben Auto ergänzen dessen Historie; Kennzeichen zeitlich zuordenbar, Wiedervergabe möglich; FIN/Technik optional.
- MeterApp Vehicle DB als Startquelle; regelmäßiger automatischer Background-Import in eigene Tabellen in `public`, lokaler Delta-Sync. Bilder pro Fahrzeug freiwillig.
- ASP.NET Core, .NET-Projekte fachlich getrennt, EF Core, genau ein DbContext/eine DB. Modularer Monolith. Kein eigener Worker-Prozess; BackgroundService innerhalb des Backends.
- React (kein Next.js), Bun als Paketmanager/Bundler, Tailwind CSS und daisyUI. Produktions-SPA durch ASP.NET Core ausgeliefert. Ein CarTrack-Container.
- Keycloak zur Anmeldung, mehrere Nutzer möglich. Keine eigene Passwortverwaltung.
- GitHub als Repository/Container-Build-Plattform. Regelmäßige echte lokale Commits, bei Unklarheiten fragen statt Annahmen.

- 17.12.2026 – Der ASP.NET-Core-Host führt ausstehende EF-Core-Migrationen beim Anwendungsstart selbst aus. So entfällt ein separater Migrationscontainer.
- 17.12.2026 – Eine eigene Test-Compose-Datei baut den lokalen Arbeitsstand und startet CarTrack mit einer isolierten PostgreSQL-Testdatenbank. Damit können Änderungen vor dem Commit im Browser geprüft werden. Ab Etappe 2 wird ein vorhandener Keycloak konfiguriert, um einen zusätzlichen lokalen Dienst zu vermeiden.
- 17.12.2026 – .NET 10 LTS als einheitliche Backend-Basis für langfristige Unterstützung und reproduzierbare Builds mit per `global.json` festgelegter SDK-Version.
- 17.12.2026 – Projektstruktur in [ARCHITECTURE.md](ARCHITECTURE.md#verbindliche-projektstruktur) bestätigt. Getrennte Projekte in einer Solution halten die Fachlogik unabhängig vom Datenzugriff und machen den MeterApp-Adapter isoliert testbar. CarTrack.VehicleImages entsteht erst mit dem Bildfeature.
- 17.12.2026 – ASP.NET Core Minimal APIs mit fachlich gruppierten Endpunkten. Eigene Dateien je Fachbereich halten `Program.cs` übersichtlich und erlauben gemeinsame Zugriffsregeln pro Gruppe. Die konkreten Routen bleiben offen.
- 17.12.2026 – [Backend-Tests](ARCHITECTURE.md#backend-tests) mit xUnit und integrierten Assertions, NSubstitute, Microsoft.AspNetCore.Mvc.Testing und Testcontainers.PostgreSql. Eigene kurzlebige Container ermöglichen realistische Datenbanktests unabhängig von der lokalen Vorschau.
- 17.12.2026 – [NuGet und Build-Konventionen](ARCHITECTURE.md#nuget-und-build-konventionen) bestätigt. Zentrale Paketversionen und Compilerregeln halten die Projekte konsistent. Eingecheckte Lockfiles machen die Auflösung der Abhängigkeiten reproduzierbar.
- 17.12.2026 – [Frontend-Tests](ARCHITECTURE.md#frontend-tests) mit `bun test`, React Testing Library und `happy-dom`. Playwright für .NET mit xUnit nutzt das bestehende Testkonzept für Browserabläufe, zunächst in Chromium.
- 17.12.2026 – Deutsch und Englisch ab MVP mit i18next und react-i18next. Die Browsersprache bestimmt die Vorauswahl mit Englisch als Fallback. Nutzer können sie ändern. Getrennte Übersetzungen und stabile Fehlercodes erleichtern weitere Sprachen.
- 17.12.2026 – Quellcode, Kommentare und Commits auf Englisch. Für das öffentliche Repository werden README und technische Dokumentation auf Englisch verfasst. Die aktuelle Spezifikation bleibt zur gemeinsamen Prüfung bis zum Planungsabschluss auf Deutsch.
- 17.12.2026 – ASP.NET Core übernimmt als BFF die Keycloak-Anmeldung über OIDC mit Authorization Code Flow, PKCE und Client Secret. Die gemeinsame Origin erlaubt Cookie-Sitzungen ohne Tokenverwaltung in React. CSRF-Schutz, persistente Data-Protection-Schlüssel und zentraler Logout sind verbindlich.
- 17.12.2026 – Zugang nur mit der Rolle `user` des konfigurierten CarTrack-Clients. So lässt sich der Zugriff in Keycloak gezielt vergeben, auch wenn weitere Anwendungen denselben Realm nutzen.
- 17.12.2026 – JIT-Provisioning nach Rollenprüfung mit dem [lokalen Benutzermodell](DATA-MODEL.md#private-entitäten-kern). Die Zuordnung über `(Issuer, Subject)` hält Fahrzeuge und Einstellungen auch bei Namensänderungen mit derselben Identität verbunden. Rollenentzug löscht keine Daten.
- 17.12.2026 – Technische Administration im MVP erfordert die CarTrack-Client-Rollen `user` und `admin`. Importsteuerung und Betriebsinformationen sind damit von privaten Fahrzeugdaten getrennt. Benutzer und Rollen bleiben in Keycloak, Systemeinstellungen in der Deployment-Konfiguration.
- 17.12.2026 – [Laufende Sitzungen](ARCHITECTURE.md#laufende-sitzungen) mit konfigurierbaren Grenzen von 7 Tagen Inaktivität und 30 Tagen Gesamtdauer. Die erneute Prüfung nach 15 Minuten bei Nutzung begrenzt die Dauer veralteter Rechte. Bei fälliger Prüfung ohne erreichbaren IdP bleibt der Zugriff gesperrt.
- 17.12.2026 – Data-Protection-Schlüssel in PostgreSQL in der Tabelle `DataProtectionKeys` über den bestehenden `CarTrackDbContext` und dessen Migrationen speichern. So bleibt der Schlüsselring bei Containerwechseln ohne zusätzliches App-Volume erhalten.
- 17.12.2026 – Variante A für Produktion und lokale Tests. CarTrack speichert den Data-Protection-Schlüsselring unverschlüsselt in PostgreSQL. Damit entfällt die Verwaltung eines separaten Zertifikats oder Schlüsseldienstes. Der Schutz der Sitzungscookies bleibt aktiv.
- 17.12.2026 – [Keycloak-Konfiguration](DELIVERY.md#keycloak-konfiguration) über Umgebungsvariablen mit konfigurierbaren Rollennamen. Bestehende Realms bleiben unter Kontrolle des Betreibers. Für die lokale Vorschau wird ein eigener Client empfohlen.
- 17.12.2026 – Berechtigungen über den Refresh-Token-Flow mit neu ausgestellten, validierten Tokens prüfen. Verschlüsselte serverseitige Speicherung und Rotation erlauben die erneute Prüfung ohne Keycloak-Adminrechte.
- 17.12.2026 – Variante A für `UserSessions` in PostgreSQL. ASP.NET Core Data Protection verschlüsselt Refresh-Tokens mit dem vorhandenen Schlüsselring ohne zusätzliches Secret. Eine vollständige Datenbanksicherung enthält damit auch das zur Entschlüsselung benötigte Schlüsselmaterial.
- 17.12.2026 – PostgreSQL 16 als Zielversion für Betrieb, lokale Vorschau und Integrationstests. Die vorhandene Instanz kann ohne Wechsel der Hauptversion weiterverwendet werden. Tests und Vorschau verwenden eigene Datenbanken.
- 17.12.2026 – Keine PostgreSQL-Extensions. Suche, Integritätsprüfungen und Migrationen müssen auf PostgreSQL 16 ohne zusätzliche Module und ohne Rechte zur Installation von Extensions funktionieren.
- 17.12.2026 – Die API sichert Kennzeichenzeiträume über EF Core ab. Das genügt für die vorgesehenen Schreibwege. Eine zusätzliche Absicherung direkter SQL-Zugriffe durch Trigger oder Ausschlussconstraints ist nicht erforderlich.
- 17.12.2026 – [Katalogsuche](ARCHITECTURE.md#katalogsuche) über EF Core mit kombinierten Teilbegriffen, Filtern und exakten Treffern zuerst. Lokale, paginierte Suche ohne Tippfehlerkorrektur im MVP hält den Betrieb unabhängig von Extensions und externen Diensten.
- 17.12.2026 – Variante A mit eigener Datenbank und einer dedizierten PostgreSQL-Rolle für Migrationen und Betrieb. Ein Connection String vereinfacht die Einrichtung. Die Rolle behält Änderungsrechte an den eigenen Datenbankobjekten im laufenden Betrieb.
- 17.12.2026 – Ein gemeinsamer exklusiver PostgreSQL Advisory Lock verhindert parallele Migrationen und Katalogimporte über Instanzgrenzen hinweg. Der Host wartet standardmäßig bis zu 60 Sekunden auf die Sperre (konfigurierbar). Bei Timeout oder Migrationsfehler bricht der Start ab.
- 17.12.2026 – Alle CarTrack-Datenbankobjekte einschließlich der Migrationshistorie liegen in `public`. Die fachliche Trennung bleibt in den .NET-Projekten. Zusätzliche PostgreSQL-Schemas sind damit entbehrlich.
- 17.12.2026 – UUIDv7 für alle fachlichen Entitäten. Die Erzeugung mit `Guid.CreateVersion7()` in .NET 10 stellt IDs schon vor dem Speichern bereit und erfordert keine PostgreSQL-Extension.
- 17.12.2026 – Alle verfügbaren Fahrzeugtypen importieren. Persönliche Filter begrenzen nur die Katalogsuche, damit Nutzer die Auswahl später ohne Neuimport erweitern können. Gewünschte Vorauswahl siehe [Fahrzeugtypen](PRODUCT.md#fahrzeugtypen).
- 17.12.2026 – Die [Standardauswahl](PRODUCT.md#fahrzeugtypen) umfasst Pkw, MPV, Truck und Motorcycle. So bleiben Motorräder sowie als Truck geführte Pick-ups und Transporter auffindbar. Die Suche kann dadurch auch größere Lkw enthalten.
- 17.12.2026 – Weltweiter Katalog ohne Länderfilter bei Import und Suche. Fahrzeuge aus beliebigen Märkten und ohne bekannte Marktzuordnung sollen gleichermaßen erfassbar sein.
- 17.12.2026 – Verfügbare Hersteller- und Modellaliase aus MeterApp in einer eigenen Tabelle speichern. Die Suche findet alternative Namen ohne eigene Alias-Pflege und zeigt jedes Modell einmal unter dem offiziellen Katalognamen.
- 17.12.2026 – [Generationen und Facelifts](PRODUCT.md#generationen-und-facelifts) optional unterstützen. Belegte Baureihencodes und Produktionszeiträume erleichtern die Auswahl nach Baujahr, ohne die Erfassung bei lückenhaften Katalogdaten zu blockieren.
- 17.12.2026 – Baujahr, Modelljahr und Erstzulassung getrennt und optional erfassen. Die Erstzulassung bewahrt die bekannte Genauigkeit bis hin zur reinen Jahresangabe. Warnungen bei ungewöhnlichen Kombinationen ermöglichen die Erfassung unsicherer historischer Angaben ohne erfundene Daten.
- 17.12.2026 – [Katalogzeitplan](CATALOG-SYNC.md#zeitplan) standardmäßig aktiv mit Erstimport im Hintergrund, danach alle 24 Stunden prüfen. Wartezeiten von 15 Minuten, einer Stunde und sechs Stunden ermöglichen zeitnahe Wiederholungen ohne dauernde Anfragen. Alle Intervalle sind per Umgebungsvariable konfigurierbar.
- 17.12.2026 – Konfigurierbare Entfallgrenze von 10 % pro Gruppe (Hersteller, Modelle, Modelljahre). Bei Überschreitung in einer Gruppe den gesamten Import abbrechen, damit Zuwächse keine Verluste verdecken. Beim Erstimport fehlt die Vergleichsbasis.
- 17.12.2026 – [Zeit- und Größenlimits](CATALOG-SYNC.md#zeit--und-größenlimits) für den Katalogimport bestätigt. Konfigurierbare Grenzen, Streaming und automatische Bereinigung begrenzen den Ressourcenverbrauch auch bei fehlerhaften Archiven.
- 17.12.2026 – Vollständiges [Fahrzeugprofil](PRODUCT.md#fahrzeugprofil-im-mvp) im MVP. Nur Hersteller und Modell sind Pflicht, damit die Schnellerfassung auch bei unbekannten technischen Daten möglich bleibt.
- 17.12.2026 – [Metrische Einheiten](DATA-MODEL.md#metrische-einheiten) im MVP. Einheitliche Speicherwerte vermeiden widersprüchliche Angaben bei der Umrechnung zwischen PS und kW sowie Litern und cm³.
- 17.12.2026 – [Antriebsangaben](PRODUCT.md#optionale-antriebsangaben) im MVP freiwillig und einzeln erfassbar. Mehrere Energieträger bilden Mischantriebe ab. „Sonstige“ erlaubt pro Kategorie optionalen Freitext.
- 17.12.2026 – Optionale lokale FIN normalisieren und je Benutzer eindeutig halten. Moderne FINs auf Länge und Zeichensatz prüfen, historische Abweichungen mit Warnung erlauben. Das erleichtert die Wiedererkennung ohne kontoübergreifenden Abgleich oder automatische Zusammenführung.
- 17.12.2026 – Internationale Kennzeichen ab MVP mit persönlich änderbarer Vorauswahl Deutschland. ISO-Ländercode, Originalschreibweise und separater Suchwert erlauben die länderbezogene Suche ohne Einschränkung des Fahrzeugkatalogs.
- 17.12.2026 – [Bestätigte und beobachtete Kennzeichenzuordnungen](PRODUCT.md#kennzeichenzuordnungen) unterscheiden. Bei eigenen Fahrzeugen ist die Bestätigung vorausgewählt, sonst die Beobachtung. So bleiben einzelne Fahrten nachvollziehbar, ohne unbekannte Gültigkeitszeiträume zu erfinden.
- 17.12.2026 – [Historische Datumsangaben](PRODUCT.md#historische-datumsangaben) mit Tages-, Monats- oder Jahresgenauigkeit erhalten, damit lückenhafte Erinnerungen ohne erfundene Daten erfasst werden können. Bei möglichen Überschneidungen warnen, eindeutige Konflikte bestätigter Kennzeichenzuordnungen verhindern.
- 17.12.2026 – Endtage bei Kennzeichen, Besitz und mehrtägigen Fahrten einschließen. Einen Kennzeichenwechsel mit identischem End- und Starttag ausdrücklich bestätigen und kennzeichnen. Ohne Uhrzeiten sind am Wechseltag beide Fahrzeuge mögliche Treffer.
- 17.12.2026 – Mehrere gleichzeitig aktive Kennzeichen je Fahrzeug zulassen. Ein optionales Hauptkennzeichen steuert die bevorzugte Anzeige, ohne Suche oder Historie einzuschränken. Die Konfliktregel für dasselbe Kennzeichen an unterschiedlichen Fahrzeugen bleibt bestehen.
- 17.12.2026 – Elf optionale [Nutzungsarten](PRODUCT.md#nutzungsarten) pro Fahrereignis mit Historienfilter. So kann dasselbe Fahrzeug zu unterschiedlichen Anlässen gefahren werden. „Eigenes Fahrzeug“ wird bei zeitlich passendem Besitz vorgeschlagen.
- 17.12.2026 – Neun optionale [Besitztypen](PRODUCT.md#besitztypen-und-garage) pro Zeitraum mit Garagenfilter. Dauerhaft überlassene Fahrzeuge und Typwechsel bleiben so ohne doppelte Fahrzeugdatensätze nachvollziehbar.
- 17.12.2026 – Vollständig unbekannte Daten bei Fahrten, Kennzeichenbeobachtungen und Besitz zulassen. Der Besitzstatus trennt aktuellen von beendetem Besitz auch ohne Enddatum. Ein eigener Bereich der Historie bewahrt undatierte Einträge ohne Ersatzdaten.
- 17.12.2026 – [Zukünftige Angaben](PRODUCT.md#zukünftige-angaben) für Modelljahr, Besitzende und Kennzeichenende zulassen. So lassen sich bekannte Endtermine vorab erfassen, während Fahrten und Besitzbeginn tatsächliche Ereignisse dokumentieren.
- 17.12.2026 – Geplante Besitz- und Kennzeichenzeiträume mit Monats- oder Jahresangabe wechseln erst nach Ablauf des angegebenen Monats oder Jahres auf „Beendet“. So endet der aktive Status nicht vorzeitig und die erfasste Genauigkeit bleibt erhalten.
- 17.12.2026 – [Mehrtägige Fahrereignisse](PRODUCT.md#fahrereignisse-und-kilometerstände) mit optionalem Enddatum und Kilometerständen zu Beginn und Ende erfassen. Ein zusammenhängender Nutzungszeitraum zählt einmal und erfordert keine täglichen Einträge.
- 17.12.2026 – Optionale Kilometerstände und automatische Differenz je Fahrereignis. Alternativ die Strecke allein erfassen, damit bekannte Distanzen auch ohne Tachostände erhalten bleiben. Negative Eingaben ablehnen, bei niedrigerem Endstand warnen.
- 17.12.2026 – Optionale [Kilometerstandshistorie](PRODUCT.md#kilometerstandshistorie) je Besitzzeitraum mit Übernahme, Zwischenständen und Abgabe. Die Differenz der relevanten Stände zeigt die Laufleistung ohne tägliche Fahrteinträge und ohne Doppelzählung.
- 17.12.2026 – Finanzielle Funktionen sind für die gesamte Anwendung ausgeschlossen. Finanzierung und Leasing bleiben als Besitztypen erhalten, damit die Besitzhistorie ohne finanzielle Angaben abgebildet werden kann.
- 17.12.2026 – Alle vorgeschlagenen [persönlichen Statistiken](PRODUCT.md#persönliche-statistiken-im-mvp) gehören ins MVP. Filterbare Karten und interaktive Diagramme machen Fahrzeugbestand, Rekorde und zeitliche Entwicklung nachvollziehbar.
- 17.12.2026 – [Jahresfahrleistungen](PRODUCT.md#jahresfahrleistung) zwischen bekannten Kilometerständen zeitanteilig schätzen und mit `≈` kennzeichnen. So bleibt die geschätzte Verteilung von der belegten Gesamtdistanz unterscheidbar.
- 17.12.2026 – Monats- und Jahresmitte nur für gekennzeichnete statistische Schätzungen verwenden. Bei unklarer Reihenfolge oder widersprüchlichen Kilometerständen entfällt die Interpolation, damit die Statistik keine zeitliche Abfolge erfindet.
- 17.12.2026 – [Persönlicher Papierkorb](PRODUCT.md#persönlicher-papierkorb) im MVP mit konfigurierbarer Frist von 30 Tagen. Versehentlich gelöschte Einträge lassen sich nach Konfliktprüfung wiederherstellen. Die Benutzerisolation gilt auch für Administratoren.
- 17.12.2026 – Gelöschte Einträge reservieren weder FIN noch Zeiträume. So können Nutzer Fehler während der Aufbewahrungsfrist korrigieren. Konflikte im [Wiederherstellungsdialog](PRODUCT.md#wiederherstellung) lösen und alle Änderungen gemeinsam übernehmen.
- 17.12.2026 – Keine manuelle Zusammenführung im MVP. Die Auswahl eines vorhandenen Fahrzeugs bleibt möglich, damit weitere Fahrten dessen Historie ergänzen können.
- 17.12.2026 – [Fahrzeugbilder im MVP](PRODUCT.md#fahrzeugbilder-im-mvp) mit privaten Uploads, Galerie, Hauptbild und manueller Auswahl lizenzierter Wikimedia-Bilder. Eigene Fotos haben Vorrang. Die Fahrzeugverwaltung bleibt unabhängig von der externen Suche.
- 17.12.2026 – Variante B für den [Bildspeicher](DATA-MODEL.md#bildspeicher). PostgreSQL enthält Bilddaten und Metadaten im selben Backup. Dadurch entfällt ein eigenes Volume, die Datenbank wächst mit den Bildern.
- 17.12.2026 – [Eigene Fotos](PRODUCT.md#eigene-fotos) aus JPEG, PNG, WebP und HEIC als optimierte WebP-Bilder mit Vorschau speichern. Begrenzte Abmessungen und Verzicht auf Originaldateien reduzieren den Speicherbedarf. EXIF-Daten nach der Ausrichtung entfernen.
- 17.12.2026 – Variante B für [ausgewählte Wikimedia-Bilder](PRODUCT.md#ausgewählte-wikimedia-bilder). Dauerhafte lokale Kopien mit Quellen- und Lizenzangaben halten die Galerie bei Ausfällen verfügbar. Nur öffentliche Bildinhalte dürfen gemeinsam gespeichert werden.
- 17.12.2026 – Persönlichen Datenexport vorerst aus dem MVP ausklammern. Die Entscheidung betrifft die Benutzerfunktion. Datenbanksicherungen bleiben für den Betrieb vorgesehen.
- 17.12.2026 – Kontolöschung in CarTrack vorerst aus dem MVP ausklammern. Der persönliche Papierkorb bleibt für das Löschen einzelner Einträge verfügbar.
- 17.12.2026 – [Navigation](PRODUCT.md#navigation) mit einklappbarer Seitenleiste am Desktop und unterer Leiste am Smartphone. Beide Layouts bieten direkten Zugang zur Schnellerfassung und zeigen die Administration rollenabhängig.

## Besprochene technische Vorschläge (vor betroffener Umsetzung bestätigen, nicht alle sofort)
GitHub Actions GHCR Multi-Arch, Compose-Beispiel für den Produktivbetrieb, React Router/TanStack Query, strukturierte Logs/Health, optional OpenTelemetry/Aspire, keine zusätzlichen Pflichtdienste. Diese sind kein Auftrag, zusätzliche Abhängigkeiten einzubauen. Konkrete Endpunkte sind Vorschläge.

## Offene Fragen, priorisiert
### Vor Scaffold / Auth
- Branch/Arbeitsweise, Owner/Name, OSS-Lizenz (erst vor Veröffentlichung zwingend).
- Zusätzliches Compose-Beispiel für den Produktivbetrieb?
### Vor Katalogimplementierung
- Welche Identity-Daten übernehmen?
- Größenlimits und Upstream-Lizenz-/Attributionsanforderungen anhand konkreten Releases prüfen.
### Vor fachlichem Datenmodell/UX
- Bildbibliothek einschließlich HEIC-Unterstützung sowie konkrete Lizenz- und Attributionsregeln klären. Keine PWA/offline Browser-Synchronisation ohne ausdrücklichen Auftrag.
### Vor Release
- GHCR-Owner, Sichtbarkeit, Tag-/latest-/edge-Regel, Versionierung und Release-Automation. Kubernetes-Beispiele zusätzlich zu Compose? Lizenz und Drittanbieter-Attribution. Freigabe zur tatsächlichen Veröffentlichung.
