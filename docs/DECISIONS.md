# Entscheidungen und offene Fragen

Stand 17.12.2026. Nutzerentscheidungen verbindlich; Vorschläge erst nach Freigabe als entschieden markieren. Neue Antworten mit Datum und Begründung dokumentieren. Keine Wiederholung bereits entschiedener Fragen.

## Festgelegt durch Nutzer / Gespräch
- CarTrack dokumentiert gefahrene konkrete Autos und Besitzzeiträume, kein tägliches Fahrtenbuch eigener Autos.
- Wiederholte Fahrten mit demselben Auto ergänzen dessen Historie; Kennzeichen zeitlich zuordenbar, Wiedervergabe möglich; FIN/Technik optional.
- MeterApp Vehicle DB als Startquelle; regelmäßiger automatischer Background-Import in eigenes PostgreSQL-Schema, lokaler Delta-Sync. Bilder optional, Wikimedia-Verhalten selbst nachbauen möglich.
- ASP.NET Core, .NET-Projekte fachlich getrennt, EF Core, genau ein DbContext/eine DB. Modularer Monolith. Kein eigener Worker-Prozess; BackgroundService innerhalb des Backends.
- React (kein Next.js), Bun als Paketmanager/Bundler, Tailwind CSS und daisyUI. Produktions-SPA durch ASP.NET Core ausgeliefert. Ein CarTrack-Container.
- Keycloak zur Anmeldung, mehrere Nutzer möglich. Keine eigene Passwortverwaltung.
- GitHub als Repository/Container-Build-Plattform. Regelmäßige echte lokale Commits, bei Unklarheiten fragen statt Annahmen.

## Besprochene technische Vorschläge (vor betroffener Umsetzung bestätigen, nicht alle sofort)
.NET 10 LTS, separate logische Schemas, PostgreSQL pg_trgm/btree_gist, GUIDs, Startmigration, Advisory Lock, 24h Sync, GitHub Actions GHCR Multi-Arch, Docker Compose, React Router/TanStack Query, strukturierte Logs/Health, optional OpenTelemetry/Aspire, keine zusätzlichen Pflichtdienste. Diese sind kein Auftrag, zusätzliche Abhängigkeiten einzubauen. Konkrete Projektstruktur und Endpunkte sind Vorschläge.

## Offene Fragen, priorisiert
### Vor Scaffold / Auth
- Repo bereits vorhanden? Branch/Arbeitsweise, Owner/Name, OSS-Lizenz (erst vor Veröffentlichung zwingend). .NET 10 LTS und Projektstruktur bestätigen. Minimal APIs vs Controller; konkrete Testbibliotheken/Dependency-Konventionen. Deutsch/Englisch für UI/Docs, ggf. i18n.
- Keycloak: BFF/Cookie (Empfehlung) oder SPA PKCE/JWT? Realm/Issuer/Client-Konfiguration, lokales JIT-Provisioning, wer darf sich anmelden, Admin-Rolle? Keine Geheimnisse im Chat/Repo voraussetzen.
- PostgreSQL-Zielversion, Extension-Rechte und Startmigration; vorhandene Instanz oder Compose-Beispiel (beides unterstützbar).
### Vor Katalogimplementierung
- Welche Fahrzeugtypen/Länder anzeigen? Passenger Car und MPV initial naheliegend, keine anderen Typen ohne Klärung ausschließen. Welche Alias-/Identity-/Generationsdaten übernehmen, Umgang mit Modelljahr vs Baujahr.
- Importintervall und Schutzschwelle bei unerwarteten Entfällen, Retry/Timeouts; Upstream-Lizenz-/Attributionsanforderungen anhand konkreten Releases prüfen.
### Vor fachlichem Datenmodell/UX
- Kennzeichen initial Deutschland oder international? Genauigkeit historischer Daten (Tag vs Monat/Jahr), inklusives Enddatum und gleichentags Wechsel; Umgang mit beobachteten, nicht bestätigten Zeiträumen. Gleichzeitig mehrere Kennzeichen pro Auto?
- Welche technischen Felder, Nutzungsarten und Besitztypen im MVP? Pflichtdatum, zukünftige Daten, Mehrtagesfahrten, Besitzbeginn unbekannt? FIN-Validierung historischer Fahrzeuge und Duplikatregeln. Löschpolitik und Merge-Verhalten; Preise/Kilometerstände/Statistiken gewünscht?
- Oberfläche deutsch/englisch? Bilder bereits im MVP oder erst danach? Eigene Uploads/Cache/Attribution? Benutzer-Export und Kontolöschung? Keine PWA/offline Browser-Synchronisation ohne ausdrücklichen Auftrag.
### Vor Release
- GHCR-Owner, Sichtbarkeit, Tag-/latest-/edge-Regel, Versionierung und Release-Automation. Kubernetes-Beispiele zusätzlich zu Compose? Lizenz und Drittanbieter-Attribution. Freigabe zur tatsächlichen Veröffentlichung.
