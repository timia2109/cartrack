# Fachliche Spezifikation

Dieses Dokument beschreibt den freigegebenen MVP. Die am 21.12.2026 bestätigten, noch umzusetzenden [Erweiterungen nach Version 1.0](POST-MVP.md) präzisieren den zukünftigen Umfang und die Änderungen an den Zugriffs- und Besitzregeln.

## Ziel und Grenzen
CarTrack dokumentiert die persönliche Geschichte tatsächlich gefahrener und besessener Autos, kein Fahrtenbuch. Keine GPS-Aufzeichnung, keine Aufzeichnung von Routen, keine Pflicht zur Erfassung täglicher Fahrten eigener Autos. Mehrere Benutzer mit privaten, getrennten Daten; gemeinsamer öffentlicher Modellkatalog innerhalb der Installation. Die erste Version benötigt keine kostenpflichtige Fahrzeug-API.

Finanzielle Funktionen sind für die gesamte Anwendung ausgeschlossen. CarTrack erfasst keine Preise, Raten, Zahlungen oder laufenden Kosten und berechnet weder Wertveränderungen noch andere finanzielle Kennzahlen.

## Kern-Use-Cases
1. **Gefahrenes Auto erfassen:** Optionales Datum (heute, rückdatiert oder unbekannt), optional Kennzeichen/FIN eingeben, bekannte Fahrzeuge mit zeitlichem Kontext finden, Zuordnung bestätigen oder neues konkretes Fahrzeug anlegen. Fahrzeug per Hersteller/Modell/Jahr im lokalen Katalog auswählen oder manuell erfassen. Nach dem Speichern erscheint ein Fahrereignis in der Historie. Weitere Informationen können später ergänzt werden.
2. **Dasselbe Auto erneut fahren:** Vorhandenes konkretes Fahrzeug auswählen, zusätzliches Fahrereignis speichern, keine Duplikate des Fahrzeugdatensatzes. Bei unsicherer Identität bewusst neues Fahrzeug anlegen können. Keine automatische Zusammenführung aufgrund gleicher Modellnamen oder Kennzeichen.
3. **Eigenes Auto erfassen:** Fahrzeug wie oben anlegen/auswählen, Besitzstatus und bekannte Datumsangaben erfassen. Keine täglichen Fahrereignisse nötig. Verkauf beendet den Zeitraum; erneuter Erwerb kann einen weiteren Zeitraum desselben Fahrzeugs erzeugen. Mehrere eigene Autos gleichzeitig erlaubt.
4. **Kennzeichenhistorie:** Ein Auto kann verschiedene Kennzeichen tragen, dasselbe Kennzeichen zu unterschiedlichen Zeiten an verschiedene Autos vergeben sein. Beispiel: HER-CT 123 vom 01.01.2021 bis einschließlich 14.07.2022 an Auto A, später an B. Historische Suche nutzt das relevante Datum und zeigt Unsicherheit an. Nutzer bestätigt eine Zuordnung. Unbekannte Gültigkeit von Mietwagenkennzeichen darf nicht zu einer erfundenen dauerhaften Zuordnung werden.
5. **Details ergänzen:** Farbe, Ausstattung, FIN, Baujahr/Modelljahr/Erstzulassung, Hubraum, Leistung usw. freiwillig; eigene Fahrzeuge können detaillierter erfasst werden. Felder dürfen leer sein, kein Raten aus Modellname oder Bild.
6. **Historie betrachten:** Liste/Zeitleiste mit Fahrereignissen und Besitzperioden, getrennte Garage für aktuelle/ehemalige eigene Autos, Fahrzeugdetail mit Kennzeichenhistorie, technischen Angaben und optionalem Bild. Suche und Filter. Keine Anzeige fremder Nutzerinformationen.
7. **Fahrzeugbilder verwalten:** Eigene Fotos hochladen, Modellbilder auswählen und ein Hauptbild festlegen. Fahrzeuge lassen sich jederzeit ohne Bild erfassen und ansehen.

## Fahrzeugbilder im MVP
Die Fahrzeugdetailansicht enthält eine Galerie für mehrere Bilder. Eigene Fotos sind ausschließlich für den jeweiligen Benutzer sichtbar und haben Vorrang vor öffentlichen Modellbildern. Nutzer bestimmen das Hauptbild selbst.

Die Bildersuche über Wikidata und Wikimedia Commons schlägt Bilder anhand öffentlicher Katalogdaten zu Modell, Generation und gegebenenfalls Facelift vor. Erst nach manueller Auswahl wird ein Bild zugeordnet. Die Ansicht zeigt Quelle, Urheber und Lizenz des externen Bildes. Die Suche übermittelt weder FIN noch Kennzeichen, eigene Fotos oder andere private Daten. Bei fehlendem oder nicht verfügbarem Bild erscheint ein Platzhalter.

### Ausgewählte Wikimedia-Bilder
Suchergebnisse erscheinen als Vorschau. Erst nach manueller Auswahl speichert CarTrack das Bild dauerhaft in PostgreSQL. Die Galerie zeigt es einschließlich Originalquelle, Urheber, Lizenz und Lizenzlink auch ohne Verbindung zu Wikimedia an. Soweit die Lizenz es zulässt, gelten dieselben Optimierungen wie für eigene Fotos.

### Eigene Fotos
CarTrack nimmt JPEG, PNG, WebP und HEIC an. Standardmäßig sind bis zu 20 MB je Upload und 20 Bilder je Fahrzeug erlaubt. Vor dem Speichern korrigiert CarTrack die Ausrichtung, entfernt EXIF-Daten einschließlich GPS- und Kamerainformationen und erzeugt WebP-Bilder mit Qualitätseinstellung 85. Das Seitenverhältnis bleibt erhalten. Kleinere Bilder werden nicht vergrößert.

Die längste Kante misst höchstens 2.560 Pixel, bei Vorschaubildern höchstens 400 Pixel. Garage, Listen und Historie verwenden die Vorschau. Die Originaldatei wird nach der Verarbeitung nicht aufbewahrt.

## Fahrzeugprofil im MVP
Die Schnellerfassung verlangt für das Fahrzeug nur Hersteller und Modell. Alle übrigen Angaben können einzeln und später ergänzt werden. Die technischen Kategorien sind unabhängig voneinander aufklappbar.

| Bereich | Optionale Angaben |
|---|---|
| Grunddaten | Fahrzeugtyp, Generation, Facelift, Baureihencode, Ausstattungsvariante, Baujahr, Modelljahr, Erstzulassung, Farbe, FIN, HSN, TSN, persönlicher Spitzname, Notizen |
| Motor | Motorcode, Hubraum, Zylinderzahl, Leistung, Drehmoment |
| Antrieb | Motorisierung, Energieträger, angetriebene Räder, Getriebe, Ganganzahl |
| Elektromobilität | Batteriekapazität, elektrische Reichweite, Ladeleistung |
| Fahrleistungen | Höchstgeschwindigkeit, Beschleunigung von 0 auf 100 km/h |
| Abmessungen | Länge, Breite, Höhe, Radstand |
| Gewicht | Leergewicht, zulässiges Gesamtgewicht |
| Karosserie | Karosserieform, Türen, Sitzplätze |

Katalogwerte können übernommen werden, wenn sie für das ausgewählte Fahrzeug eindeutig belegt sind. Unbekannte oder mehrdeutige Werte bleiben bis zur manuellen Eingabe leer.

## Internationale Kennzeichen
Kennzeichen aus aller Welt sind optional erfassbar. Die Länderauswahl zeigt ISO-Ländercodes und ausgeschriebene Ländernamen. Deutschland ist vorausgewählt. Nutzer können ihre persönliche Vorgabe ändern und bei jeder Erfassung ein anderes Land wählen. Diese Auswahl beeinflusst die Katalogsuche nicht.

## Doppelte Fahrzeuge
Im MVP lassen sich bestehende Fahrzeugdatensätze weder manuell noch automatisch zusammenführen. Bei der Erfassung können Nutzer ein vorgeschlagenes Fahrzeug auswählen und dessen Historie ergänzen. Konflikte beim Wiederherstellen werden weiterhin im Papierkorb gelöst.

## Fahrzeugidentifikationsnummer (FIN)
Bei einer bereits im eigenen Konto gespeicherten FIN zeigt CarTrack das vorhandene Fahrzeug an und bietet an, eine Fahrt oder Besitzperiode hinzuzufügen. Der Benutzer bestätigt die Zuordnung. CarTrack legt kein zweites Fahrzeug mit derselben FIN an und führt keine Datensätze automatisch zusammen.

## Besitztypen und Garage
Die Garage umfasst auch Fahrzeuge, die dauerhaft zur Verfügung stehen, etwa persönlich zugewiesene Firmenwagen. Pro Besitzzeitraum ist eine der folgenden Angaben optional: Eigentum, Finanzierung, Leasing, Auto-Abo, Firmenwagen, Langzeitmiete, Familienfahrzeug, Dauerleihgabe oder Sonstige. Bei „Sonstige“ ist eine eigene Beschreibung möglich. Finanzierung und Leasing beschreiben ausschließlich den Besitztyp.

Der Besitzbeginn darf unbekannt sein. Die Garage unterscheidet „Aktuell“, „Beendet“ mit bekanntem Enddatum und „Beendet, Datum unbekannt“. Auch ohne bekannte Daten erscheint ein abgegebenes Fahrzeug bei den ehemaligen Fahrzeugen.

Für ein Fahrzeug darf nur ein Besitzzeitraum aktuell sein. Nach einer Abgabe ist ein erneuter Erwerb möglich. Ein Wechsel des Besitztyps beginnt einen neuen Zeitraum am selben Fahrzeug. Fallen Ende und Beginn auf denselben Tag, muss der Nutzer den Wechsel bestätigen. Die Garage zeigt dann den neuen Besitztyp. Frühere Zeiträume bleiben in der Historie erhalten. Die Garage zeigt alle aktuell zugeordneten Fahrzeuge auch ohne Typangabe und lässt sich nach Besitztyp filtern.

## Kilometerstandshistorie
Pro Besitzzeitraum können Nutzer die Kilometerstände bei Übernahme und Abgabe sowie beliebig viele Zwischenstände manuell erfassen und später ergänzen. Alle Angaben sind freiwillig. Die Fahrzeugansicht zeigt den Verlauf, den jeweils letzten bekannten Stand und die ermittelbare Laufleistung im Besitzzeitraum. Unplausible Werte lösen eine Warnung aus.

## Fahrereignisse und Kilometerstände
Ohne Enddatum wird ein einzelnes Fahrereignis erfasst. Mit Enddatum zeigt die Historie den zusammenhängenden Nutzungszeitraum einschließlich des Endtags als genau ein Ereignis. CarTrack erzeugt keine Tagesfahrten. Weitere Fahrereignisse mit demselben Fahrzeug sind möglich. Ereignisse mit unterschiedlichen Fahrzeugen dürfen sich zeitlich überschneiden. Zeitlich überlappende Fahrereignisse desselben Fahrzeugs erzeugen eine Warnung und erfordern vor dem Speichern eine bewusste Bestätigung.

Bei ein- und mehrtägigen Fahrereignissen sind Start- und Endkilometerstand unabhängig voneinander optional. Aus beiden plausiblen Ständen berechnet CarTrack die gefahrene Strecke. Alternativ lässt sich die Strecke allein in Kilometern eingeben. Eine vorhandene manuelle Strecke wird erst nach Bestätigung durch plausible Tachostände ersetzt; nach späteren Korrekturen wird sie nicht automatisch reaktiviert. Fehlende Tachostände bleiben leer. Alle Angaben lassen sich nachtragen und korrigieren. Die Historie zeigt die bekannte Strecke an.

Negative Eingaben sind unzulässig. Liegt der Endstand unter dem Startstand, warnt CarTrack vor einer möglichen Abweichung, etwa nach einem Tachowechsel. Beide Stände lassen sich speichern. Bei rückläufigen Ständen oder fehlenden Berechnungsgrundlagen kann eine manuelle Distanz angegeben werden.

## Nutzungsarten
Pro Fahrereignis kann der Nutzer eine Nutzungsart auswählen und die Historie danach filtern. Zur Auswahl stehen eigenes Fahrzeug, Mietwagen, Carsharing, Firmenwagen, Poolfahrzeug, privat geliehen, Probefahrt, Werkstattersatzwagen, Fahrschule, Veranstaltung und Sonstige. Bei „Sonstige“ ist eine eigene Beschreibung möglich.

Liegt die Fahrt innerhalb eines Besitzzeitraums, schlägt CarTrack „Eigenes Fahrzeug“ vor. Die Auswahl lässt sich ändern oder leer lassen. Ein Besitzzeitraum erfordert keine einzelnen Fahrereignisse.

## Historische Datumsangaben
Für Fahrereignisse, Besitz- und Kennzeichenzeiträume sowie die Erstzulassung genügt ein Jahr, ein Monat mit Jahr oder ein vollständiges Datum. Beginn und Ende können unterschiedlich genau sein. Die Historie ordnet datierbare Einträge chronologisch ein und zeigt nur bekannte Datumsbestandteile. Vollständig undatierte Fahrten und Besitzzeiträume erscheinen in einem eigenen Bereich. Nutzer können Daten später ergänzen oder präzisieren. Das Erstellungsdatum dient nie als Ersatz.

Bei Kennzeichen, Besitz und mehrtägigen Fahrten zählt der Endtag mit. Eine Fahrt vom 14. bis 15. Juni umfasst beide Tage.

## Zukünftige Angaben
Fahrereignisse, Besitzbeginn, Beginn einer Kennzeichenzuordnung, Erstzulassung und Baujahr dürfen nicht in der Zukunft liegen. Ein zukünftiges Modelljahr ist zulässig. Die Planung von Fahrten oder Anschaffungen gehört nicht zum MVP.

Für „heute“, Stichtage und Jahresgrenzen gilt die konfigurierbare Anwendungszeitzone (Standard `Europe/Berlin`). Ungenaue Angaben sind nur dann zukünftig, wenn ihr frühestmöglicher Tag in der Zukunft liegt. Technische Zeitpunkte bleiben UTC. Bei gleich datierten Einträgen ist die Anzeigereihenfolge stabil, ohne daraus eine fachliche Reihenfolge abzuleiten.

Für laufende Besitzzeiträume und Kennzeichenzuordnungen lässt sich ein künftiges Ende eingeben, ändern oder entfernen. Der Status wechselt automatisch nach Ablauf des angegebenen Tages, Monats oder Jahres. Endet damit der letzte aktive Besitzzeitraum, wechselt das Fahrzeug zu den ehemaligen Fahrzeugen. Das Ende einer Kennzeichenzuordnung allein ändert den Besitzstatus nicht.

## Kennzeichenzuordnungen
Ein Fahrzeug kann mehrere Kennzeichen gleichzeitig führen. Nutzer können eines der aktiven Kennzeichen als Hauptkennzeichen wählen, die Auswahl ändern oder aufheben. Garage und Fahrzeuglisten zeigen das aktive Hauptkennzeichen bevorzugt an. Alle Kennzeichen bleiben durchsuchbar.

Für eigene Fahrzeuge ist „Bestätigt“ vorausgewählt, für andere „Beobachtet“. Nutzer können die Auswahl ändern. Bei bestätigten Zuordnungen geben sie den Beginn und optional das Ende an. Eine Beobachtung dokumentiert das Kennzeichen bei einer konkreten Fahrt und sperrt keine Zeiträume.

Die Suche zeigt zum gewählten Datum bestätigte Zuordnungen, frühere Zuordnungen und mögliche Treffer aus Beobachtungen getrennt. Nutzer entscheiden selbst, ob sie ein bekanntes Fahrzeug auswählen. Sie können eine Beobachtung später mit Angaben zur Gültigkeit bestätigen.

## Optionale Antriebsangaben
Alle vier Kategorien dürfen leer bleiben. Bei „Sonstige“ kann pro Kategorie eine eigene Bezeichnung ergänzt werden.

| Kategorie | Auswahl |
|---|---|
| Motorisierung | Verbrennungsmotor, Elektroantrieb (BEV), Mild-Hybrid (MHEV), Vollhybrid (HEV), Plug-in-Hybrid (PHEV), Range Extender (REEV), Brennstoffzelle (FCEV), Sonstige |
| Energieträger (Mehrfachauswahl) | Benzin, Diesel, Strom, Autogas (LPG), Erdgas (CNG), Wasserstoff, Ethanol, Sonstige |
| Angetriebene Räder | Frontantrieb (FWD), Heckantrieb (RWD), Allradantrieb (AWD), zuschaltbarer Allradantrieb (4WD), Sonstige |
| Getriebe | Schaltgetriebe, Automatik, Doppelkupplungsgetriebe, automatisiertes Schaltgetriebe, stufenloses Getriebe (CVT), Einganggetriebe, Sonstige |

## Maßeinheiten
Im MVP gelten [metrische Einheiten](DATA-MODEL.md#metrische-einheiten). Leistung lässt sich in PS oder kW eingeben, Hubraum in Litern oder cm³. CarTrack zeigt für beide Angaben jeweils beide Einheiten an. Abmessungen erscheinen in Millimetern oder Metern. Die gewählte Sprache bestimmt die Zahlenformatierung. Imperiale Einheiten sind im MVP nicht vorgesehen.

## Jahresangaben und Erstzulassung
Das Baujahr bezeichnet das Herstellungsjahr. Das Modelljahr des Herstellers kann manuell angegeben oder aus dem Katalog gewählt werden. Für die Erstzulassung genügt je nach Kenntnis das Jahr, Monat und Jahr oder ein vollständiges Datum. Alle drei Angaben können leer bleiben. Bei ungewöhnlichen Kombinationen wie einer Erstzulassung vor dem Baujahr zeigt CarTrack eine Warnung und erlaubt das Speichern.

## Generationen und Facelifts
Bei der Erfassung können Nutzer nach der Modellwahl optional eine Generation und einen Facelift-Stand auswählen. Verfügbare Baureihencodes und belegte Produktionszeiträume helfen bei der Auswahl. Ein angegebenes Baujahr grenzt die Vorschläge ein. Fehlende Angaben lassen sich am eigenen Fahrzeug manuell ergänzen.

## Fahrzeugtypen
Der Katalog enthält alle verfügbaren Fahrzeugtypen. Jeder Benutzer kann in seinen Einstellungen einzelne Typen für die Katalogsuche aktivieren oder deaktivieren. Ohne persönliche Auswahl gelten folgende Standardwerte für die sieben MeterApp-Typen.

- Aktiv sind `Passenger Car`, `Multipurpose Passenger Vehicle (MPV)`, `Truck` und `Motorcycle`.
- Deaktiviert sind `Bus`, `Auto Rickshaw` und `Other Vehicle`.

Weitere oder später hinzugekommene Typen sind zunächst deaktiviert. Individuell geänderte Einstellungen bleiben nach Katalogupdates erhalten.

## Persönliche Statistiken im MVP
Die Statistikseite zeigt Kennzahlen auf Übersichtskarten und in interaktiven Diagrammen. Nutzer können nach Zeitraum, Hersteller, Fahrzeugtyp und Nutzungsart filtern sowie eigene und fremde Fahrzeuge getrennt betrachten. Alle Auswertungen beziehen sich ausschließlich auf das angemeldete Benutzerkonto.

| Bereich | Auswertungen |
|---|---|
| Fahrzeuge | Anzahl unterschiedlicher gefahrener Fahrzeuge, Hersteller und Modelle sowie aktuell und ehemals besessener Fahrzeuge |
| Verteilungen | Hersteller, Fahrzeugtypen, Motorisierungen, Energieträger und Getriebe |
| Technische Rekorde | Leistungsstärkstes Fahrzeug, höchste technisch angegebene Höchstgeschwindigkeit, ältestes und neuestes Fahrzeug |
| Nutzung und Besitz | Längster Besitzzeitraum, Fahrzeug mit der höchsten dokumentierten Fahrleistung und Fahrzeug mit den meisten Fahrereignissen |
| Zeitverlauf | Fahrzeuge, Fahrereignisse und gefahrene Kilometer je Jahr, durchschnittliche Besitzdauer und Entwicklung der persönlichen Fahrzeughistorie |

Fehlende Angaben schließen einen Eintrag nur von der jeweils betroffenen Berechnung aus. Bereits durch Kilometerstände erfasste Strecken dürfen durch einzelne Fahrereignisse nicht doppelt zählen.

### Jahresfahrleistung
Bei jahresübergreifenden Messintervallen verteilt CarTrack die gefahrenen Kilometer zeitanteilig. Karten und Diagramme kennzeichnen geschätzte Jahreswerte mit `≈`, auch wenn ein Jahreswert zusätzlich exakte Anteile enthält. Belegte Werte bleiben ohne Kennzeichnung. Die Statistik rechnet über den letzten bekannten Kilometerstand hinaus keine Strecke hoch. Undatierte Fahrten mit bekannter Strecke zählen nur zur Gesamtstatistik. Die Regeln gegen Doppelzählungen gelten weiterhin.

Bei ungenau datierten Kilometerständen verwendet die Statistik die Monats- oder Jahresmitte als rechnerischen Bezugspunkt. Davon abhängige Ergebnisse tragen das Zeichen `≈`. Bei widersprüchlichen Werten oder unklarer Reihenfolge entfällt die Schätzung für den betroffenen Abschnitt. Die Fahrzeughistorie zeigt die ursprüngliche Datumsgenauigkeit und auch Ablesungen ohne Datum.

## Persönlicher Papierkorb
Vor dem Löschen eines Fahrzeugs zeigt CarTrack die Anzahl der betroffenen Einträge. Das Fahrzeug gelangt mit seiner zugehörigen Historie in den Papierkorb. Ein Verkauf beendet lediglich den Besitzzeitraum.

Einzeln gelöschte Fahrereignisse und Kennzeichenzuordnungen betreffen nur den jeweiligen Eintrag. Ein Löschvorgang ordnet die zu diesem Zeitpunkt aktiven Kindobjekte dem gelöschten Fahrzeug zu. Zuvor einzeln gelöschte Einträge behalten ihre ursprüngliche Frist. Solange das Fahrzeug gelöscht ist, verweist ihre Wiederherstellung auf das Fahrzeug. Ein gelöschter Besitzzeitraum umfasst auch seine Kilometerstände. Gelöschte Daten erscheinen weder in Garage und Historie noch in Suche und Statistiken.

Nur der jeweilige Benutzer darf seinen Papierkorb einsehen, Einträge wiederherstellen oder nach ausdrücklicher Bestätigung endgültig löschen. Vor der Wiederherstellung prüft CarTrack die aktuellen Konfliktregeln. Das Backend entfernt Einträge nach der konfigurierbaren Aufbewahrungsfrist von standardmäßig 30 Tagen automatisch. Der gemeinsame Katalog bleibt unverändert.

### Wiederherstellung
Einträge im Papierkorb blockieren keine neuen Fahrzeuge oder Zuordnungen. Ohne Konflikte lässt sich ein Eintrag direkt wiederherstellen. Mit einem Fahrzeug werden nur die gemeinsam gelöschten Kindobjekte wiederhergestellt. Andernfalls zeigt der Dialog die doppelte FIN oder die betroffenen Kennzeichen- und Besitzzeiträume. Nutzer können die wiederherzustellenden Angaben dort korrigieren. CarTrack überschreibt keine bestehenden Daten und führt keine Fahrzeuge automatisch zusammen.

## Gestaltung
CarTrack verwendet Anthrazit, Weiß und kräftiges Blau mit dezenten Anleihen an das Automobildesign. Die Oberfläche folgt standardmäßig dem hellen oder dunklen Systemdesign. Jeder Benutzer kann dauerhaft „Hell“, „Dunkel“ oder „System“ wählen.

Auf Desktop, Tablet und Smartphone stehen Fahrzeugbilder im Vordergrund. Abgerundete Karten mit dezenten Schatten zeigen Modellbezeichnung und Kennzeichen, soweit vorhanden. Farbe und Text kennzeichnen aktuelle und ehemalige Fahrzeuge. Die Historie zeigt eine vertikale Zeitleiste, die Statistikseite kombiniert Kennzahlenkarten und Diagramme. Übergänge bleiben dezent.

## Navigation
Das Dashboard zeigt Kennzahlen, letzte Aktivitäten und die Schnellerfassung. Die Garage gliedert eigene Fahrzeuge nach aktuellem und früherem Besitz. „Fahrzeuge“ umfasst alle erfassten Fahrzeuge. Die Historie zeigt Fahrereignisse und Besitzzeiträume chronologisch. Weitere Ziele sind Statistiken, Papierkorb und Einstellungen. Nur Administratoren sehen „Administration“.

Auf dem Desktop stehen die Ziele in einer einklappbaren linken Seitenleiste. Die Kopfzeile enthält die globale Suche, einen hervorgehobenen Button „Fahrt erfassen“ und rechts das Benutzerprofil.

Auf dem Smartphone bietet die untere Navigationsleiste Dashboard, Garage, Schnellerfassung, Historie und Menü. Das Menü erschließt die übrigen Ziele. Formulare sind für Touchbedienung ausgelegt.

## MVP-Abnahme
- Nach Abmeldung und Anmeldung mit einem anderen Konto im selben Browser bleiben persönliche Fahrzeugdaten des ersten Kontos unsichtbar, auch bei verspäteten API-Antworten oder Zurücknavigation.
- In der Einstellung „System“ folgt die Oberfläche einem Wechsel des Systemdesigns. Eine manuelle Auswahl bleibt nach erneuter Anmeldung erhalten und beeinflusst keine anderen Konten.
- Auf Desktop, Tablet und Smartphone beide Designs auf lesbare Kontraste prüfen. Navigation, Formulare und Dialoge sind per Tastatur mit sichtbarem Fokus bedienbar. Der Besitzstatus bleibt ohne Farbinformation verständlich.
- Die Schnellerfassung ist auf dem Desktop über „Fahrt erfassen“ und auf dem Smartphone direkt über die untere Leiste erreichbar. Das Ein- und Ausklappen der Seitenleiste erhält die aktuelle Ansicht. In beiden Layouts sehen nur Administratoren den Administrationsbereich.
- Nach Auswahl und erfolgreicher Speicherung eines Wikimedia-Bildes die Galerie bei unerreichbarem Bilddienst neu laden. Bild und Quellenangaben bleiben sichtbar. Nicht ausgewählte Vorschläge sind nicht dauerhaft gespeichert.
- Wählen zwei Benutzer dasselbe öffentliche Bild, bleiben ihre Zuordnungen privat. Das Entfernen einer Zuordnung lässt die andere intakt.
- Alle vier Uploadformate mit Hoch- und Querformat testen. Ein per EXIF gedrehtes Bild erscheint in Galerie und Vorschau korrekt ausgerichtet. Beide Varianten sind frei von EXIF-Daten. Ein Bild mit 320 × 240 Pixeln behält in beiden Varianten seine Größe.
- Bei Standardgrenzen sind 20 MB und das 20. Bild zulässig. Größere Dateien und ein 21. Bild werden abgewiesen. Geänderte Limits ebenfalls prüfen.
- Mehrere eigene Fotos hochladen, in der Galerie anzeigen und das Hauptbild wechseln. Auch mit direkter Bild-URL haben andere Konten einschließlich Administratoren keinen Zugriff auf private Fotos.
- Eine Suche allein fügt kein Modellbild hinzu. Nach Auswahl sind Herkunft und Lizenz sichtbar. Bei Ausfall der Bildersuche bleiben eigene Bilder, Fahrzeugerfassung und Historie verfügbar.
- Nach dem Löschen eines Fahrzeugs lassen sich dessen FIN und Kennzeichen erneut verwenden. Bei einem Wiederherstellungsversuch mit beiden Konflikten genügt die Korrektur der FIN allein nicht. Bei Abbruch bleibt die gesamte gelöschte Historie unverändert im Papierkorb. Erst nach Lösung aller Konflikte wird sie mit dem Fahrzeug wiederhergestellt.
- Ein zwischen Prüfung im Dialog und Speichern entstandener Konflikt verhindert auch bei parallelen Anfragen eine teilweise Wiederherstellung.
- Nach dem Löschen und konfliktfreien Wiederherstellen eines Besitzzeitraums sind seine Kilometerstände wieder sichtbar. Separat gespeicherte Fahrereignisse bleiben durchgehend erhalten.
- Eine Fahrt an Tag 1 löschen, das Fahrzeug an Tag 11 löschen und an Tag 15 wiederherstellen. Nur die gemeinsam gelöschten Einträge werden zurückgeholt. Die separat gelöschte Fahrt bleibt bis zum Ende ihrer ursprünglichen Aufbewahrungsfrist wiederherstellbar.
- Auch über direkte API-Aufrufe können andere Benutzer einschließlich Administratoren fremde Papierkorbeinträge weder einsehen noch wiederherstellen oder löschen.
- Mit kontrollierter Uhr die automatische Bereinigung nach 30 Tagen und bei geänderter Frist prüfen. Vor Fristablauf erfordert die endgültige Löschung eine ausdrückliche Bestätigung.
- Für Ablesungen aus Juni 2022 und 2023 verwendet die Statistik die Mitte des Juni 2022 und die Mitte des Jahres 2023. Die Historie zeigt weiterhin „Juni 2022“ und „2023“. Bei zwei Ablesungen mit der alleinigen Angabe „2023“ ergibt sich keine zeitliche Reihenfolge für eine Interpolation.
- Bei 20.000 km am 01.01.2022 und 50.000 km am 01.01.2024 zeigt die Statistik für 2022 und 2023 jeweils ≈ 15.000 km. Die belegte Gesamtdistanz beträgt 30.000 km ohne Schätzzeichen. Für 2024 ergibt sich daraus keine Hochrechnung.
- Zwei Fahrereignisse mit demselben Fahrzeug zählen als zwei Ereignisse und ein gefahrenes Fahrzeug. Fehlende Leistungsdaten ändern die Fahrzeuganzahl nicht.
- Karten und Diagramme berücksichtigen dieselben Filter. Auch bei direkten API-Aufrufen durch Administratoren beeinflussen fremde Konten weder Summen noch Rekorde.
- Eine Fahrt von 100 km innerhalb einer bereits vollständig erfassten Besitzlaufleistung von 1.000 km erhöht die Gesamtstrecke nicht auf 1.100 km.
- Bei Übernahme mit 35.000 km und einem aktuellen Stand von 82.500 km beträgt die bisherige Laufleistung 47.500 km. Nach Abgabe mit 120.000 km sind es 85.000 km. Ein nachgetragener Zwischenstand von 52.300 km ergänzt den Verlauf. Eine separat erfasste Fahrt von 100 km ändert die Laufleistung nicht.
- Eine eintägige Fahrt mit manuell eingetragenen 80 km zeigt nach erneutem Öffnen 80 km und zwei leere Tachostände. Ein einzelner Tachostand ohne Streckenangabe ergibt keine Distanz. Zwei identische Stände ergeben 0 km.
- Negative Eingaben werden abgewiesen. Bei niedrigerem Endstand erscheint eine Warnung und die Historie zeigt keine negative Distanz.
- Eine manuelle Strecke durch plausible Tachostände ersetzen und die Änderung bestätigen. Bei späterer Entfernung eines Stands bleibt die Strecke unbekannt, bis eine neue manuelle Strecke eingegeben wird. Überschneidende Fahrten desselben Fahrzeugs erfordern eine bewusste Bestätigung.
- Eine Mietwagennutzung vom 1. bis 14. August erscheint als ein Ereignis. Nach erneutem Öffnen zeigt es den Startstand von 12.400 km und den Endstand von 13.050 km. Die Historie zeigt 650 km an. Eine Korrektur des Endstands auf 13.100 km aktualisiert die Strecke auf 700 km. Eine Fahrt mit einem anderen Fahrzeug am 5. August lässt sich separat speichern.
- Bei geplantem Ende „Juni 2028“ bleiben Besitz oder Kennzeichenzuordnung bis einschließlich 30. Juni aktiv und gelten ab 1. Juli als beendet. Bei „2028“ erfolgt der Wechsel am 1. Januar 2029. Die Anzeige bleibt jeweils „Juni 2028“ bzw. „2028“.
- Ein laufender Besitz mit Enddatum 15. Juni bleibt am 15. Juni aktuell und erscheint ab dem 16. Juni ohne manuelle Änderung als beendet. Wird das geplante Ende vorher entfernt, bleibt der Besitz aktuell.
- Eine Fahrt mit morgigem Datum wird abgelehnt. Ein Fahrzeug mit dem nächsten Modelljahr lässt sich erfassen, ein Baujahr im nächsten Jahr wird abgelehnt.
- Ein Fahrzeug mit unbekanntem Besitzbeginn und unbekanntem Abgabedatum erscheint bei beendetem Besitz ausschließlich in der früheren Garage, sofern kein weiterer Besitzzeitraum besteht. Ein aktueller Besitz ohne bekannte Daten erscheint in der aktuellen Garage.
- Eine undatierte Fahrt mit Kennzeichen bleibt samt Beobachtung ohne zeitliche Zuordnung. Nach Eintragen des Fahrtdatums erscheint die Fahrt chronologisch und die Beobachtung übernimmt das Datum.
- Endet Leasing am 15. Juni und beginnt Eigentum am 15. Juni, ist der Wechsel nur nach Bestätigung möglich. Beginnt das Eigentum bereits am 14. Juni, wird die Überschneidung abgelehnt. Ist das Leasingende nur mit „Juni“ desselben Jahres angegeben, genügt bei möglicher Überschneidung eine Warnung.
- Auch bei unbekanntem Beginn darf für dasselbe Fahrzeug kein zweiter aktueller Zeitraum angelegt oder wiederhergestellt werden. Nach beendetem Besitz kann ein erneuter Erwerb am selben Fahrzeug erfasst werden.
- Nach einem Wechsel von Leasing zu Eigentum erscheint das Fahrzeug einmal in der aktuellen Garage. Der Filter „Eigentum“ findet es, der Filter „Leasing“ zeigt es bei den aktuellen Fahrzeugen nicht mehr. Die Historie zeigt beide Zeiträume mit ihrem jeweiligen Besitztyp.
- Für dasselbe Fahrzeug lassen sich eine Probefahrt und eine spätere Fahrt während des Besitzes speichern. Bei der zweiten Fahrt erscheint der Vorschlag „Eigenes Fahrzeug“. Der Filter „Probefahrt“ zeigt nur das erste Fahrereignis. Fahrten ohne Nutzungsart und „Sonstige“ mit oder ohne Beschreibung lassen sich speichern.
- Zwei unterschiedliche Kennzeichen desselben Landes lassen sich zeitgleich einem Fahrzeug zuordnen. Nach einem Wechsel des Hauptkennzeichens zeigen Garage und Fahrzeuglisten die neue Auswahl. Beide Kennzeichen bleiben mit unveränderten Zeiträumen auffindbar. Auch ohne Hauptkennzeichen lässt sich das Fahrzeug speichern.
- Endet die Kennzeichenzuordnung zu A am 15. Juni und beginnt die Zuordnung zu B am selben Tag, erfordert das Speichern eine ausdrückliche Bestätigung. Die Historie kennzeichnet den Wechsel. Die Suche zeigt am 14. Juni A, am 15. Juni beide Fahrzeuge als mögliche Treffer und am 16. Juni B, sofern die Zuordnungen die jeweiligen Nachbartage umfassen.
- Eine Fahrt aus 2018 und ein Besitzbeginn im Juni 2018 behalten nach erneutem Öffnen ihre Genauigkeit. Nach Präzisierung auf einen Tag aktualisiert sich die zeitliche Einordnung.
- Endet eine bestätigte Zuordnung im Juni 2018 und beginnt die nächste für ein anderes Fahrzeug am 15. Juni 2018, darf nach Warnung gespeichert werden. Eine Präzisierung des ersten Endes auf den 20. Juni wird abgelehnt, auf den 10. Juni ist sie zulässig.
- Bei einer zweiten Fahrt mit demselben beobachteten Kennzeichen schlägt CarTrack das bekannte Fahrzeug vor. Nach Auswahl bleiben beide Beobachtungen einzeln sichtbar. Für einen Tag dazwischen zeigt die Suche keine daraus abgeleitete bestätigte Zuordnung.
- Eine Beobachtung verhindert keine bestätigte Zuordnung zu einem anderen Fahrzeug. Beim nachträglichen Bestätigen prüft CarTrack den angegebenen Zeitraum auf Konflikte mit bestehenden bestätigten Zuordnungen.
- Dieselbe Zeichenfolge lässt sich für zwei Länder getrennt speichern und suchen. Nach einem Wechsel der persönlichen Ländervorgabe bleiben Land und Originalschreibweise bestehender Kennzeichen erhalten. Auch historische Formate sind erfassbar.
- Unterschiede in Großschreibung und Leerzeichen erzeugen keine FIN-Duplikate. Bei paralleler Anlage im selben Konto wird höchstens ein Fahrzeug mit dieser FIN gespeichert. Ein anderes Konto kann sie unabhängig und ohne Hinweis auf fremde Daten verwenden.
- Moderne FINs mit falscher Länge oder unzulässigen Zeichen werden abgelehnt. Abweichende historische Nummern lassen sich nach Warnung und bewusster Bestätigung speichern. Mehrere Fahrzeuge ohne FIN bleiben möglich.
- Ein Plug-in-Hybrid lässt sich mit Benzin und Strom ohne Angaben zu Getriebe oder angetriebenen Rädern speichern. Beim erneuten Öffnen bleiben beide Energieträger ausgewählt. Freitexte zu „Sonstige“ bleiben der jeweiligen Kategorie zugeordnet.
- 110 kW und 1.968 cm³ erscheinen auf Deutsch als „150 PS (110 kW) · 2,0 l (1.968 cm³)“. Beim Sprachwechsel und erneuten Speichern ohne Änderungen bleiben die ursprünglichen Werte erhalten. Die Eingabe von 1,968 l ergibt denselben Hubraum.
- Nach der Schnellerfassung lässt sich jedes optionale Profilfeld unabhängig ergänzen, ändern und wieder leeren. Nach erneutem Öffnen bleiben die übrigen Angaben unverändert. Mehrdeutige Katalogdaten führen zu keiner Vorbelegung.
- Nach Speichern und erneutem Öffnen bleiben beispielsweise `2023`, `03/2023` und `15.03.2023` als drei unterschiedliche Genauigkeiten der Erstzulassung erhalten. Leere Jahresangaben bleiben leer. Bei Baujahr 2022 und Erstzulassung 2021 erscheint eine Warnung, beide Werte lassen sich unverändert speichern.
- Ein Fahrzeug lässt sich allein mit Hersteller und Modell anlegen. Passen im Übergangsjahr mehrere Generationen oder Facelift-Stände, bleiben sie zur Auswahl und die Zuordnung bleibt bis zur Bestätigung offen. Manuelle Ergänzungen verändern den gemeinsamen Katalog nicht.
- Die Suche findet passende Modelle aus allen Ländern sowie Modelle ohne Marktzuordnung. Es gibt keinen Länderfilter. Ein Wechsel der Oberflächensprache verändert die Treffermenge nicht.
- Bei je einem passenden Katalogeintrag pro Typ liefert die Suche ohne persönliche Auswahl nur die vier aktiven Typen. Deaktiviert Benutzer A Motorräder, bleiben sie für Benutzer B mit Standardauswahl sichtbar. Bereits erfasste Fahrzeuge bleiben in Garage und Historie sichtbar. Die manuelle Erfassung ist unabhängig vom Filter möglich.
- Im lokalen Katalog findet `VoLkS goL` den Volkswagen Golf. Bei der Suche nach `Golf` steht das Modell Golf vor Golf Plus. Hersteller-, Modell- und Modelljahrfilter lassen sich kombinieren. Die Live-Suche wartet 300 ms nach der letzten Eingabe und zeigt die Ergebnisse seitenweise an.
- Die Oberfläche einschließlich Fehlermeldungen ist auf Deutsch und Englisch verfügbar. Ohne manuelle Auswahl gilt die Browsersprache, bei nicht unterstützten Sprachen Englisch. Die Auswahl in den Benutzereinstellungen hat Vorrang. Datums- und Zahlenformate folgen der gewählten Sprache.
- Nutzer A kann ein gefahrenes Modell heute und rückwirkend erfassen; unbekanntes Modell manuell erfassbar.
- A erfasst dasselbe Mietauto später als dasselbe konkrete Fahrzeug und sieht zwei Ereignisse.
- A kann ein Kennzeichen über Zeiträume nacheinander zwei Fahrzeugen zuordnen und anhand des Datums unterscheiden.
- A erfasst zwei gleichzeitig besessene Autos, beendet eine Besitzperiode und sieht Garage/Historie richtig.
- Nur Benutzer mit der Keycloak-Client-Rolle `user` für CarTrack erhalten Zugang zur Anwendung und ihren geschützten API-Endpunkten.
- Die erste berechtigte Anmeldung legt das lokale Konto automatisch an. Nach Rollenentzug wird eine erneute Anmeldung abgelehnt. Fahrzeugdaten und Einstellungen bleiben erhalten und stehen nach erneuter Freigabe derselben Identität wieder zur Verfügung.
- Auch Administratoren können über CarTrack weder auf fremde private Daten zugreifen noch deren Existenz anhand direkt eingegebener IDs feststellen.
- Alle zugelassenen Nutzer können den Katalog durchsuchen und den aktuellen Datenstand sehen. Nur mit beiden CarTrack-Rollen `user` und `admin` ist der Administrationsbereich zugänglich. Dort können Administratoren den Katalogimport starten und Importhistorie, Fehler, Systemstatus, Anwendungsversion und Git-Commit des Builds einsehen. Die Anzeigen enthalten keine personenbezogenen Daten oder Geheimnisse.
- Benutzer und Rollen werden in Keycloak verwaltet. Systemeinstellungen bleiben im MVP der Deployment-Konfiguration vorbehalten.
- Suche und Historie funktionieren bei ausgefallener Fahrzeugdaten-/Bildquelle, sobald lokale Daten verfügbar sind; manuelle Eingabe auch ohne ersten Import. Keycloak ist für neue Anmeldungen und fällige Berechtigungsprüfungen erforderlich. Kein Versprechen einer offlinefähigen Browser-PWA.
- Neuer Katalogstand aktualisiert Daten ohne Verlust persönlicher Einträge.

## Nachrangig / nicht automatisch Teil des MVP
Persönlicher Datenexport und Kontolöschung sind für das MVP zurückgestellt. Einzelne Fahrzeuge und Historieneinträge lassen sich weiterhin über den persönlichen Papierkorb löschen. Die Sicherung und Wiederherstellung der PostgreSQL-Datenbank bleibt davon unberührt.

Import persönlicher Daten, FIN-Decoder, PWA und weitere Datenanbieter: Vorschläge, Umfang vor Implementierung klären. FIN lokal speichern gehört zum MVP; automatische FIN-Decodierung nicht. Keine globale Fahrzeugdatenbank aus privaten FINs oder Kennzeichen aufbauen.

Nach der MVP-Freigabe wurden der profilbezogene Fahrzeugexport und -import, die zusätzliche technische Katalogquelle EEA und die Installation als Online-Web-App auf dem iPhone-Homescreen bestätigt. Die [Erweiterungsspezifikation](POST-MVP.md) enthält ihren begrenzten Umfang und die Abnahmekriterien. Ein vollständiger persönlicher Datenexport einschließlich Historie und eine Offline-Web-App bleiben zurückgestellt.
