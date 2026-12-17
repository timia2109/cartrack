# CarTrack — Codex-Starterpaket

Stand: 17.12.2026 · Spezifikation v0.1 · Noch kein Anwendungscode.

CarTrack ist eine selbst hostbare Webanwendung für die persönliche Fahrzeughistorie: gefahrene Fahrzeuge, eigene Fahrzeuge mit Besitzzeiträumen und wiederverwendbare Kennzeichen mit zeitlicher Zuordnung. Der Fahrzeugkatalog wird lokal in PostgreSQL gehalten.

## Start
1. Dateien aus diesem Paket in das Wurzelverzeichnis eines leeren oder bereits angelegten CarTrack-Repositories kopieren. Vorhandene Dateien nicht ungeprüft überschreiben.
2. Repository lokal in Codex öffnen oder mit Codex verbinden; Git-Schreibrechte müssen verfügbar sein.
3. Inhalt von `CODEX_START_PROMPT.md` als erste Aufgabe verwenden. Codex liest `AGENTS.md` auch in späteren Sitzungen als Repository-Anweisung.
4. Rückfragen beantworten und lokale Commits kontrollieren. Ein Push oder die Veröffentlichung von Images ist nicht Bestandteil der Starteraufgabe.

## Dokumente
- `AGENTS.md`: verbindliche Arbeitsregeln (Rückfragen, Git, Qualität).
- `docs/PRODUCT.md`: fachliche Anforderungen und MVP-Abgrenzung.
- `docs/ARCHITECTURE.md`: Softwarearchitektur, Projektgrenzen, API und Authentifizierung.
- `docs/DATA-MODEL.md`: Entitäten, Beziehungen, Zeitintervalle und Regeln.
- `docs/CATALOG-SYNC.md`: Quelle, Staging, Delta-Abgleich, Fehlerverhalten und Tests.
- `docs/DELIVERY.md`: Single-Image-Deployment, Konfiguration, CI/CD und Betrieb.
- `docs/PLAN.md`: inkrementelle Umsetzung und Abnahmekriterien.
- `docs/DECISIONS.md`: vereinbarte Anforderungen, Vorschläge und offene Entscheidungen.
- [Empfehlungen zum Spec-Review](docs/REVIEW.md) mit 14 offenen Vorschlägen und Prüffällen.
- `docs/PROGRESS.md`: fortlaufender Projektstand für neue Codex-Sitzungen.
- `docs/SOURCES.md`: technische Quellen.

Verbindliche Nutzerentscheidungen sind von Vorschlägen getrennt. Bei Widersprüchen oder offenen fachlichen Entscheidungen fragt Codex nach. Die Spezifikation ist keine Behauptung, dass bereits Code, Tests, ein Repository oder ein Container existieren.
