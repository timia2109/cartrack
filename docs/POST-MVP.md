# Erweiterungen nach Version 1.0

Am 21.12.2026 fachlich vom Betreiber bestätigt. Die folgenden Funktionen sind geplant und gehören noch nicht zum veröffentlichten MVP. Die bisherigen Spezifikationen beschreiben den Stand von Version 1.0. Für die neuen Funktionen gelten die nachstehenden Änderungen an Zugriffs- und Besitzregeln. Der verbindliche Architekturrahmen und die übrigen fachlichen Regeln gelten weiterhin.

## Kennzeichen auf dem Dashboard

- Das Dashboard zeigt bei aktuellen Fahrzeugen das heute gültige Kennzeichen. Bei mehreren gültigen Kennzeichen wird das Hauptkennzeichen bevorzugt.
- Bei historischen Fahrereignissen zeigt das Dashboard das zum Ereigniszeitpunkt bekannte Kennzeichen. Eine dokumentierte Beobachtung oder zeitlich belegte Zuordnung dient als Grundlage. Fehlende oder mehrdeutige Zuordnungen bleiben als solche erkennbar.
- Historische Datumsgenauigkeit, Gültigkeitsgrenzen und ursprüngliche Kennzeichenschreibweise entsprechen den bestehenden Regeln.

## Persönliche API-Schlüssel

Jeder Benutzer kann im Benutzerprofil mehrere benannte API-Schlüssel anlegen und einzeln widerrufen. Das Ablaufdatum ist optional. Der geheime Schlüsselwert wird ausschließlich bei Erstellung angezeigt. CarTrack speichert einen Prüfwert und die für die Verwaltung erforderlichen Metadaten.

Ein Schlüssel gewährt vollständigen Zugriff auf die persönlichen API-Funktionen des zugehörigen lokalen Kontos einschließlich der entsprechend freigegebenen Fahrzeuge. Dazu gehören die üblichen Lese- und Schreiboperationen, das Löschen, die Fahrzeugfreigabe sowie der Import und Export. Technische Administratorfunktionen bleiben auch für Schlüssel eines Administratorkontos gesperrt. Die Schlüsselverwaltung selbst erfordert eine reguläre Browser-Anmeldung. Nur der zugehörige Benutzer darf seine Schlüssel verwalten oder widerrufen.

CarTrack erstellt, prüft und widerruft die Schlüssel unabhängig von Keycloak. Die normale Browser-Anmeldung mit Keycloak und die bestehende Sitzungsprüfung bleiben Bestandteil der Anwendung. Ein API-Schlüssel funktioniert ohne Browser-Sitzung und bleibt bei einer Abmeldung oder einem Rollen- beziehungsweise Kontoentzug in Keycloak gültig, solange er selbst gültig ist. Administratoren können die Schlüssel anderer Benutzer nicht widerrufen. Diese Konsequenz der unabhängigen Schlüsselverwaltung ist ausdrücklich Bestandteil der Nutzerentscheidung.

### Kilometerstand per API

Der aktuelle Kilometerstand in Kilometern lässt sich einfach anhand des Fahrzeugs abrufen und aktualisieren. Jede neue Aktualisierung legt einen historischen Messwert an. Vorherige Messwerte bleiben erhalten. Bei gemeinsamem Besitz arbeiten alle Besitzer mit derselben Messwertreihe. Fehlende Werte und unklare zeitliche Reihenfolgen werden nach den bestehenden fachlichen Regeln behandelt. Die persönliche Fahrstrecke wird weiterhin getrennt von der Fahrzeuglaufleistung ermittelt.

## Öffentliche API-Dokumentation mit OpenAPI und Scalar

CarTrack stellt eine versionierte, maschinenlesbare OpenAPI-Spezifikation und eine interaktive API-Referenz mit Scalar bereit. Beide sind auch in der Produktionsumgebung öffentlich ohne Anmeldung verfügbar. Die Referenz dokumentiert die vorhandenen und neuen API-Funktionen mit Anfragen, Antworten, Fehlern, Berechtigungsanforderungen und relevanten HTTP-Headern. Die tatsächlichen API-Aufrufe erfordern weiterhin die für den jeweiligen Endpunkt vorgesehene Authentifizierung und Autorisierung.

Benutzer können persönliche API-Funktionen direkt in Scalar mit ihren CarTrack-API-Schlüsseln ausprobieren. Die Dokumentation zeigt keine realen persönlichen Daten oder Zugangsdaten. Die eingegebenen Schlüssel werden nicht dauerhaft im Browser gespeichert. Die API-Referenz wird einschließlich ihrer Assets vom bestehenden CarTrack-Host bereitgestellt und benötigt keinen externen Scalar-Dienst. Links und Nutzungshinweise werden in der README dokumentiert.

## Export und Import eines Fahrzeugprofils

Die Fahrzeugdetailansicht bietet einen Export des Profils einschließlich technischer und allgemeiner Fahrzeugdaten und Bilder an. FIN und Kennzeichen lassen sich jeweils über eine eigene Auswahl hinzufügen. Persönliche Notizen, Spitznamen, Fahrten, Besitzzeiträume und Kilometerstandshistorie sind nicht Teil des Exports. Jeder Mitbesitzer kann das gemeinsame Profil exportieren.

Die Datei kann auch auf einer anderen CarTrack-Installation importiert werden. Der Import legt ausschließlich ein neues Fahrzeug an. Er übernimmt weder bestehende Benutzerzuordnungen noch Besitzzeiträume. Bei einem Konflikt, etwa einer bereits vorhandenen FIN, bricht der Import ab. Bei einem Fehler darf kein unvollständiges Fahrzeug zurückbleiben. Bilder und deren Quellen- und Lizenzangaben bleiben erhalten.

## Gemeinsamer Fahrzeugbesitz

Ein Fahrzeug kann mehreren Benutzern gleichzeitig gehören. Der Besitzer wählt einen bereits in CarTrack bekannten Benutzer über eine Suche nach Name oder Benutzername aus und sendet eine Einladung. Der Empfänger muss zustimmen. Bis dahin besitzt er keine laufenden Zugriffsrechte auf das Fahrzeug. Mit der Annahme erhält der Mitbesitzer einen eigenen aktuellen Besitzzeitraum nach den bestehenden Datumsregeln. Das Fahrzeug erscheint in seiner Garage.

Alle aktiven Mitbesitzer sind gleichberechtigt. Das Fahrzeugprofil, die technische Ausstattung, FIN, Kennzeichenzuordnungen, Galerie und Kilometerstände werden gemeinsam gepflegt. Das Fahrzeugdetail zeigt die gemeinsame Fahrhistorie einschließlich des jeweiligen Fahrers. Die persönliche Historie und Fahrstatistik berücksichtigen die eigenen Fahrten. Besitzzeiträume, Notizen und Spitzname bleiben je Benutzer individuell. Fahrzeugnotizen und Spitznamen anderer Benutzer sind privat.

Jeder Besitzer kann nur seinen eigenen Besitz beenden. Das Fahrzeug bleibt für die übrigen Mitbesitzer verfügbar. Der ehemalige Besitzer behält seine persönliche Historie und den Fahrzeugstand zum Zeitpunkt der Abgabe. Spätere Änderungen am gemeinsamen Fahrzeug sind ihm nicht mehr zugänglich. Nur wenn kein anderer Besitzer das Fahrzeug mehr gemeinsam nutzt, kann der verbleibende Besitzer es nach den regulären Löschregeln löschen. Historische Fahrzeugstände ehemaliger Besitzer werden dadurch nicht entfernt.

## Einzelne Fahrt mit einem anderen Benutzer teilen

Ein Benutzer kann einen anderen bekannten CarTrack-Benutzer als Fahrer eines Fahrereignisses vorschlagen. Der Empfänger erhält eine Anfrage mit den Fahrtdetails und kann sie annehmen oder ablehnen. Nach Annahme erscheint die Fahrt in seiner persönlichen Historie und zählt zu seiner Fahrstatistik. Der Fahrzeugbesitzer sieht sie im Fahrzeugdetail mit Zuordnung zum tatsächlichen Fahrer. Die Fahrt wird einmal gespeichert und dem Fahrer zugerechnet. Nach Annahme darf nur der Fahrer die Fahrt bearbeiten.

Der Fahrer erhält den Fahrzeugstand zum Zeitpunkt der Fahrt einschließlich der technischen Angaben, des damaligen Kennzeichens und ausgewählter Bilder. Er erhält dadurch keine laufende Fahrzeugfreigabe oder Einsicht in fremde Fahrten und spätere Änderungen des Profils. Bei rückwirkend erfassten Fahrten müssen die damals bekannten Angaben belegbar sein. Fehlende historische Profilwerte bleiben unbekannt.

Die Benutzersuche und der Bereich für offene Einladungen stehen für beide Freigabearten zur Verfügung. Benutzernamen dienen der Suche und die lokale unveränderliche Benutzer-ID der eigentlichen Zuordnung. Ohne angenommene Freigabe behält jeder Benutzer seine bisherige private Fahrzeughistorie. Administratorrechte allein gewähren keinen Zugriff auf Fahrzeugdaten anderer Benutzer.

## Zusätzliche technische Katalogdaten

MeterApp bleibt der Modellkatalog. Als erste zusätzliche offene Quelle für technische Varianten wird der [Pkw-CO₂-Datensatz der Europäischen Umweltagentur (EEA)](https://sdi.eea.europa.eu/catalogue/srv/api/records/5018ec17-2348-4c92-8761-6f2377bbd1c0?language=eng) vorgesehen. Er enthält Daten zu europäischen Neuzulassungen ab 2010 und wird unter CC BY 4.0 bereitgestellt. Relevante verfügbare Merkmale umfassen Motorleistung, Hubraum, Kraftstoffart sowie Typ, Variante und Version. Die tatsächlich importierbaren Felder werden anhand des Datenformats und der Feldbedeutung verifiziert.

Im Fahrzeugprofil können Benutzer nach Auswahl von Hersteller und Modell eine belegte technische Variante auswählen. Bekannte technische Angaben werden zur Übernahme angeboten. Bei Abweichungen zwischen gepflegten und vorgeschlagenen Werten entscheidet der Benutzer je Feld, welcher Wert übernommen wird. Unbekannte Angaben bleiben leer. Das Zulassungsjahr der EEA ersetzt weder das Modelljahr noch das Baujahr. Die Herkunft der verwendeten Daten und die zugehörigen Lizenzangaben bleiben nachvollziehbar. Aus Modellnamen werden keine Motorvarianten abgeleitet.

Die effiziente Beschaffung und der lokale Import der technischen Varianten sind eine Voraussetzung für die Integration. Die EEA-Rohdaten enthalten Millionen Zulassungsdatensätze pro Jahr. Ein vollständiger Import dieser Rohdaten ist nicht vorgesehen. Als Beschaffungsweg wird eine Abfrage mit serverseitiger Deduplizierung der technischen Varianten aus einem finalen versionierten Datensatz geprüft. Die konkrete Abfrage, Größe und Laufzeit des deduplizierten Ergebnisses konnten bei der Planung noch nicht verifiziert werden. Bei einem negativen Machbarkeitsergebnis ist die Anbieterentscheidung erneut mit dem Betreiber abzustimmen. Einzelheiten stehen in [CATALOG-SYNC.md](CATALOG-SYNC.md#geplante-technische-varianten-aus-eea-daten).

## CarTrack-Logo und App-Symbole

CarTrack erhält ein eigenständiges, modernes und minimalistisches Logo. Eine stilisierte Fahrzeugsilhouette mit Bezug zu Straße oder Fahrzeughistorie greift die bestehenden Blau- und Anthrazittöne der Oberfläche auf. Die Bildmarke ist auch bei kleinen Größen erkennbar, funktioniert in hellem und dunklem Design und kann gemeinsam mit dem Schriftzug CarTrack verwendet werden.

Die Bildmarke wird konsistent in der angemeldeten und unangemeldeten App-Oberfläche, als Browser-Favicon und als installierbares App-Symbol für den iPhone-Homescreen eingesetzt. Erforderliche Icon-Größen werden aus derselben Gestaltung abgeleitet. Die Gestaltung verwendet keine fremden Automarkenlogos.

## Installierbare Online-Web-App für iPhone

Unter der HTTPS-Adresse der jeweiligen CarTrack-Installation lässt sich die App über Safaris Funktion „Zum Home-Bildschirm“ mit eigenem Namen und Icon hinzufügen. Beim Start über dieses Icon erscheint CarTrack in einer eigenständigen App-Ansicht. Die vorhandene responsive Oberfläche, die Navigation, Formulare und Dialoge berücksichtigen die iOS-Sicherheitsbereiche für Statusleiste und Home-Indikator. Die normale Anmeldung, Abmeldung und sichere Behandlung persönlicher Browserdaten funktionieren auch in dieser Ansicht.

Die Web-App bleibt auf eine Verbindung zum CarTrack-Server angewiesen. Offline-Nutzung privater Fahrzeugdaten, Offline-Bearbeitung und spätere Synchronisation gehören nicht zu diesem Umfang. Die Installationsanleitung beschreibt den Weg über Safari und den Start vom Home-Bildschirm.

## Technischer Entwurf (Vorschlag)

Der folgende Entwurf konkretisiert eine mögliche Umsetzung. Die endgültigen Routen, Tabellen, Migrationen und Importparameter werden vor beziehungsweise während der jeweiligen Umsetzung anhand der Anforderungen geprüft.

- Gemeinsame Referenz auf das physische Fahrzeugprofil mit expliziten aktiven Mitgliedschaften. Besitzzeiträume, persönliche Notizen und persönliche Fahrten behalten die Benutzerzuordnung. Historische Fahrzeugstände werden bei Abgabe beziehungsweise einer bestätigten einzelnen Fahrt vor späteren Profiländerungen geschützt. Alle bestehenden Fahrzeuge und persönlichen Referenzen werden bei einem Upgrade ohne automatische Zusammenführungen oder Datenverlust migriert.
- Einladungen für Besitz und Fahrten verwenden eindeutige Benutzerzuordnungen und nachvollziehbare Zustände. Die Annahme erfolgt transaktional und ohne doppelte Einträge bei Wiederholungen. Die Zugriffsprüfung berücksichtigt die Rolle als aktiver Mitbesitzer, Fahrer, ehemaliger Besitzer oder Empfänger einer offenen Einladung.
- API-Schlüssel verwenden einen kryptografisch zufällig erzeugten geheimen Wert und den HTTP-Header `Authorization: Bearer`. Das Backend authentifiziert den lokalen Benutzer über den gespeicherten Prüfwert und prüft dessen fachliche Berechtigungen bei jeder Operation. Der bestehende CSRF-Schutz bleibt für Browser-Cookie-Anfragen aktiv. Schlüsselwerte gelangen weder in URLs noch in Logs oder Telemetrie.
- Eine fahrzeugbezogene Kilometerstands-API bietet eine Lese- und Schreiboperation. Das Speichern ergänzt eine datierte Ablesung. Das Wiederholen derselben Schreibanfrage und konkurrierende Änderungen müssen den Verlauf konsistent halten.
- Die OpenAPI-Generierung verwendet `Microsoft.AspNetCore.OpenApi` und die Referenz `Scalar.AspNetCore` im bestehenden ASP.NET-Core-Host, z. B. unter `/openapi/v1.json` und `/scalar`. Die Produktionskonfiguration registriert die Dokumentationsrouten ebenfalls ohne Anmeldepflicht. Die Spezifikation dokumentiert Bearer-Schlüssel und die bestehenden browsergebundenen Authentifizierungsanforderungen einschließlich CSRF-Schutz. Paketversionen, Lizenzen und die lokale Auslieferung der Assets vor Umsetzung verifizieren. Siehe die offiziellen [ASP.NET-Core-OpenAPI-Dokumente](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/aspnetcore-openapi?view=aspnetcore-10.0) und die [Scalar-Integration](https://scalar.com/products/api-references/integrations/aspnetcore/integration).
- Ein versioniertes ZIP-Archiv mit JSON-Manifest und Bilddateien enthält alle für das Fahrzeugprofil benötigten Informationen, einschließlich externer Katalogreferenzen, Ersatzangaben aus dem Profil und Bildattributionen. Der Import löst Referenzen lokal auf, prüft Dateiformat, Größen und fachliche Konflikte und legt das Fahrzeug atomar an. Interne IDs von Quellinstallationen werden nicht als vertrauenswürdige lokale Referenzen übernommen.
- Ein weiterer in den bestehenden Katalogimport eingebundener Quellenadapter übernimmt ausschließlich freigegebene technische Datenfelder mit verifizierter Bedeutung und Provenienz. Zulassungsdatensätze, finanzielle Angaben und personenbezogene Identifikatoren werden nicht in den Katalog übernommen. FIN und Kennzeichen konkreter privater Fahrzeuge werden weiterhin nicht an externe Dienste gesendet.
- Ein Web-App-Manifest mit `name`, `short_name`, `start_url`, `scope`, eigenständigem Anzeigemodus (`standalone`) und passenden Icons wird in den vorhandenen Bun-Produktionsbuild aufgenommen. Favicon und `apple-touch-icon` nutzen die eigene Bildmarke. Die responsive Oberfläche berücksichtigt `viewport-fit=cover` und CSS-Safe-Area-Abstände. Die bestehende geschützte Sitzung und der flüchtige Cache bleiben Grundlage der angemeldeten Nutzung. Siehe [WebKit-Dokumentation zu Home-Screen-Web-Apps](https://webkit.org/blog/13878/).

## Abnahmekriterien

- Dashboard-Einträge zeigen das aktuelle beziehungsweise historisch passende Kennzeichen. Ein Kennzeichenwechsel oder undatierter Eintrag führt zu keiner erfundenen historischen Zuordnung.
- API-Schlüssel lassen sich benennen, optional befristen und einzeln widerrufen. Ein Schlüssel funktioniert ohne Browser-Sitzung. Abgelaufene oder widerrufene Schlüssel werden abgelehnt. Die reguläre Browser-Sitzung und ihre Keycloak-Prüfung bleiben funktionsfähig. API-Schlüssel authentifizieren weiterhin unabhängig von Keycloak. Fremde Fahrzeuge, Administratorfunktionen und die Schlüsselverwaltung bleiben gesperrt.
- Ein automatisierter Kilometerstandsabruf liefert den letzten bestimmbaren Stand. Eine neue Messung ergänzt die Historie und ist für Mitbesitzer verfügbar. Wiederholungen und konkurrierende Änderungen führen zu konsistenten Daten.
- In einem Produktionsbuild lassen sich OpenAPI-JSON und Scalar ohne Anmeldung abrufen. Die Referenz lädt ihre Ressourcen lokal, dokumentiert die API-Berechtigungen und enthält keine Geheimnisse. Persönliche API-Aufrufe sind mit einem gültigen Schlüssel möglich. Unberechtigte Aufrufe, der Zugriff auf fremde Fahrzeuge sowie Administratorfunktionen mit einem persönlichen Schlüssel bleiben gesperrt.
- Ein Fahrzeugprofil lässt sich einschließlich Bildern und Quellenangaben in eine zweite Installation übertragen. FIN und Kennzeichen sind einzeln optional. Persönliche Notizen, Spitznamen und Historien gelangen nicht in die Datei. Ein Konflikt oder ungültiges Archiv hinterlässt kein teilweise importiertes Fahrzeug.
- Besitz- und Fahrteinladungen können angenommen und abgelehnt werden. Gemeinsame Fahrzeugänderungen sind für aktive Mitbesitzer sichtbar. Die persönlichen Notizen, Spitznamen, Besitzzeiträume und Statistiken bleiben benutzerbezogen. Das Fahrzeugdetail zeigt die Fahrten mit Fahrerzuordnung.
- Ein Mitbesitzer kann seinen Besitz beenden. Die anderen behalten den aktuellen Fahrzeugzugriff und der ehemalige Besitzer seinen eingefrorenen Fahrzeugstand. Das Löschen durch den letzten Besitzer entfernt keine historischen Fahrzeugstände anderer Benutzer.
- Bei einer bestätigten einzelnen Fahrt kann nur der Fahrer die Fahrt bearbeiten. Der Einladende sieht sie im Fahrzeugdetail. Der Fahrer erhält keine laufenden Rechte am ursprünglichen Fahrzeug. Fremde Benutzer können Freigaben, Bilder und Fahrten weder über direkte IDs noch über Suche, Statistiken oder API-Schlüssel abrufen.
- Nach erfolgreicher EEA-Machbarkeitsprüfung lassen sich belegte technische Varianten auswählen. Abweichende manuelle Werte werden einzeln zur Entscheidung angezeigt. Lokale Daten bleiben bei Ausfällen der Quelle verfügbar. Die manuelle Erfassung bleibt möglich.
- Das neue Logo erscheint konsistent in der Oberfläche, im Browser-Tab und als gut erkennbares Homescreen-Icon. Seine Darstellung funktioniert in hellem und dunklem Design.
- Eine Installation über Safari auf einem iPhone startet CarTrack mit eigenem Namen und Icon in einer eigenständigen Ansicht. Navigation, Statusleiste, Home-Indikator und Formulare einschließlich eingeblendeter Bildschirmtastatur bleiben bedienbar. Anmeldung, Abmeldung und Kontowechsel funktionieren auch dort. Bei Verbindungsverlust werden keine dauerhaft gespeicherten privaten Fahrzeugdaten offengelegt.
- Migration und Integrationstests mit PostgreSQL prüfen vorhandene Daten, neue Berechtigungen, Constraints, parallele Aktionen sowie Konflikte bei Löschung und Wiederherstellung. Bestehende MVP-Funktionen bleiben funktionsfähig. Die erweiterten UI-Abläufe werden auf Desktop und Smartphone geprüft.
