# Quellen und Validierungsaufgaben

Recherchiert am 17.12.2026; vor Umsetzung konkrete Versionen und Verträge erneut prüfen.

- MeterApp Vehicle DB: https://github.com/MeterApp/vehicle-db — README, SQL/CSV-Exports, Core-/Identity-/Market-Tabellen, Modelljahr-Schlüssel, Provenienz.
- Releases: https://github.com/MeterApp/vehicle-db/releases — konkretes Asset und Manifest vor Parserimplementierung prüfen. Keine authentifizierten API-Tests/realen Imports im Starterpaket durchgeführt.
- Datenlizenzen: https://github.com/MeterApp/vehicle-db/blob/main/DATA-LICENSE.md — Datenbedingungen getrennt von ISC-Code-Lizenz; konkrete Attributionspflichten prüfen.
- Tatsächlich geprüfte MeterApp-Referenzstände: https://github.com/MeterApp/vehicle-db/releases/tag/v2.155.0 und https://github.com/MeterApp/vehicle-db/releases/tag/v2.154.0 ; Release-Lizenz: https://github.com/MeterApp/vehicle-db/blob/v2.155.0/DATA-LICENSE.md . Messwerte, Schlüssel und Ergebnisse in [CATALOG-SYNC.md](CATALOG-SYNC.md#verifizierter-referenzstand-17122026).
- Codex AGENTS.md / Arbeitsabläufe: https://developers.openai.com/cookbook/examples/codex/iterating-development-workflows-with-codex
- Bun HTML/SPA und Build-Plugin: https://bun.sh/docs/bundler/html-static ; https://bun.sh/docs/bundler/fullstack — für Produktionsbuild mit Tailwind `Bun.build` API und Plugin prüfen.
- Weitere Implementierungsreferenzen (vor Nutzung versionsbezogen prüfen): https://learn.microsoft.com/aspnet/core/ ; https://learn.microsoft.com/ef/core/ ; https://www.npgsql.org/efcore/ ; https://www.postgresql.org/docs/current/ ; https://www.keycloak.org/documentation ; https://www.mediawiki.org/wiki/API:Main_page ; https://commons.wikimedia.org/wiki/Commons:Reusing_content_outside_Wikimedia ; https://docs.github.com/actions ; https://daisyui.com/docs/install/ .
- EF-Core-/Npgsql-Kompatibilität: https://learn.microsoft.com/ef/core/platforms/ und https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL/10.0.4 (EF Core ab 10.0.15, unter 11.0).
- xUnit-v3-Runner unter .NET 10: https://xunit.net/docs/getting-started/v3/getting-started und https://learn.microsoft.com/dotnet/core/tools/dotnet-test-mtp . PostgreSQL-Testcontainer: https://dotnet.testcontainers.org/modules/postgres/ .
- Bun-HTML-Build und Devserver mit Tailwind-Plugin: https://bun.com/docs/bundler/html-static und https://bun.com/docs/bundler/fullstack . Inter wird über Fontsource lokal eingebunden (SIL Open Font License 1.1); der Build liefert den Lizenztext aus dem Paket unter `/licenses/inter.txt` mit aus. Projektquelle: https://github.com/rsms/inter .
- .NET-10-Containerbasis und Non-Root-User: https://learn.microsoft.com/dotnet/core/compatibility/containers/10.0/default-images-use-ubuntu und https://learn.microsoft.com/dotnet/core/compatibility/containers/8.0/app-user . Compose-Startreihenfolge: https://docs.docker.com/compose/how-tos/startup-order/ . ASP.NET-Fehlerdiagnostik: https://learn.microsoft.com/aspnet/core/breaking-changes/10/exception-handler-diagnostics-suppressed .
- Bestätigte Testversion Keycloak 26.8.3: https://www.keycloak.org/2026/12/keycloak-2683-released . RP-initiierter Logout und Client-Konfiguration: https://www.keycloak.org/docs/latest/server_admin/index.html .
- Sicherheitskorrektur der transitiven OIDC-Abhängigkeit Microsoft.Bcl.Cryptography auf 10.0.16: https://github.com/advisories/GHSA-jhxf-6qff-p2jg .
