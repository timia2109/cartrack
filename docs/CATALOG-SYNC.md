# Vehicle Catalog: Import und lokaler Delta-Sync

## Quelle
MeterApp/vehicle-db: GitHub Releases liefern vollständige CSV-Archive `vehicle-db.csv.tar.gz` und `datapackage.json` mit Tabellen, Schlüsseln, Zeilenzahlen und Prüfsummen. Kein dokumentierter Delta-Feed. Das Release ist die Download-Einheit, das Delta entsteht lokal. Vor Implementierung ein konkretes Release und sein Manifest prüfen und als Fixture-Version dokumentieren. Kein blindes Vertrauen in Upstream-Formate oder stabile IDs über Releases. Keine fremden SQL-Skripte ausführen.

Core-Tabellen laut Upstream: sources, vehicle_types, makes, models, model_years, model_year_sources. Schlüssel eines Modelljahres: `(year, model_id, vehicle_type_id)`; bei Modellen Fahrzeugtyp in Identität berücksichtigen und tatsächliches Manifest prüfen. Markets/Identity-Daten nach belegter Verfügbarkeit und fachlicher Relevanz importieren. Verfügbare Generationen und Facelift-Stände samt belegten Baureihencodes und Produktionszeiträumen aus dem Release importieren. Fehlende Werte bleiben unbekannt. Aus Modelljahren allein keine Produktionszeiträume ableiten. Quellen- und Lizenzinformationen erhalten. Die Code-Lizenz (ISC) ist nicht gleich Datenlizenz (Kompilation CC BY 4.0 und jeweilige Quellenbedingungen). Siehe DATA-LICENSE.md; konkrete Lizenzanforderungen vor Redistribution prüfen und in App/README ausweisen.

## Aliase
Im gewählten Release prüfen, welche Hersteller- und Modellaliase der Export tatsächlich enthält. Alle belegten Zuordnungen mit ihren Gültigkeitsbedingungen importieren. Aus der Suchfunktion des Anbieters allein keine Exportdaten ableiten. Keine Aliase erfinden oder Katalogeinträge anhand gemeinsamer Bezeichnungen zusammenführen.

## Fahrzeugtypen
Alle im Snapshot enthaltenen Typen und die zugehörigen Modelle weltweit importieren. Weder das Herkunftsland noch eine fehlende Marktzuordnung schließen Modelle vom Import aus. Persönliche Filter wirken ausschließlich auf die lokale Katalogsuche. Die [MeterApp-Dokumentation](https://github.com/MeterApp/vehicle-db) nennt sieben Typen, darunter `Passenger Car`, `Multipurpose Passenger Vehicle (MPV)` und `Truck`. Pick-ups und Transporter sind dort keine eigenen Typen. Die Zuordnung für das gewählte Release prüfen und keine Karosserieform aus Modellnamen ableiten.

## Verifizierter Referenzstand (17.12.2026)

Die Releases [v2.155.0](https://github.com/MeterApp/vehicle-db/releases/tag/v2.155.0) und [v2.154.0](https://github.com/MeterApp/vehicle-db/releases/tag/v2.154.0) wurden mit ihren tatsächlichen CSV-Archiven und Manifesten lokal geprüft. Das aktuelle Referenzrelease v2.155.0 (Release-ID 484560864) besitzt das 4.034.659 Byte große Archiv (Asset-ID 889748043) und ein 25.965 Byte großes Manifest (Asset-ID 889748040). Die SHA-256-Digests beider Assets stimmen mit den GitHub-Release-Metadaten überein. Das Archiv enthält genau 16 CSV-Dateien mit insgesamt 18.769.151 Byte Nutzdaten. Die bestätigten konfigurierbaren Grenzen von 500 MB komprimiert und 2 GB entpackt liegen darüber.

| Tabelle | Zeilen | Primärschlüssel laut Manifest |
|---|---:|---|
| sources | 24 | source_id |
| vehicle_types | 7 | vehicle_type_id |
| makes | 1.628 | make_id |
| models | 51.812 | model_id, vehicle_type_id |
| model_years | 221.102 | year, model_id, vehicle_type_id |
| model_year_sources | 274.733 | year, model_id, vehicle_type_id, source_id |
| model_year_markets | 1.867 | year, model_id, vehicle_type_id, market |
| market_reviewed_makes | 21 | make_id |
| market_line_names | 9.831 | make_id, line, model_name |
| market_offers | 38 | offer_id |
| identities | 660 | identity_id |
| identity_links | 2.109 | identity_id, year, model_id, vehicle_type_id, relation |
| identity_aliases | 10 | alias |
| make_aliases | 2 | alias |
| visual_compatibility | 30 | rule_id |
| evidence | 480 | evidence_id |

In beiden Referenzständen stimmen die SHA-256-Digests (`resources[].sha256`), Zeilenzahlen (`resources[].rows`) und die Eindeutigkeit der im Manifest definierten Primärschlüssel für **alle 16 CSV-Ressourcen**. Der Vergleich v2.154.0 → v2.155.0 ergibt vier neue und zwei geänderte Modelle sowie je 21 neue Modelljahr-, Markt- und Quellenzuordnungsdatensätze. Es gab in diesem Versionspaar keine entfallenen Schlüssel. Daraus lässt sich keine allgemeine Schlüsselstabilitätsgarantie ableiten.

Die Manifestprüfung verlangt alle 16 bekannten Tabellen mit kompatiblen Primärschlüsseln, Pflichtfeldern und Typen. Fehlende optionale Felder bleiben zulässig. Unbekannte Tabellen oder Spalten erfordern eine erneute Schema-Prüfung des Adapters, bevor der Import fortgesetzt wird.

Numerische externe Schlüssel können 32 Bit überschreiten. In v2.155.0 reicht `make_id` bis 5.288.004.187 und `model_id` bis 5.294.816.480. Der Parser muss mindestens 64-Bit-Ganzzahlen unterstützen.

Die sieben Fahrzeugtypen sind Motorcycle, Passenger Car, Truck, Bus, Multipurpose Passenger Vehicle (MPV), Auto Rickshaw und Other Vehicle. Die Identity-Tabelle enthält 259 `line`, 200 `visual`, 184 `generation`, 13 `derivative` und vier `specification`-Datensätze. Originäre Jahres- und Marktbedingungen sind als strukturierte Arrays mit eigener Basis (`year_basis`, `market_basis`) vorhanden. Identitäts-, Herstelleraliase und Belege besitzen eigene Tabellen und Schlüssel. Die 2.109 Identity-Links tragen die Relationen `describes` oder `offered-on`. Nach Nutzerfreigabe gehören alle 16 oben genannten Ressourcen zum verpflichtenden vollständigen Import.

Die [Datenlizenz des Referenzstands](https://github.com/MeterApp/vehicle-db/blob/v2.155.0/DATA-LICENSE.md) unterscheidet die CC-BY-4.0-Kompilation von den jeweiligen Upstream-Bedingungen. Quellen umfassen Behörden-, offene Lizenz-, Public-Domain- und faktische Herstellerkatalogdaten. Für Weitergabe sind die ursprünglichen Quellenbedingungen, Attribution und Kennzeichnung eigener Änderungen zu berücksichtigen. Die bestätigte Attribution erfolgt in App und README unter Verweis auf die Quellenbedingungen des angewandten Releases. Belege und Attribution bleiben bei Stilllegung erhalten. Die Original-Archive wurden nur temporär als externe Prüfgrundlage heruntergeladen; keine produktiven Katalogdaten wurden eingecheckt.

In beiden Referenzständen verweisen 27 Evidenzdatensätze auf nicht in `sources` enthaltene Quell-IDs (`trade-press-reviewed`, `porsche-catalog`, `toyota-catalog`). Nach bestätigter Entscheidung bleiben diese Belege mit externer Quell-ID und Original-URL erhalten; die aufgelöste Quellenreferenz bleibt leer. Die fehlenden Originalquellen-/Lizenzmetadaten werden in der Anzeige gekennzeichnet und bei einem späteren belegten Quellenimport auflösbar. Die innerhalb des Identity-Graphen verwendeten `evidence_ids` müssen dagegen auf einen vorhandenen Evidenzdatensatz im Snapshot verweisen.

## Zeitplan
Die automatische Prüfung ist standardmäßig aktiv. Beim ersten Start prüft der Host nach der Migration sofort im Hintergrund auf einen Katalog. Bei Neustarts prüft er, ob der nächste Lauf fällig ist. Das reguläre Intervall beträgt 24 Stunden. Auch ein nachweislich unveränderter Stand zählt als erfolgreiche Prüfung und erfordert keinen erneuten Archivdownload.

Nach einem Fehler wartet der Dienst bis zum ersten Wiederholungsversuch 15 Minuten, nach dessen Fehlschlag eine Stunde und nach dem nächsten Fehlschlag sechs Stunden. Scheitert auch der dritte Wiederholungsversuch, gilt wieder das reguläre Intervall. Erfolg beendet die Fehlerfolge. Ein Neustart berücksichtigt die ausstehende Wartezeit auch bei fehlgeschlagenem Erstimport. Bei belegter Import- oder Schemasperre erfolgt ein konfigurierbarer kurzer Retry (Standard 60 Sekunden, `CatalogSync__LockRetryDelay`) ohne Erhöhung der Fehlerfolge. Administratoren können unabhängig vom Zeitplan einen Lauf anstoßen. Die Sperrregeln bleiben wirksam.

## Zeit- und Größenlimits
Die [konfigurierbaren Grenzwerte](DELIVERY.md#weitere-konfiguration-namen-vorgeschlagen) gelten für automatische und manuelle Läufe. Das Gesamtzeitlimit umfasst alle Phasen eines Versuchs. Vor der Implementierung die Größenlimits anhand eines konkreten MeterApp-Releases prüfen.

Archiv und CSV-Dateien als Stream verarbeiten. Beim Download die tatsächlich gelesenen Archivbytes zählen, beim Entpacken die Summe über alle Dateien. Bei Überschreitung eines Limits den Lauf abbrechen, den letzten gültigen Katalog unverändert lassen und den betroffenen Grenzwert im Administrationsbereich melden. Temporäre Dateien bei Erfolg, Fehler und Abbruch automatisch entfernen.

## Ablauf
1. BackgroundService registrieren; ein Durchlauf gleichzeitig, pro Durchlauf DI-Scope für DbContext; Cancellation respektieren. Keine API-Startblockade durch Netzwerkimport.
2. Manuelle und geplante Importe fordern eine eigene exklusive PostgreSQL-Importsperre mit festem, dokumentiertem Schlüssel an und halten sie über den gesamten Lauf. Läuft bereits ein Import, überspringt der neue Import den Lauf ohne Wartezeit. Download und Archivprüfung benötigen die gemeinsame Sperre mit der Startmigration noch nicht. Vor Staging und Datenbankabgleich fordert der Import die gemeinsame exklusive Sperre ohne Wartezeit an und prüft nach Erwerb erneut die Schemakompatibilität. Ist die gemeinsame Sperre belegt, überspringt der Import die Übernahme. Beide Sperren werden sitzungsgebunden gehalten, auch bei Fehler oder Abbruch vor Rückgabe der Verbindung an den Pool freigegeben; bei Verbindungsverlust bricht der Import ab.
   - Fest vergebene PostgreSQL-`bigint`-Schlüssel: gemeinsame Schemasperre `0x436172547261636B`, Importsperre `0x436172547261636C`. Beide sind positiv; Authentifizierungs-Sitzungssperren verwenden den negativen Schlüsselbereich.
3. GitHub Release-Metadaten über HTTP abfragen, nur stabile Releases; ETag/If-None-Match, Timeouts, Zeitplan für Wiederholungen und Rate-Limits beachten. Zuletzt gesehenes und erfolgreich angewandtes Release getrennt speichern. Vergleiche Release-ID, Tag, Asset-ID und Inhaltsdigest/Manifestfingerprint. Keine Downloads bei nachweislich unverändertem, erfolgreich angewandtem Asset; Re-Release/Asset-Austausch berücksichtigen. HTTP 304 darf einen ausstehenden Import nicht unterdrücken. Nach Sperrerwerb erneut prüfen, ob der Stand bereits übernommen wurde. Bei belegter Sperre kurze Wiederholung ohne Erhöhung der Fehlerfolge. Zustand nur nach erfolgreichem Import als angewandt markieren.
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

- `GET /api/v1/catalog/status`: für zugelassene Nutzer, angewandte Version, Zeitpunkte, Anzahl der Evidenz-Quelllücken und Link zu den Lizenzbedingungen des angewandten Stands. Bei fehlgeschlagenem Folgeimport bleibt der zuletzt erfolgreich angewandte Stand sichtbar.
- `POST /api/v1/admin/catalog/sync`: geschützter manueller Start über den Worker mit CSRF-Header; HTTP 202 bei Annahme, 409 bei belegter Sperre bzw. bereits vorgemerkt oder aktivem Job, 503 bei fehlender Ausführbarkeit.
- `GET /api/v1/admin/catalog/runs?page=1&limit=25`: absteigend sortierte Importhistorie (Zeit und UUID, maximal 100 Läufe pro Seite) mit Trigger, Status, Release, Zeitpunkten, Zählern und bereinigten Fehlerkategorien bzw. Schutzschwellendetails.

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
- Zwei parallel gestartete Hosts/Jobs: maximal ein Import aktiv; beide Sperren nach Fehler/Shutdown freigegeben. Ein zweiter Host kann während Download und Archivprüfung migrieren, während der Datenbankphase greifen die gemeinsame Sperre und das Migrations-Timeout. Schemakompatibilität nach Sperrerwerb und Abbruch bei Verbindungsverlust prüfen. Suchanfragen während Import konsistent.
- Kein Upstream während Request-Pfad; Test mit abgeschaltetem Netzwerk. Keine realen privaten Kennzeichen/FIN in Fixtures oder Requests.

## Geplante technische Varianten aus EEA-Daten

Am 21.12.2026 wurde die Europäische Umweltagentur (EEA) als erste zusätzliche Katalogquelle für belegte technische Pkw-Varianten bestätigt. Der [offizielle Datensatz der Europäischen Umweltagentur](https://sdi.eea.europa.eu/catalogue/srv/api/records/5018ec17-2348-4c92-8761-6f2377bbd1c0?language=eng) erfasst europäische Neuzulassungen ab 2010 und ist unter CC BY 4.0 verfügbar. Angaben zu Hersteller, kommerzieller Modellbezeichnung, Typ/Variante/Version, Hubraum, Motorleistung und Kraftstoffart sind für die technische Variantenwahl relevant. Die Feldsemantik und Abdeckung weiterer in die vorhandenen Profilfelder passender Werte müssen im tatsächlichen Datensatz überprüft werden.

Die jährlichen EEA-Daten umfassen Millionen Zulassungen. Als Beschaffungsweg wird eine beschränkte Abfrage mit serverseitiger Deduplizierung der technischen Varianten über Discodata geprüft. Der [offizielle Discodata-Leitfaden](https://sdi.eea.europa.eu/catalogue/srv/api/records/77976729-1aeb-4b61-a673-83db6c6a2ab2/attachments/EEA_Discodata_WISE_SOE_BasicUserGuide_v1.0.pdf) beschreibt Abfragen und Seiteneinteilung. Während der Spezifikationsrecherche konnte der tatsächliche Abruf noch nicht verifiziert werden. Abfrageerfolg, Feldschema, Ergebnismenge, Ressourcengrenzen und Lizenz-/Attributionsanforderungen der ausgewählten finalen Referenzversion prüfen, bevor der Adapter implementiert wird. Bei fehlender Machbarkeit die Anbieterwahl erneut abstimmen.

Die geplante Integration beschränkt sich auf öffentliche, belegte technische Varianten und ihre Provenienz. Zulassungsjahr und Modelljahr bleiben getrennt. Rohdatensätze einzelner Zulassungen, finanzielle Angaben und personenbezogene Identifikatoren gehören nicht zum lokalen technischen Katalog. Private FINs oder Kennzeichen werden weder beim Import noch bei der späteren Variantenwahl an externe Dienste übermittelt. Der gemeinsame Katalog verwendet die bestehende Datenbank, Importorchestrierung, Transaktions- und Ausfallsicherungsregeln. Die fachliche Auswahl und Übernahme von Werten wird in [POST-MVP.md](POST-MVP.md#zusätzliche-technische-katalogdaten) beschrieben.

### Machbarkeitsprüfung vom 21.12.2026

Der [finale Referenzstand 2024](https://doi.org/10.2909/5018ec17-2348-4c92-8761-6f2377bbd1c0) der EEA nennt die Tabelle `[CO2Emission].[latest].[co2cars_2024Fv30]`, CC BY 4.0, Hersteller- und Handelsbezeichnung, Typ/Variante/Version, Hubraum, Leistung und Kraftstoffart. Die Daten stammen von den Mitgliedsstaaten und der Generaldirektion Klimapolitik. Die [Discodata-API](https://discodata.eea.europa.eu/Help.html) dokumentiert GET `/sql` mit SQL-Text im Parameter `query`, Seitenzahl `p` und Seitengröße `nrOfHits`.

Die begrenzte Abfrage sollte zunächst die tatsächlichen technischen Spaltenkennungen, serverseitige Deduplizierung und zwei Seiten mit je fünf Ergebnissen prüfen:

```sql
SELECT DISTINCT TOP 10 [Mk], [Cn], [T], [Va], [Ve], [ec], [ep], [Ft]
FROM [CO2Emission].[latest].[co2cars_2024Fv30]
WHERE [Mk] IS NOT NULL AND [Cn] IS NOT NULL
ORDER BY [Mk], [Cn], [T], [Va], [Ve], [ec], [ep], [Ft]
```

| Abruf | Ergebnis | Dauer |
|---|---|---|
| Help.html | HTTP 503 | 3,85 s |
| SQL, p=1, nrOfHits=5 | HTTP 503 | 0,18 s |
| SQL, p=2, nrOfHits=5 | HTTP 503 | 3,62 s |
| SQL, p=1, Wiederholung im weiteren Umsetzungsverlauf | HTTP 503 | 0,23 s |
| Help.html, erneute Abnahmeprüfung | HTTP 503 | 0,20 s |
| SQL, p=1, erneute Abnahmeprüfung | HTTP 503 | 0,11 s |
| SQL, p=2, erneute Abnahmeprüfung | HTTP 503 | 0,12 s |
| Help.html, abschließende Abnahmeprüfung | HTTP 503 | 0,18 s |
| SQL, p=1, abschließende Abnahmeprüfung | HTTP 503 | 0,12 s |
| SQL, p=2, abschließende Abnahmeprüfung | HTTP 503 | 0,10 s |

Die Live-Antworten waren HTML-Fehlerseiten der EEA mit Hinweis auf eine temporäre Dienstunterbrechung. Der Abruf erfolgte öffentlich, mit jeweils 25 Sekunden Timeout und ohne private Daten. Es konnten weder das Spaltenschema noch die paginierte JSON-Antwort, Ergebnismenge und Laufzeit einer erfolgreichen deduplizierten Abfrage bestätigt werden. Entscheidungsstand zur späteren Betreiberabnahme: EEA als bevorzugte Option beibehalten, Etappe 17 bis zur erfolgreichen Prüfung der Quelle beziehungsweise Entscheidung über eine alternative Quelle zurückstellen. Die Prüfung umfasst vor produktiver Einbindung weiterhin die verifizierten Feldsemantiken und Einheiten, Ressourcenbegrenzung und deterministische vollständige Übertragung einer deduplizierten Variante.

#### Ergänzende Prüfung offizieller Zugangswege

Der [EU-Datenkatalog für den finalen EEA-Datensatz 2024](https://data.europa.eu/api/hub/search/datasets/5018ec17-2348-4c92-8761-6f2377bbd1c0) lieferte HTTP 200 mit 70.882 Bytes JSON-Metadaten. Die verlinkten Ressourcen sind der EEA-Indikator, der Elastic Data Viewer, der DOI, die statistische Methodik und die Tabellendefinition. Auch der [EEA DataHub](https://www.eea.europa.eu/en/datahub/datahubitem-view/fa8b1229-3db6-495d-b18e-9c9b3267c02b/download) war erreichbar. Eine weitere Datenverteilung mit den technischen Zulassungsfeldern ist in diesen Metadaten nicht ausgewiesen.

Die EEA beschreibt zusätzlich zur festen Versionstabelle den Zugriff auf die jahresübergreifende Tabelle `[CO2Emission].[latest].[co2cars]`, mit `year = 2024 AND status = 'F'` zur Auswahl des finalen Jahresstands. Für den ebenfalls offiziell verlinkten [Elastic Data Viewer](https://co2cars.apps.eea.europa.eu/) beschreibt die [EEA-Softwaredokumentation](https://github.com/eea/eea.searchserver.js/blob/master/README.md#elastic-proxy) einen Elastic-Abfrageproxy. Er wäre ein weiterer Kandidat für serverseitige Aggregation. Für dessen erste Prüfung wurde eine Abfrage mit `size: 0`, dem Jahresfilter 2024 und einer auf vier Werte begrenzten Aggregation über den Status gewählt. So sollten ausschließlich Metadaten zur verfügbaren Version übertragen werden.

| Offizieller Zugang | Ergebnis | Dauer |
|---|---|---|
| Jahresübergreifende Discodata-Tabelle, DISTINCT TOP 10, p=1, nrOfHits=5, 2024/F | HTTP 503 | 0,13 s |
| Elastic Data Viewer, HTTPS-Startseite | TLS `unrecognized_name` | 0,17 s |
| Elastic Data Viewer, offiziell verlinktes HTTP | Verbindung ohne Antwort geschlossen | 0,05 s |
| Elastic Data Viewer, HTTPS-Abfrageproxy, Statusaggregat mit size=0 | TLS `unrecognized_name` | 0,06 s |
| Offizielle [Tabellendefinition 2024 Final](https://sdi.eea.europa.eu/catalogue/api/records/5018ec17-2348-4c92-8761-6f2377bbd1c0/attachments/Table-definition-cars-2024-Final.xlsx), HEAD | HTTP 503 | 0,09 s |
| Alternative SDI-Metadaten-API für die Referenzversion | HTTP 503 | 0,12 s |

Die [öffentliche EEA-Indexierungsabfrage](https://github.com/eea/eea.esbootstrap.configs/blob/master/CO2_passenger_cars/query.sql) und das [zugehörige Elastic-Mapping](https://github.com/eea/eea.esbootstrap.configs/blob/master/CO2_passenger_cars/mapping.json) liefern vorläufige Spaltenhinweise. Die SQL-Abfrage verwendet `[ec (cm3)]` und `[ep (KW)]` als Spaltennamen einschließlich der Einheiten. Sie führt außerdem `version_file` und `status` und bildet letzteren als `scStatus` im Elastic-Index ab. Mit den präzisierten SQL-Spaltennamen wurden beide Abfragen erneut auf TOP 10 mit fünf Ergebnissen pro Seite beschränkt. Die feste Versionstabelle lieferte HTTP 503 nach 0,12 s, die jahresübergreifende Tabelle HTTP 503 nach 0,10 s. Die statische Konfiguration belegt noch nicht das tatsächlich vom öffentlichen Dienst ausgelieferte Schema oder die Vollständigkeit des Indexes.

Die Abfragen belegen keine funktionierende Variantenbeschaffung über einen anderen offiziellen Zugang. Die technischen Felder, vollständige deterministische Deduplizierung, Seitenfolge, Versionstreue, Ergebnismenge und Ressourcenbedarf einer solchen Beschaffung bleiben offen. Es wurde kein Zulassungsrohdatensatz vollständig heruntergeladen. Die Voraussetzungen für Etappe 17 sind weiterhin unerfüllt.
