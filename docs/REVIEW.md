# Empfehlungen zum Spec-Review vom 17.12.2026

Grundlage ist der Stand `95c6be0`. Die Punkte sind Vorschläge, bis ihre Freigabe ausdrücklich vermerkt ist. Maßgeblich bleiben die [bisherigen Entscheidungen](DECISIONS.md). Nach jeder Freigabe die Entscheidung mit Begründung dort festhalten und die betroffenen Anforderungen und Abnahmetests aktualisieren. Die Beispiele unten sind vorgeschlagene Prüfungen. Es wurden keine Laufzeittests durchgeführt.

## 1. Fahrzeuglaufleistung und persönliche Fahrstrecke

**Delegierte Umsetzungsentscheidung vom 18.12.2026.** Empfehlungen werden gemäß [Zusammenfassung](IMPLEMENTATION-DECISIONS.md) umgesetzt; Betreiberabnahme folgt.

[Produkt](PRODUCT.md) · [Datenmodell](DATA-MODEL.md)

Die Differenz zwischen Übernahme und Abgabe enthält auch Fahrten anderer Personen. Zwei getrennte Kennzahlen anzeigen. Für die Fahrzeuglaufleistung die Besitzregeln anwenden und für die persönlich dokumentierte Strecke die bekannten Distanzen eigener Fahrereignisse summieren. Beide Werte können sich überschneiden. Auf eine gemeinsame Summe verzichten, solange die Abgrenzung unsicher ist.

**Prüffall.** Bei Übernahme mit 10.000 km, Abgabe mit 20.000 km und zwei eigenen Fahrten über 200 und 350 km erscheinen 10.000 km Fahrzeuglaufleistung und 550 km persönliche Strecke. Ein Nutzungsartfilter wirkt nur auf zuordenbare Fahrten.

## 2. Zeiträume und Statistiken

**Delegierte Umsetzungsentscheidung vom 18.12.2026.** Empfehlungen werden gemäß [Zusammenfassung](IMPLEMENTATION-DECISIONS.md) umgesetzt; Betreiberabnahme folgt.

[Produkt](PRODUCT.md) · [Datenmodell](DATA-MODEL.md)

- Mehrjährige Ereignisse in jedem berührten Jahr auffindbar machen. In der Gesamtansicht jede Ereignis-ID einmal zählen. Jahreszahlen mit Überschneidungen sind nicht addierbar.
- Belegte Messintervalle an Jahresgrenzen zeitanteilig aufteilen. Bei mehrjährigen Fahrten mit ausschließlich manueller Gesamtstrecke dieselbe Schätzung nur bei eindeutigen Grenzen verwenden. Geschätzte Werte mit ≈ markieren. Erst für die Anzeige runden.
- Undatierte Fahrten nur zur Gesamtsumme rechnen. Bei zeitlich nicht aufteilbaren Strecken die Lücke in der Jahresansicht sichtbar machen. Unbekannte Werte nicht als null Kilometer auslegen.
- Laufenden Besitz bis zum heutigen Tag berücksichtigen. Nicht berechenbare Zeiträume aus dem Durchschnitt ausschließen und die Anzahl berücksichtigter Zeiträume anzeigen. Gemeinsame Wechseltage in der Gesamtbesitzdauer nur einmal zählen.
- Für Altersrekorde das Baujahr verwenden. Modelljahr und Erstzulassung separat ausweisen. Bei mehreren Energieträgern Mehrfachzählungen in der Verteilung kenntlich machen.

**Prüffall.** Eine Fahrt über Silvester bleibt ein Ereignis. Die ungerundeten Jahresanteile ergeben zusammen die erfasste Strecke. Ein zusätzliches undatiertes Ereignis verändert ausschließlich die Gesamtauswertung.

## 3. Kennzeichen und Beobachtungen

**Delegierte Umsetzungsentscheidung vom 18.12.2026.** Empfehlungen werden gemäß [Zusammenfassung](IMPLEMENTATION-DECISIONS.md) umgesetzt; Betreiberabnahme folgt.

[Datenmodell](DATA-MODEL.md) · [Produkt](PRODUCT.md)

Eine eigene `PlateObservation` verbindet Kennzeichen und Fahrereignis. Fahrzeug und beobachtetes Datum stammen aus der Fahrt. Mehrere Beobachtungen und die spätere Bestätigung bleiben nachvollziehbar. Beim Löschen oder Wiederherstellen einer Fahrt folgen nur ihre Beobachtungen. Eine unabhängig bestätigte Zuordnung bleibt bestehen.

Suchwert und Identität trennen. Die bisher vorgeschlagene Eindeutigkeit über Benutzer, Land und normalisierten Suchwert nur anwenden, wenn die Normalisierung eindeutig ist. Bei unklaren Formaten mehrere Kandidaten anbieten. Beim bestätigten Tageswechsel beide Zuordnungen mit Wechselhinweis anzeigen und die Bestätigung an das betroffene Paar und Datum binden.

**Prüffall.** Zwei Fahrten mit demselben Kennzeichen erfassen, die Zuordnung bestätigen, eine Fahrt korrigieren und die andere löschen. Nur die verbleibende Beobachtung folgt ihrem korrigierten Datum.

## 4. Papierkorb und verschachtelte Löschvorgänge

**Bestätigt am 18.12.2026.** Der gesamte folgende Vorschlag wird umgesetzt.

[Produkt](PRODUCT.md) · [Datenmodell](DATA-MODEL.md)

Pro Löschvorgang eine Kennung und einen Zeitpunkt speichern. Nur zu diesem Zeitpunkt aktive Kindobjekte dem Vorgang zuordnen. Frühere Löschfristen beibehalten. Solange das Fahrzeug gelöscht ist, die Einzelwiederherstellung seiner Kinder sperren und auf das Fahrzeug verweisen. Vor endgültiger Löschung alle abhängigen Einträge in der Vorschau berücksichtigen. Konfliktprüfung und Wiederherstellung zusammen in einer Transaktion ausführen.

**Prüffall.** Fahrt an Tag 1 löschen, Fahrzeug an Tag 11 löschen und an Tag 15 zurückholen. Die Fahrt bleibt bis zum Ablauf ihrer ursprünglichen Frist separat wiederherstellbar. Auch den Fristablauf bei weiterhin gelöschtem Fahrzeug prüfen.

## 5. Gleichzeitige Änderungen

**Bestätigt am 17.12.2026.** Der gesamte folgende Vorschlag wird umgesetzt.

[API und Architektur](ARCHITECTURE.md) · [Datenmodell](DATA-MODEL.md)

Für Bearbeitungen eine Versionskennung mitsenden. Bei veraltetem Stand einen Konflikt melden und das Neuladen ermöglichen. Für Regeln über mehrere Zeilen innerhalb einer Transaktion zuerst einen gemeinsamen, stabilen Datensatz sperren, danach prüfen und speichern. Beim Kennzeichen ist das der Kennzeichendatensatz, bei Besitz und Bildlimits das Fahrzeug. Mehrere Sperren immer in derselben Reihenfolge erwerben. Eindeutige FINs zusätzlich durch einen partiellen eindeutigen Index absichern.

**Prüffall.** Mit zwei unabhängigen Datenbankverbindungen parallel bearbeiten, wiederherstellen, Hauptbilder wechseln und bei 19 vorhandenen Bildern jeweils ein Bild hinzufügen. Kein stiller Änderungsverlust und höchstens 20 Bilder beim Standardlimit.

## 6. Startmigration und Katalogimport

**Bestätigt am 17.12.2026.** Zwei Sperren gemäß dem folgenden Vorschlag sind verbindlich.

[Betrieb](DELIVERY.md) · [Import](CATALOG-SYNC.md) · [Plan](PLAN.md)

Die ursprünglich beschlossene gemeinsame Sperre umfasst bis zu 30 Minuten Import bei 60 Sekunden Wartezeit für den Host. Ein zweiter Host kann dadurch bereits vor der Schemaprüfung ausfallen.

**Änderungsvorschlag zur bisherigen Entscheidung.** Eine eigene Importsperre über den ganzen Lauf halten. Download und Archivprüfung vor der gemeinsamen Sperre ausführen. Für Staging, Abgleich und Übernahme die gemeinsame Sperre anfordern und die Schemakompatibilität erneut prüfen. Bei Verbindungsverlust abbrechen. Auch die Datenbankphase kann länger als 60 Sekunden dauern. Für inkompatible Upgrades die alte Instanz vor der Migration stoppen, da die Sperre laufende API-Zugriffe nicht erfasst.

**Prüffall.** Zweiten Host während Download und Datenbankphase starten. Abbruch, Timeout, Verbindungsverlust und erneuten Sperrerwerb gegen PostgreSQL 16 prüfen. Migrationen bleiben im Anwendungshost.

## 7. Keycloak und Sitzungen

**Bestätigt am 17.12.2026.** Der gesamte folgende Vorschlag wird umgesetzt.

[Authentifizierung](ARCHITECTURE.md) · [Sitzungsdaten](DATA-MODEL.md)

Zuletzt geprüfte Client-Berechtigungen pro Sitzung speichern. Für Anmeldung und Erneuerung dieselbe validierte Rollenquelle festlegen, vorzugsweise die Client-Rollen im Access-Token unter `resource_access.<client-id>.roles` mit passender Zielgruppe. Die erforderlichen Mapper dokumentieren. Berechtigungen bei erfolgreicher Prüfung vollständig ersetzen.

Erneuerungen pro Sitzung instanzübergreifend serialisieren. Nach dem Warten Sitzungsstatus erneut lesen. Bei unklarem Ausgang einer Rotation keine parallelen Wiederholungen mit dem alten Token auslösen. Ist keine sichere Erneuerung mehr möglich, neue Anmeldung verlangen. Ein vorübergehender Ausfall bleibt von einer endgültigen Ablehnung unterscheidbar. Bei deaktiviertem oder entferntem Keycloak-Konto lokale Fachdaten erhalten.

**Prüffall.** Rollenentzug, verlorene Rotationsantwort und Logout während einer Erneuerung prüfen. Kein verspätetes Ergebnis darf eine gelöschte Sitzung wieder aktivieren.

## 8. Zeitzone und Datumsgrenzen

**Bestätigt am 17.12.2026.** Der gesamte folgende Vorschlag wird umgesetzt.

[Produkt](PRODUCT.md) · [Datenmodell](DATA-MODEL.md)

Eine konfigurierbare Anwendungszeitzone mit vorgeschlagenem Standard `Europe/Berlin` für „heute“, Stichtage und Jahresgrenzen verwenden. Technische Zeitpunkte bleiben UTC. Ungenaue Angaben nur als zukünftig ablehnen, wenn der frühestmögliche Tag in der Zukunft liegt. Für gleich datierte Einträge eine stabile Anzeigereihenfolge verwenden, aus der keine fachliche Reihenfolge abgeleitet wird.

**Prüffall.** Monatsende, Schaltjahr, Jahreswechsel und lokale Mitternacht bei abweichendem UTC-Datum prüfen. Beim bestätigten Besitzwechsel hat die Sonderregel für den Folgezeitraum Vorrang.

## 9. Tachokorrekturen und manuelle Strecken

**Bestätigt am 18.12.2026.** Der gesamte folgende Vorschlag wird umgesetzt.

[Produkt](PRODUCT.md) · [Datenmodell](DATA-MODEL.md)

Bei zwei plausiblen Ständen die Differenz verwenden. Eine vorhandene manuelle Strecke erst nach Bestätigung ersetzen. Bei rückläufigem Stand beide Werte mit Warnung behalten und eine manuelle Distanz zulassen. Ohne gültige Quelle bleibt die Strecke unbekannt. Bei zeitlich überlappenden Fahrten desselben Fahrzeugs warnen und bewusste Bestätigung erlauben. Abweichende historische FIN-Formate ebenfalls ausdrücklich bestätigen lassen.

**Prüffall.** Eine manuelle Strecke nachträglich durch zwei Stände ergänzen, den Endstand korrigieren und wieder entfernen. Keine frühere Distanz unbemerkt reaktivieren.

## 10. Katalogidentität und Fehlerbehandlung

**Bestätigt am 17.12.2026.** Der gesamte folgende Vorschlag wird umgesetzt.

[Import](CATALOG-SYNC.md) · [Quellen](SOURCES.md)

Vor dem Parser ein konkretes Release mit Manifest, Größen, Prüfsummen, Tabellen, Aliasbedingungen und Quellenrechten prüfen. Zwei Stände auf Schlüsseländerungen vergleichen. Nur belegte Beziehungen übernehmen. Fehlende Generationen oder Facelifts unbekannt lassen. Attribution auch nach Stilllegung erhalten.

Zuletzt gesehenes und erfolgreich angewandtes Release getrennt speichern. Eine unveränderte HTTP-Antwort nach fehlgeschlagenem Import darf den Wiederholungsversuch nicht unterdrücken. Bei belegter Sperre einen kurzen erneuten Versuch einplanen, ohne die Fehlerfolge zu erhöhen. Nach Sperrerwerb erneut prüfen, ob eine andere Instanz den Stand schon übernommen hat.

**Prüffall.** Import nach Download abbrechen, unveränderte Metadaten liefern und denselben Stand erfolgreich übernehmen. Zusätzlich ausgetauschtes Asset und massenhafte ID-Wechsel prüfen.

## 11. Globale Suche und Antwortzeiten

**Delegierte Umsetzungsentscheidung vom 18.12.2026.** Empfehlungen werden gemäß [Zusammenfassung](IMPLEMENTATION-DECISIONS.md) umgesetzt; Betreiberabnahme folgt.

[Architektur](ARCHITECTURE.md) · [Produkt](PRODUCT.md)

Freie globale Eingaben ausschließlich im POST-Body lokal verarbeiten. Keine Übernahme in URLs, Telemetrie oder externe Bildsuchen. Private und öffentliche Ergebnisse getrennt anzeigen. Eine bewusst leere Fahrzeugtypauswahl von fehlenden Einstellungen unterscheiden.

Als erste Messziele für das 95. Perzentil der serverseitigen Antwortzeit vorschlagen:

| Vorgang | Ziel |
|---|---:|
| Katalogsuche | 300 ms |
| Private Suche | 200 ms |
| Garage | 300 ms |
| Statistik | 1.000 ms |
| Fahrt speichern | 500 ms |

Vor verbindlicher Abnahme Hardware, Datenmenge, Parallelität und Cachezustand dokumentieren. Die 300 ms Eingabeverzögerung im Browser separat messen. Mit realistischem Katalog und PostgreSQL 16 ohne Extensions prüfen.

## 12. Fahrzeugbilder und Lizenzen

**Delegierte Umsetzungsentscheidung vom 18.12.2026.** Empfehlungen werden gemäß [Zusammenfassung](IMPLEMENTATION-DECISIONS.md) umgesetzt; Betreiberabnahme folgt.

[Produkt](PRODUCT.md) · [Quellen](SOURCES.md)

Vor Bibliothekswahl HEIC-Decodierung, WebP-Ausgabe, Metadatenentfernung und native Abhängigkeiten auf Linux AMD64 und ARM64 prüfen. Dateisignatur, Pixelzahl, Verarbeitungszeit und parallele Verarbeitung begrenzen. Mehrseitige oder animierte Dateien zunächst ablehnen. Orientierung vor dem Entfernen von EXIF und weiteren Metadaten korrigieren.

Für Wikimedia zulässige Lizenzen und Versionen festlegen. Quelle, Urheber, Lizenzlink und Änderungen dauerhaft anzeigen. Ohne ausreichende Rechte oder Angaben keine Übernahme anbieten. Eine ausdrückliche Hauptbildwahl bevorzugen, sonst eigene Fotos zuerst anzeigen.

**Prüffall.** Stark komprimiertes Bild mit extremen Abmessungen, falsche Dateiendung, GPS-Metadaten, fehlende Lizenz und Offline-Anzeige eines bereits übernommenen Bildes prüfen.

## 13. Vorschau, Backup und Upgrades

**Bestätigt am 17.12.2026.** Der gesamte folgende Vorschlag wird umgesetzt.

[Betrieb](DELIVERY.md) · [Plan](PLAN.md)

Bereits in Etappe 1 einen lokalen Docker-Build bereitstellen. Testprojekt und Konfiguration in allen Befehlen ausdrücklich trennen. Vorgeschlagener Aufruf für die spätere Vorschau:

```sh
docker compose -p cartrack-test --env-file .env.test -f compose.test.yaml up --build
```

Beim Stoppen dieselben Optionen verwenden. Das Testvolume nur nach bewusster Entscheidung entfernen. Lokale Secrets aus Git und Docker-Buildkontext ausschließen. Die eingeschränkte Anwendungsrolle bei der Datenbankinitialisierung getrennt vom privilegierten Bootstrap-Benutzer anlegen. Den vorhandenen Keycloak ab der Auth-Etappe weiterverwenden.

Vor Upgrades ein wiederherstellbares Backup erstellen. Bei inkompatiblem Schema den Start einer älteren Version verweigern. Für den Rückweg passende Anwendung und gesicherten Datenstand gemeinsam wiederherstellen. Nach Backup-Rücksicherung alte Sitzungen vor Freigabe invalidieren. Backups besonders schützen, da Schlüsselring und verschlüsselte Refresh-Tokens gemeinsam enthalten sind.

**Prüffall.** Vorschau parallel zu einer isolierten Produktionssimulation betreiben, Testvolume zurücksetzen und Produktionsdaten prüfen. Upgrade und Wiederherstellung mit eingeschränkter Rolle und fiktiven Daten erproben.

## 14. CI, Abnahme und Veröffentlichung

**Delegierte Umsetzungsentscheidung vom 18.12.2026.** Empfehlungen werden gemäß [Zusammenfassung](IMPLEMENTATION-DECISIONS.md) umgesetzt; Betreiberabnahme folgt.

[Delivery](DELIVERY.md) · [Plan](PLAN.md)

Fork-PRs mit isoliertem, kurzlebigem Test-Identitätsanbieter ohne persönliche Secrets prüfen. Vor Freigabe Rollen, Rotation und Logout mit echtem Keycloak testen. Die lokale Vorschau bleibt davon unabhängig. Tastaturbedienung, Fokusführung und verständliche Formularfehler in die UI-Abnahme aufnehmen.

Veröffentlichungen pro Ziel koordinieren. Vor Aktualisierung von `edge` den aktuellen Stand von `main` prüfen. Bewegliche Versionstags nur auf die jeweils höchste passende stabile Version setzen. Die CI-Freigabe anhand des vollständigen Commit-Hashs prüfen.

**Prüffall.** Nach Version 2.0.0 die Wartungsversion 1.5.3 veröffentlichen lassen, zunächst als simulierte Tag-Auswahl. `latest` bleibt auf 2.0.0. Ein verspäteter älterer Build darf `edge` nicht zurücksetzen. Einrichtung und Veröffentlichung bleiben separat freigabepflichtig.
