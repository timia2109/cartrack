# Datenmodell und Invarianten

Dieses Dokument beschreibt das Datenmodell einschließlich der nach Version 1.0 erweiterten physischen Fahrzeugidentität. Die [fachlichen Anforderungen](POST-MVP.md) und die [Abnahmenachweise](PROGRESS.md) dokumentieren Umfang und Prüfstand.

Ein `CarTrackDbContext`, eine PostgreSQL-Datenbank, eine Migrationshistorie. Alle CarTrack-Tabellen einschließlich Benutzer, Sitzungen, Schlüsselring, Katalog, Importstatus und EF-Core-Migrationshistorie liegen im PostgreSQL-Schema `public`. Zeitpunkte UTC/DateTimeOffset, vollständig bekannte Kalendertage DateOnly. Pflichtfelder, Grenzwerte und genaue Typen vor Implementierung mit Nutzer klären, sofern nicht eindeutig.

Alle fachlichen Entitäten erhalten ihre interne UUIDv7 vor dem Speichern über `Guid.CreateVersion7()` in .NET 10. PostgreSQL 16 speichert diese IDs und die zugehörigen Fremdschlüssel als `uuid`. Externe IDs bleiben separate Referenzen. Die EF-Core-Migrationshistorie und `DataProtectionKeys` behalten die vom Framework vorgesehenen Schlüssel.

Fachliche Tagesgrenzen verwenden die konfigurierbare Anwendungszeitzone (Standard `Europe/Berlin`). Ungenaue zukünftige Angaben werden nur abgelehnt, wenn ihr frühestmöglicher Tag nach dem aktuellen lokalen Tag liegt. Bearbeitungen verwenden eine Versionskennung. Regeln über mehrere Zeilen sperren den gemeinsamen Fahrzeug- oder Kennzeichendatensatz in der Transaktion; mehrere Sperren werden in stabiler Reihenfolge erworben. Ein partieller eindeutiger Index sichert nicht gelöschte FINs je Benutzer ab.

```mermaid
erDiagram
    USER ||--o{ VEHICLE : owns_record
    PHYSICAL_VEHICLE ||--o{ VEHICLE : groups
    PHYSICAL_VEHICLE ||--o{ VEHICLE_ODOMETER_MEASUREMENT : tracks
    USER ||--o{ PERSONAL_API_KEY : manages
    VEHICLE ||--o{ SHARING_INVITATION : invites
    USER ||--o{ LICENSE_PLATE : records
    MANUFACTURER ||--o{ MODEL : makes
    MODEL ||--o{ MODEL_YEAR : includes
    MODEL ||--o{ GENERATION : includes
    GENERATION ||--o{ FACELIFT : includes
    FACELIFT o|--o{ VEHICLE : describes
    MODEL o|--o{ VEHICLE : references
    GENERATION o|--o{ VEHICLE : describes
    VEHICLE ||--o{ DRIVING_EVENT : has
    VEHICLE ||--o{ OWNERSHIP_PERIOD : has
    OWNERSHIP_PERIOD ||--o{ ODOMETER_READING : has
    VEHICLE ||--o{ PLATE_ASSIGNMENT : has
    LICENSE_PLATE ||--o{ PLATE_ASSIGNMENT : assigned
    VEHICLE ||--o| TECHNICAL_DETAILS : has
    VEHICLE ||--o{ VEHICLE_IMAGE : has
```

## Private Entitäten (Kern)
| Entität | Felder / Bedeutung |
|---|---|
| User | Id (UUIDv7), Issuer, Subject, DisplayName?, UserName?, Language?, Theme (System als Standard, Light oder Dark), DefaultPlateCountryCode?, CreatedAt, LastLoginAt. Eindeutig über (Issuer, Subject) |
| PhysicalVehicle | Stabile physische Fahrzeug-ID, gegebenenfalls erhaltene historische Besitzmesswerte |
| Vehicle | Id, UserId, PhysicalVehicleId, IsHistoricalSnapshot, nullable CatalogModelId/GenerationId/FaceliftId/ModelYearId, Hersteller-/Modellname als gespeicherter Snapshot (manuell möglich), VehicleType?, GenerationName?, FaceliftName?, SeriesCode?, Modelljahr?, Baujahr?, Erstzulassung?, Farbe?, Trim?, VIN?, HSN?, TSN?, Nickname?, Notizen?, CreatedAt, UpdatedAt |
| DrivingEvent | Id, VehicleId, Date?, EndDate?, StartOdometerKm?, EndOdometerKm?, ManualDistanceKm?, UsageType?, OtherUsageDescription? (nur bei Sonstige), Notes?; Datum ist fachlich, kein GPS/Tracking |
| OwnershipPeriod | Id, VehicleId, From?, Until?, Status, OwnershipType?, OtherOwnershipDescription? (nur bei Sonstige), Notes? |
| OdometerReading | Id, OwnershipPeriodId, Kilometerstand in km, Ablesedatum soweit bekannt, Zuordnung zur Übernahme, Zwischenablesung oder Abgabe |
| VehicleOdometerMeasurement | Id, PhysicalVehicleId, Benutzerreferenz, Kilometerstand, bestimmbarer Ablesezeitpunkt, Wiederholungs-ID |
| SharingInvitation | SenderId, RecipientId, VehicleId, PhysicalVehicleId, Art und Status, optional Fahrt-ID und Version, Empfänger-Fahrzeug-ID nach Annahme, Vorschau, Erstellungs- und Antwortzeitpunkt |
| DriveInvitationSnapshot | Einladung, gespeicherte historische Profil- und Bilddaten, begrenzte Vorschau |
| SharedDriveLink | PhysicalVehicleId, DrivingEventId, Referenz zur Anzeige einer Fahrt in der ursprünglichen Fahrzeugchronik |
| LicensePlate | Id, UserId, CountryCode, DisplayValue, NormalizedValue (Suchwert), CanonicalValue? (eindeutig belegte Identität); partielle Eindeutigkeit von UserId+CountryCode+CanonicalValue |
| PlateAssignment | Id, UserId, LicensePlateId, VehicleId, SharedAssignmentId, ValidFrom, ValidUntil?, IsPrimary, bestätigter Übergang ggf. mit Vorgänger-ID und Tag; ausschließlich bestätigte Zuordnung. |
| PlateObservation | Id, UserId, LicensePlateId, DrivingEventId; Datum und Fahrzeug stammen aus dem Fahrereignis, keine erfundene Gültigkeitsperiode. |
| TechnicalDetails | VehicleId (1:0..1), DisplacementCc?, PowerKw?, PowertrainType?, EnergySources?, Transmission?, DriveType?, EngineCode?, Cylinders?, TorqueNm?, GearCount?, BatteryCapacityKWh?, ElectricRangeKm?, ChargingPowerKw?, TopSpeedKmh?, Acceleration0To100KmhSeconds?, LengthMm?, WidthMm?, HeightMm?, WheelbaseMm?, CurbWeightKg?, GrossVehicleWeightRatingKg?, BodyStyle?, DoorCount?, SeatCount? |
| VehicleImage | Id, VehicleId, SharedImageId, SourceType (Upload oder Modellbild), IsPrimary, SourceUrl?, Author?, LicenseName?, LicenseUrl?, Attribution?, CreatedAt, DeletedAt?, DeletionOperationId?. Höchstens ein aktives Hauptbild pro Fahrzeug. Herkunft und Lizenz für externe Bilder erhalten. |

Bei der ersten berechtigten Anmeldung erhalten `CreatedAt` und `LastLoginAt` den Anmeldezeitpunkt. Auch bei parallelen Erstanmeldungen entsteht genau ein Benutzer pro `(Issuer, Subject)`. Folgeanmeldungen aktualisieren `DisplayName`, `UserName` aus Keycloak und `LastLoginAt`. Die lokale Einladungssuche zeigt ausschließlich die dafür benötigte Benutzer-ID und die beiden Namen. Die persönliche Sprachwahl (`de`, `en` oder ohne Auswahl die Browsersprache mit englischem Fallback) und `CreatedAt` bleiben erhalten. Die Benutzertabelle speichert keine Passwörter, E-Mail-Adressen oder Rollen.

Die Fahrzeugtypauswahl ist eine persönliche Einstellung des Benutzers. `UserCatalogVehicleTypePreference` speichert pro `UserId` und `CatalogVehicleTypeId` die explizite Abweichung `Enabled`. Fehlende Zuordnungen verwenden die vier definierten Standardtypen; alle anderen Typen sind zunächst deaktiviert. Eine Stilllegung im Katalog bewahrt vorhandene Einstellungen. Die Einstellung verändert weder gemeinsame Katalogdaten noch bestehende Fahrzeugzuordnungen.

Fahrzeugmodell ist nicht konkretes Auto. Ein manueller Eintrag erfordert mindestens Hersteller und Modell; Referenzen können fehlen. Keine Ableitung nicht vorhandener Motor-/Ausstattungsdaten. Freitext ggf. für nicht abgedeckte Fahrzeugtypen statt falscher Pflichtwerte.

Die Migration legt für alle bisherigen Fahrzeuge eine eigene physische Identität unter ihrer vorhandenen Fahrzeug-ID an. Persönliche Historien, Löschgruppen und FK-Referenzen bleiben erhalten. Die Annahme gemeinsamer Besitz-Einladungen erzeugt eine weitere persönliche Referenz mit derselben physischen ID. Gemeinsame Profilressourcen werden in der physischen Transaktion synchronisiert. Die personenbezogenen Kennzeichen- und Bildreferenzen bleiben durch die gemeinsamen Zuordnungs-IDs identifizierbar. Historische Referenzen erhalten beim Besitzende eine eigene physische ID und behalten den zum Abtrennungszeitpunkt vorhandenen Datenstand. Bei rückwirkendem Ende werden die zum Abgabestichtag ausdrücklich bestätigten Profilangaben und einzeln bestätigten Bilder übernommen. Ohne bestätigte Zusatzangaben bleiben Hersteller, Modell und persönliche Texte erhalten. Zeitlich belegte Kennzeichen und Messwerte werden bis zum Abgabedatum eingegrenzt. Vor der Abtrennung gelöschte gemeinsame Kennzeichenzuordnungen und Bilder verbleiben in den Papierkörben der aktiven Mitglieder. Die ehemaligen Besitzer besitzen nur die eingefrorenen aktiven Profilressourcen und ihre persönliche Historie.

Eine akzeptierte Fahrteinladung ordnet die Fahrt dem Empfänger und dessen persönlicher Referenz zu. Deren historische Profilinformationen werden unabhängig von späteren Änderungen des gemeinsamen Fahrzeugs gespeichert. Die ursprüngliche Chronik kann die Fahrt weiterhin anhand einer expliziten Referenz anzeigen.

## Antriebsangaben
Motorisierung, Energieträger, angetriebene Räder und Getriebe sind unabhängig voneinander optional. Für Energieträger sind mehrere unterschiedliche Werte möglich, für die übrigen Kategorien jeweils höchstens einer. Jede Kategorie erlaubt bei „Sonstige“ einen eigenen optionalen Freitext.

## Laufleistung je Besitzzeitraum
Ablesungen gehören zum jeweiligen privaten Besitzzeitraum. Für laufenden Besitz die Differenz zwischen dem jüngsten bekannten Zwischenstand und dem Übernahmestand ausweisen, für beendeten Besitz die Differenz zwischen Abgabe und Übernahme. Fehlt ein erforderlicher Stand, bleibt die entsprechende Laufleistung unbekannt. Bei rückläufigen Ständen warnen und keine negative Laufleistung ausweisen. Weder Zwischenstände noch Strecken aus Fahrereignissen addieren.

Die zusätzliche physische Messhistorie legt zeitlich bestimmbare Messungen am physischen Fahrzeug ab. Die gemeinsame Übersicht enthält zudem vorhandene persönliche Besitzmesswerte mit ihrer ursprünglichen zeitlichen Genauigkeit. Gleichlautende Wiederholungen einer Messanfrage sind idempotent, widersprüchliche Wiederholungen führen zum Konflikt.

## Grundlagen für Statistiken
Fahrzeuge anhand ihrer privaten Fahrzeug-ID zählen. Mehrere Fahrereignisse oder Besitzzeiträume desselben Fahrzeugs erzeugen kein weiteres Fahrzeug. Fehlende Messwerte bleiben unbekannt. Bei jahresübergreifenden Abständen zwischen aufeinanderfolgenden datierten Kilometerständen die Differenz im Verhältnis der auf jedes Kalenderjahr entfallenden Zeitanteile aufteilen. Nur innerhalb belegter Messintervalle schätzen. Ablesungen und Originaldaten bleiben unverändert. Die Summe der ungerundeten Anteile entspricht der gemessenen Differenz.

Vor einer Interpolation müssen die erfassten Datumsangaben eine eindeutige zeitliche Reihenfolge ergeben und die Kilometerstände widerspruchsfrei sein. Erst danach verwendet die Statistik für tagesgenaue Ablesungen den erfassten Tag, für Monats- und Jahresangaben die Mitte des jeweiligen Kalendermonats oder Kalenderjahres. Diese Bezugspunkte werden weder als Ablesedatum gespeichert noch zur Auflösung einer unklaren Reihenfolge verwendet. Undatierte Ablesungen erhalten keinen Bezugspunkt.

## Strecke je Fahrereignis
Kilometerstände und manuelle Distanz sind optional und nicht negativ. Bei zwei Ständen mit Ende ≥ Beginn ergibt sich die Strecke aus der Differenz. Nach Korrekturen gilt die aktualisierte Differenz. Die manuelle Distanz ist eine Alternative zur Berechnung. Eine vorhandene manuelle Strecke wird erst nach bestätigtem Ersatz durch plausible Tachostände entfernt. Bei späterem Fehlen eines Stands wird die alte manuelle Strecke nicht reaktiviert. Bei rückläufigen Ständen darf zusätzlich eine manuelle Strecke gespeichert werden. Ohne berechenbare oder eingegebene Strecke bleibt die Distanz unbekannt.

## Metrische Einheiten
Pro Messgröße wird ein Wert gespeichert. Leistung und Ladeleistung in kW, Batteriekapazität in kWh und Beschleunigungszeit in Sekunden unterstützen Dezimalwerte. Für Hubraum gilt cm³, für Drehmoment Nm, für Reichweite km, für Höchstgeschwindigkeit km/h, für Abmessungen mm und für Gewicht kg.

Bei Eingabe in metrischen PS oder Litern rechnet CarTrack in die Speichereinheit um (1 PS = 0,73549875 kW, 1 l = 1.000 cm³). Rundung für die Anzeige darf den gespeicherten Wert nicht verändern.

## Baujahr, Modelljahr und Erstzulassung
Alle drei Angaben sind unabhängig und optional. Baujahr und Modelljahr sind Jahreszahlen. Das Modelljahr kann auch ohne Katalogreferenz erfasst werden. Die Erstzulassung behält beim Speichern, Lesen und Bearbeiten die eingegebene Genauigkeit (Jahr, Monat mit Jahr oder vollständiges Datum). Fehlende Bestandteile bleiben unbekannt. Kein Feld wird aus einem anderen abgeleitet. Historische Datumsfelder erhalten jeweils getrennte nullable Jahr-, Monat- und Tag-Spalten. Datenbank-Constraints stellen gültige Komponenten und deren Hierarchie sicher; die fachliche Datumsgenauigkeit wird ohne Ersatzdatum gespeichert.

## Zeitintervalle und Identität
- Bei Fahrereignissen, Besitz- und Kennzeichenzeiträumen sowie Erstzulassung die Genauigkeit je Datumsangabe erhalten (Jahr, Monat mit Jahr oder vollständiger Tag). Ein ungenaues Datum beschreibt einen unbekannten Tag innerhalb des angegebenen Monats oder Jahres. Es belegt keine durchgehende Gültigkeit für den gesamten Monat oder das gesamte Jahr.
- Eine Überschneidung ist eindeutig, wenn sie bei jeder zulässigen Präzisierung besteht. Besteht sie nur bei manchen Präzisierungen, ist sie möglich. In diesem Fall warnen und das Speichern zulassen. Bei späterer Präzisierung erneut prüfen.
- Für Kennzeichenzuordnungen, Besitzzeiträume und mehrtägige Fahrereignisse zählt der Endtag in API und Oberfläche zum Zeitraum. Ein eindeutig vor dem Beginn liegendes Ende ist ungültig.
- Eine bestätigte Kennzeichenzuordnung erfordert einen bekannten Beginn. Das Ende ist bekannt oder ausdrücklich offen. Bei einer beobachteten Zuordnung bleiben beide Gültigkeitsgrenzen unbekannt. Das Beobachtungsdatum stammt aus dem jeweiligen Fahrereignis und bleibt bei undatierten Fahrten unbekannt. Mehrere Beobachtungen begründen keine durchgehende Gültigkeit. Bei nachträglicher Bestätigung bleiben die Beobachtungen erhalten.
- Der Besitzbeginn ist optional. Der Besitzstatus unterscheidet aktuellen Besitz mit oder ohne geplantem Ende, beendeten Besitz mit Enddatum und beendeten Besitz mit unbekanntem Enddatum. Aus fehlenden Daten keine zeitliche Zuordnung ableiten.
- Bei tagesgenauem Besitz- oder Kennzeichenende bleibt der Zeitraum am Endtag aktiv und ist ab dem Folgetag beendet. Bei monatsgenauem geplantem Ende wechselt der Status am ersten Tag des Folgemonats, bei jahresgenauem Ende am 1. Januar des Folgejahres. Der berechnete Stichtag dient ausschließlich dem Statuswechsel. Eingabe, Anzeige und Überschneidungsprüfung behalten die ursprüngliche Genauigkeit. Für ausdrücklich beendeten Besitz mit unbekanntem Enddatum gilt kein automatischer Wechsel.
- Für Kennzeichen bedeutet null nur dann „offen gültig“, wenn der Nutzer eine bestätigte offene Zuordnung erfasst hat; eine unbekannte Grenze bei bloßer Beobachtung bedeutet nicht unendlich gültig. Status muss das eindeutig unterscheiden. Nicht automatisch ein Ende auf Basis späterer Beobachtungen erfinden.
- Eindeutige Überschneidungen bestätigter Zuordnungen desselben Kennzeichens eines Benutzers zu verschiedenen Fahrzeugen ablehnen. Einzige Ausnahme ist ein ausdrücklich bestätigter Wechsel am selben Tag. Alle API-Schreibwege prüfen über EF Core beim Anlegen, Ändern, Bestätigen und Wiederherstellen die Überschneidung mit anderen bestätigten Zuordnungen. Prüfung und Speicherung müssen auch bei parallelen Anfragen atomar sein. Direkte SQL-Änderungen außerhalb der Anwendung sind von dieser Garantie ausgenommen. Beobachtungen als unsichere Kandidaten, nicht als bestätigte Intervalle. Mehrere gemeinsame Tage lassen sich auch durch Bestätigung nicht freigeben.
- Ein Wechsel am selben Tag setzt voraus, dass das tagesgenaue Ende der bisherigen Zuordnung und der tagesgenaue Beginn der folgenden Zuordnung identisch sind. Die Bestätigung für diesen Übergang festhalten, ohne Uhrzeiten zu erfinden. Gleiche Monats- oder Jahresangaben allein belegen keinen gemeinsamen Wechseltag.
- Ein Fahrzeug kann beliebig viele unterschiedliche Kennzeichen gleichzeitig haben, auch aus demselben Land. Jede Zuordnung hat ihren eigenen Zeitraum. Pro Fahrzeug kann höchstens eine aktive Zuordnung als Hauptkennzeichen markiert sein. Der Wechsel der Markierung verändert keine Gültigkeitszeiträume.
- Besitzzeiträume unterschiedlicher Fahrzeuge dürfen sich überschneiden. Für dasselbe Fahrzeug sind mehrere aufeinanderfolgende Zeiträume zulässig, aber höchstens einer darf aktuell sein, auch bei unbekannten Datumsangaben. Eindeutige Überschneidungen ablehnen. Bei lediglich möglichen Überschneidungen durch ungenaue Daten warnen.
- Einzige Ausnahme für eine eindeutige Überschneidung ist ein ausdrücklich bestätigter Besitztypwechsel mit identischem, tagesgenauem End- und Starttag. Beide Zeiträume behalten den gemeinsamen Tag in der Historie. Ab dem bestätigten Wechsel ist nur der Folgezeitraum aktuell, sofern er noch läuft. Diese Regeln gelten auch beim Bearbeiten und Wiederherstellen.
- Kennzeichen sind optional. Für neue Kennzeichen gilt die persönliche Ländervorauswahl, ohne Einstellung Deutschland. Der am Kennzeichen gespeicherte ISO-Ländercode bleibt unabhängig von späteren Änderungen der Vorauswahl.
- Die Originalschreibweise bleibt in `DisplayValue` erhalten. Für die Suche `NormalizedValue` nach belegten länderspezifischen Regeln konservativ bilden. Unbekannte oder historische Formate ohne strikte Formatprüfung zulassen. Keine automatische Zusammenführung bei unklarer Normalisierung. Identische Suchwerte bleiben je Land und Benutzer getrennt.
- Die FIN ist optional und bleibt lokal. Vor Prüfung, Suche und Speicherung Leerzeichen entfernen und in Großbuchstaben umwandeln. Leere Eingaben gelten als fehlend. Moderne FINs müssen genau 17 Zeichen aus A–Z ohne I, O und Q sowie 0–9 enthalten. Abweichende historische Formate sind nach Warnung und bewusster Bestätigung zulässig.
- Jede angegebene normalisierte FIN ist unter den nicht gelöschten Fahrzeugen je Benutzer eindeutig, auch bei historischen Formaten und parallelen Änderungen. Mehrere Fahrzeuge ohne FIN sind erlaubt. Suche und Duplikatprüfung bleiben auf das eigene Konto beschränkt. Nie extern versenden.
- Lookup mit Datum liefert bestätigte Zuordnung, vergangene Zuordnungen und unsichere Beobachtungen klar getrennt. Keine automatische Fahrzeug-Zusammenführung.

## Katalog- und Sync-Entitäten (Vorschlag)
Manufacturer, Model (inkl. VehicleType), ModelYear, vollständiger belegter Identity-Graph mit Generationen, Facelift-Ständen, Aliasen, Quellen/Provenienz und Märkten, Lifecycle/Active-Status und CanonicalHash. ProviderState (zuletzt gesehenes und erfolgreich angewandtes Release mit Version/Hashes, letzter Prüfzeitpunkt, Wiederholungsstand und nächste Fälligkeit), SyncRun (Start/End/Status/Counts/Fehler ohne private Inhalte). Jede dauerhafte Katalogtabelle speichert Provider und ihren typisierten externen Schlüssel mit eindeutigem Index. Interne UUIDv7 bleiben die IDs für dauerhafte Referenzen. Entfallene Katalogdatensätze bleiben referenzierbar; persönliche Snapshots/Referenzen niemals durch Import überschreiben. Reaktivierung/Umbenennung bewahren interne Identität, wenn externe Zuordnung belastbar ist.

Generationen und Facelift-Stände können Baureihencodes und belegte Produktionszeiträume tragen. Katalogreferenzen eines Fahrzeugs müssen zum selben Modell und zur selben Generation passen. Manuelle Angaben zu Generation, Facelift und Baureihencode gehören zum privaten Fahrzeug und erfordern keine Katalogreferenz.

Evidenz speichert die externe Beleg-ID, externe Quellen-ID, Original-URL, Abrufdatum und Belegtext. Die interne Quellen-FK darf fehlen, wenn der Upstream keine Quellenmetadaten liefert. Fehlende Metadaten sind anhand der nullable FK erkennbar, eine später belegte Quelle kann ohne Änderung der Evidenz-UUID aufgelöst werden. Ein aufgelöster Quellenbezug muss zur Original-ID und zum selben Provider passen.

Die eigene Alias-Tabelle speichert alternative Bezeichnungen mit ihrer Quelle und dem belegten Bezug zum Hersteller oder Modell. Aliase dienen der Suche und ersetzen keine Identitätsschlüssel.

## Bildspeicher
Für private Uploads speichert PostgreSQL das optimierte WebP-Bild und die zugehörige WebP-Vorschau als Binärdaten. Die Originaldatei wird nicht persistiert. Ausgewählte Wikimedia-Bilder werden dauerhaft mit Originalquelle, Urheber, Lizenz und Lizenzlink in PostgreSQL gespeichert. Identische öffentliche Bildinhalte möglichst nur einmal speichern. Die persönlichen Fahrzeugzuordnungen bleiben getrennt. Das Löschen einer Zuordnung darf andere Referenzen nicht beschädigen. Die Zuordnung zum Fahrzeug und die Metadaten bleiben beim Bild erhalten. Beim Verschieben eines Fahrzeugs in den Papierkorb bleiben seine privaten Bilder für die Wiederherstellung erhalten. Beim endgültigen Löschen werden die zugehörigen privaten Bilddaten mit entfernt.

## Technische Daten
Die Tabelle `UserSessions` im bestehenden `CarTrackDbContext` enthält pro Sitzung einen Datensatz. `Id` identifiziert die Sitzung, `UserId` verweist auf den Benutzer. `EncryptedRefreshToken` enthält das mit ASP.NET Core Data Protection verschlüsselte Refresh-Token. `ClientRoles` enthält die zuletzt erfolgreich geprüften relevanten CarTrack-Client-Rollen. `CreatedAt`, `LastActivityAt`, `LastValidatedAt` und `ExpiresAt` erfassen Beginn, letzte Aktivität, letzte erfolgreiche Berechtigungsprüfung und Ablaufzeitpunkt. `RefreshAttemptStartedAt` hält einen begonnenen Erneuerungsversuch dauerhaft fest, bevor der Refresh-Token den Host verlässt. Unklare Token-Rotation und konkurrierender Logout dürfen weder zur erneuten Verwendung eines möglicherweise bereits rotierten Refresh-Tokens noch zur Reaktivierung einer gelöschten Sitzung führen. Es wird kein ID-Token für den Logout gespeichert.

Die Tabelle `DataProtectionKeys` enthält den Schlüsselring von ASP.NET Core Data Protection. Sie gehört zum bestehenden `CarTrackDbContext` und wird über dessen gemeinsame EF-Core-Migrationen angelegt.

`PersonalApiKeys` speichert Id, UserId, Name, SecretHash, CreatedAt, ExpiresAt und RevokedAt. Die zufällige Zugangskennung wird einmal im Erstellungsresultat ausgegeben. Ein Restore erfordert den Widerruf auch der im Backup noch gültigen Schlüssel, bevor erneut Traffic erlaubt wird.

## Datenbankregeln
FKs/Indices, unique `(issuer, subject)`, private Parent-/Child-Ownership sicherstellen (ggf. Composite FK mit UserId für beide Seiten einer Zuordnung), Katalog-FKs kein Cascade auf private Fahrzeuge. Für den persönlichen Papierkorb Eigentümer, Löschzeitpunkt und Löschvorgangs-ID speichern. Gemeinsam gelöschte Einträge erhalten dieselbe ID; früher einzeln gelöschte Einträge behalten ihre ursprüngliche ID und Frist. Solange ein Fahrzeug gelöscht ist, seine Kindobjekte nur über den passenden Fahrzeug-Wiederherstellungsvorgang wiederherstellen. Einträge im Papierkorb bleiben bei der FIN- und Zeitraumprüfung außer Betracht. Bei Wiederherstellung die gesamte Auswahl einschließlich Korrekturen gegen den aktuellen Bestand und untereinander prüfen. Prüfung und Wiederherstellung erfolgen in einer Transaktion. Bei Konflikt, Fehler oder Abbruch bleiben alle betroffenen Daten unverändert. Indizes für UserId, Fahrzeugdatum, Kennzeichen-Suche, Modellnamen. Die Katalogsuche muss ohne PostgreSQL-Extensions funktionieren. Keine ungescopten globalen VIN/Kennzeichen-Lookups. EF-Migrationen beinhalten Constraints; Tests gegen echtes PostgreSQL, inklusive paralleler konkurrierender Änderungen.
