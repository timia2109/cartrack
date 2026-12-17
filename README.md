# CarTrack

Stand: 17.12.2026 · Entwicklungsstand 0.1.0 · Etappe 1 (Host und PostgreSQL-Persistenz).

CarTrack ist eine selbst hostbare Webanwendung für die persönliche Fahrzeughistorie: gefahrene Fahrzeuge, eigene Fahrzeuge mit Besitzzeiträumen und wiederverwendbare Kennzeichen mit zeitlicher Zuordnung. Der Fahrzeugkatalog wird lokal in PostgreSQL gehalten.

## Lokaler Entwicklungsstart

Der Host benötigt das in `global.json` fixierte .NET SDK und eine eigene PostgreSQL-16-Datenbank mit den [Berechtigungen aus der Spezifikation](docs/DELIVERY.md#datenbankberechtigungen). `ConnectionStrings__CarTrack` über die lokale, nicht eingecheckte Konfiguration bereitstellen.

```sh
dotnet restore CarTrack.slnx --locked-mode
dotnet build CarTrack.slnx --no-restore
dotnet run --project src/CarTrack.Api --no-build -- --urls http://127.0.0.1:8080
```

`http://127.0.0.1:8080/health/live` prüft die Reaktionsfähigkeit des Prozesses. `http://127.0.0.1:8080/health/ready` prüft die Datenbank und den Migrationsstand. Die Migrationen erfolgen automatisch beim Start. Anmeldung und SPA folgen in den nächsten Checkpoints.

Die Startup-Integrationstests benötigen Docker und verwenden eigene kurzlebige PostgreSQL-16-Container.

```sh
dotnet test --solution CarTrack.slnx -c Release
```

Die Entwicklung erfolgt mit kleinen lokalen Commits auf `main`. Die Arbeitsregeln stehen in `AGENTS.md`; einen Push oder die Veröffentlichung von Images separat freigeben.

## Dokumente
- `AGENTS.md`: verbindliche Arbeitsregeln (Rückfragen, Git, Qualität).
- `docs/PRODUCT.md`: fachliche Anforderungen und MVP-Abgrenzung.
- `docs/ARCHITECTURE.md`: Softwarearchitektur, Projektgrenzen, API und Authentifizierung.
- `docs/DATA-MODEL.md`: Entitäten, Beziehungen, Zeitintervalle und Regeln.
- `docs/CATALOG-SYNC.md`: Quelle, Staging, Delta-Abgleich, Fehlerverhalten und Tests.
- `docs/DELIVERY.md`: Single-Image-Deployment, Konfiguration, CI/CD und Betrieb.
- `docs/PLAN.md`: inkrementelle Umsetzung und Abnahmekriterien.
- `docs/DECISIONS.md`: vereinbarte Anforderungen, Vorschläge und offene Entscheidungen.
- [Empfehlungen zum Spec-Review](docs/REVIEW.md) mit Vorschlägen, Freigaben und Prüffällen.
- `docs/PROGRESS.md`: fortlaufender Projektstand für neue Codex-Sitzungen.
- `docs/SOURCES.md`: technische Quellen.

Verbindliche Nutzerentscheidungen sind von Vorschlägen getrennt. Bei Widersprüchen oder offenen fachlichen Entscheidungen fragt Codex nach. Den tatsächlichen Entwicklungsstand und die ausgeführten Prüfungen dokumentiert `docs/PROGRESS.md`.
