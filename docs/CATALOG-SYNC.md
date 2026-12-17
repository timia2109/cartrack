# Vehicle Catalog: Import und lokaler Delta-Sync

## Quelle
MeterApp/vehicle-db: GitHub Releases liefern vollständige CSV-Archive `vehicle-db.csv.tar.gz` und `datapackage.json` mit Tabellen, Schlüsseln, Zeilenzahlen und Prüfsummen. Kein dokumentierter Delta-Feed. Das Release ist die Download-Einheit, das Delta entsteht lokal. Vor Implementierung ein konkretes Release und sein Manifest prüfen und als Fixture-Version dokumentieren. Kein blindes Vertrauen in Upstream-Formate oder stabile IDs über Releases. Keine fremden SQL-Skripte ausführen.

Core-Tabellen laut Upstream: sources, vehicle_types, makes, models, model_years, model_year_sources. Schlüssel eines Modelljahres: `(year, model_id, vehicle_type_id)`; bei Modellen Fahrzeugtyp in Identität berücksichtigen und tatsächliches Manifest prüfen. Markets/Identity-Daten nach belegter Verfügbarkeit und fachlicher Relevanz importieren. Verfügbare Generationen und Facelift-Stände samt belegten Baureihencodes und Produktionszeiträumen aus dem Release importieren. Fehlende Werte bleiben unbekannt. Aus Modelljahren allein keine Produktionszeiträume ableiten. Quellen- und Lizenzinformationen erhalten. Die Code-Lizenz (ISC) ist nicht gleich Datenlizenz (Kompilation CC BY 4.0 und jeweilige Quellenbedingungen). Siehe DATA-LICENSE.md; konkrete Lizenzanforderungen vor Redistribution prüfen und in App/README ausweisen.

## Aliase
Im gewählten Release prüfen, welche Hersteller- und Modellaliase der Export tatsächlich enthält. Alle belegten Zuordnungen mit ihren Gültigkeitsbedingungen importieren. Aus der Suchfunktion des Anbieters allein keine Exportdaten ableiten. Keine Aliase erfinden oder Katalogeinträge anhand gemeinsamer Bezeichnungen zusammenführen.

## Fahrzeugtypen
Alle im Snapshot enthaltenen Typen und die zugehörigen Modelle weltweit importieren. Weder das Herkunftsland noch eine fehlende Marktzuordnung schließen Modelle vom Import aus. Persönliche Filter wirken ausschließlich auf die lokale Katalogsuche. Die [MeterApp-Dokumentation](https://github.com/MeterApp/vehicle-db) nennt sieben Typen, darunter `Passenger Car`, `Multipurpose Passenger Vehicle (MPV)` und `Truck`. Pick-ups und Transporter sind dort keine eigenen Typen. Die Zuordnung für das gewählte Release prüfen und keine Karosserieform aus Modellnamen ableiten.

## Zeitplan
Die automatische Prüfung ist standardmäßig aktiv. Beim ersten Start prüft der Host nach der Migration sofort im Hintergrund auf einen Katalog. Bei Neustarts prüft er, ob der nächste Lauf fällig ist. Das reguläre Intervall beträgt 24 Stunden. Auch ein nachweislich unveränderter Stand zählt als erfolgreiche Prüfung und erfordert keinen erneuten Archivdownload.

Nach einem Fehler wartet der Dienst bis zum ersten Wiederholungsversuch 15 Minuten, nach dessen Fehlschlag eine Stunde und nach dem nächsten Fehlschlag sechs Stunden. Scheitert auch der dritte Wiederholungsversuch, gilt wieder das reguläre Intervall. Erfolg beendet die Fehlerfolge. Ein Neustart berücksichtigt die ausstehende Wartezeit auch bei fehlgeschlagenem Erstimport. Administratoren können unabhängig vom Zeitplan einen Lauf anstoßen. Die Sperrregeln bleiben wirksam.

## Zeit- und Größenlimits
Die [konfigurierbaren Grenzwerte](DELIVERY.md#weitere-konfiguration-namen-vorgeschlagen) gelten für automatische und manuelle Läufe. Das Gesamtzeitlimit umfasst alle Phasen eines Versuchs. Vor der Implementierung die Größenlimits anhand eines konkreten MeterApp-Releases prüfen.

Archiv und CSV-Dateien als Stream verarbeiten. Beim Download die tatsächlich gelesenen Archivbytes zählen, beim Entpacken die Summe über alle Dateien. Bei Überschreitung eines Limits den Lauf abbrechen, den letzten gültigen Katalog unverändert lassen und den betroffenen Grenzwert im Administrationsbereich melden. Temporäre Dateien bei Erfolg, Fehler und Abbruch automatisch entfernen.

## Ablauf
1. BackgroundService registrieren; ein Durchlauf gleichzeitig, pro Durchlauf DI-Scope für DbContext; Cancellation respektieren. Keine API-Startblockade durch Netzwerkimport.
2. Manuelle und geplante Importe fordern denselben exklusiven PostgreSQL Advisory Lock mit festem, dokumentiertem Schlüssel wie die Startmigration an. Läuft bereits ein Import oder eine Migration, überspringt der Import den Lauf ohne Wartezeit. Die Sitzung hält die Sperre über den gesamten Lauf und gibt sie auch bei Fehler oder Abbruch vor Rückgabe der Verbindung an den Pool frei.
3. GitHub Release-Metadaten über HTTP abfragen, nur stabile Releases; ETag/If-None-Match, Timeouts, Zeitplan für Wiederholungen und Rate-Limits beachten. Vergleiche Release-ID, Tag, Asset-ID und Inhaltsdigest/Manifestfingerprint. Keine Downloads bei nachweislich unverändertem Asset; Re-Release/Asset-Austausch berücksichtigen. Zustand nur nach erfolgreichem Import als angewandt markieren.
4. Manifest und CSV temporär herunterladen (Limits für Download/Entpacken; keine Pfad-Traversal, Symlinks oder beliebigen URL-Zugriffe). Prüfsummen entsprechend dokumentiertem Algorithmus prüfen; kein erfundener Prüfsummenvertrag. Schema/Datentypen, Pflichtfelder, Zeilenzahlen, Unique Keys, FKs, plausible Bestandsänderungen validieren. Fehlende Pflichtdateien oder inkompatibles Schema => Abbruch, letzter guter Stand bleibt.
5. CSV streaming parsen (Quotes, Unicode, Nullwerte, InvariantCulture); in eigenes Staging per Npgsql COPY laden. Erst normalisieren und kanonische Hashes der fachlich relevanten Felder bilden; deterministische Sortierung/Serialisierung, null vs leer definieren. Keine Zeitstempel des Importlaufs in Vergleichshash. Datenquellen und Lizenzinfos persistieren.
6. Delta gegen aktive UND stillgelegte lokale Datensätze anhand externer Identität bilden: INSERT, UPDATE bei geändertem Inhalt, REACTIVATE, RETIRE bei Entfall. Nicht durch Display-Namen oder unsichere Ähnlichkeit matchen. Externe Schlüssel, Provider und Typ getrennt von der internen UUIDv7 speichern. Verifizierte Alias-/Nachfolgerdaten berücksichtigen; bei nicht belegbarer ID-Änderung keine automatische Zusammenführung, Konflikt melden. Vor dem Merge die Gesamtzahl und die Entfallquote je Gruppe prüfen.
7. Atomar Änderungen in FK-Reihenfolge anwenden, einschließlich Status/Version/Importstatistik; unveränderte Zeilen und persönliche Daten unangetastet. Retire als Soft-Delete, kein Cascade auf Fahrzeuge; weiter in persönlichen Historien lesbar, für neue Suche ggf. ausblenden. Staging-Bereinigung, Transaktionsrollback bei Fehlern. Leser sehen letzten konsistenten Stand, nie halbfertigen Import.
8. SyncRun protokolliert Start/Ende, Status, Version, insert/update/retire/reactivate/unchanged, Fehlerkategorie ohne vertrauliche Daten. Fehlerstatus unabhängig vom zurückgerollten Delta speichern. Fehler wiederholbar; ein fehlgeschlagener Lauf darf nicht als erfolgreich gesynct gelten. Auf nächstes Intervall/Backoff warten.

## Schutz vor ungewöhnlich vielen Entfällen
Für Hersteller, Modelle und Modelljahre jeweils getrennt berechnen, welcher Anteil der bisher aktiven Einträge im neuen Snapshot fehlt. Bezugsgröße ist die aktive Anzahl derselben Gruppe im letzten erfolgreich übernommenen Stand. Neue und reaktivierte Einträge gleichen Entfälle nicht aus. Beim Erstimport oder ohne bisher aktive Einträge einer Gruppe entfällt nur der jeweilige Prozentvergleich. Alle übrigen Validierungen bleiben verpflichtend.

Bis einschließlich 10 % Entfall je Gruppe darf der Import die fehlenden Einträge deaktivieren. Überschreitet auch nur eine Gruppe den konfigurierten Grenzwert, bricht der gesamte Import ab. Der letzte gute Stand bleibt erhalten. Die Importhistorie nennt Administratoren die betroffene Gruppe, die Anzahl fehlender und bisher aktiver Einträge sowie den Grenzwert.

## Manueller Start
Administratoren mit beiden Client-Rollen `user` und `admin` können den Import anstoßen. Für manuelle und geplante Läufe gelten dieselben Sperren, Validierungen, Schutzschwellen und Transaktionsregeln. Der manuelle Start erlaubt keine Umgehung dieser Prüfungen.

## Akzeptanztests (reales PostgreSQL)
- Jedes Zeitlimit separat auslösen. Beide Größenlimits exakt an der Grenze und ein Byte darüber prüfen, auch bei unbekannter Downloadlänge und über mehrere entpackte Dateien hinweg. Nach Abbruch unveränderten Katalogstand, Fehleranzeige, Bereinigung und Freigabe der Sperre prüfen.
- Mit kontrollierter Uhr Erststart, Neustart vor und nach Fälligkeit, unveränderte Releases ohne Archivdownload sowie die drei Wartezeiten und Rückkehr zum regulären Intervall prüfen. Bei fehlgeschlagenem Erstimport bleibt die manuelle Fahrzeugerfassung möglich.
- Beim Erstimport interne UUIDv7 und Referenzen über die Suche prüfen. Ein erneuter Import desselben Snapshots erhält die IDs und schreibt keine fachlichen Änderungen.
- Folgeversion: neuer, geänderter, entfallener und wieder aktiver Datensatz; private Fahrzeugreferenzen und gespeicherte Modellnamen bleiben bestehen.
- Generationen und Facelifts mit vollständigen und lückenhaften Angaben importieren. Bei erneutem Import bleiben Fahrzeugreferenzen und manuelle Ergänzungen erhalten.
- Kombinierte Suche über Herstelleralias und Modellname prüfen. Mehrere passende Aliase desselben Modells ergeben einen Treffer unter dem offiziellen Namen. Verschiedene Modelle mit gleichem Alias bleiben getrennt.
- Geänderte Release-Assets, Schlüsselkonflikte, unterschiedliche Fahrzeugtypen desselben Modells, Umlaute/CSV-Quoting, fehlendes optionales Feld.
- Je Gruppe mit 100 aktiven Einträgen testen. Bei 10 fehlenden Einträgen und sonst gültigem Snapshot werden diese deaktiviert. Bei 11 fehlenden und 20 neuen Einträgen in nur einer Gruppe bleibt der gesamte Katalog unverändert. Auch mit angepasstem Grenzwert prüfen.
- Erstimport ohne Prozentvergleich zulassen, beschädigten Erstimport weiterhin ablehnen.
- Beschädigtes Archiv/Manifest, Prüfsummenfehler, unvollständiger Snapshot, große unerwartete Löschquote, Netzwerkfehler, Abbruch mitten im Merge: kein teilweise veröffentlichter Katalog, Version unverändert, späterer Retry funktioniert.
- Gleichzeitiger manueller und geplanter Start führt höchstens zu einem aktiven Import. Auch beim manuellen Start bleibt bei fehlerhaftem Snapshot der letzte gute Katalog erhalten.
- Zwei parallel gestartete Hosts/Jobs: maximal ein Import aktiv; Lock nach Fehler/Shutdown freigegeben. Suchanfragen während Import konsistent.
- Kein Upstream während Request-Pfad; Test mit abgeschaltetem Netzwerk. Keine realen privaten Kennzeichen/FIN in Fixtures oder Requests.
