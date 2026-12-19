# Antwortzeitmessung, 19.12.2026

Messung entsprechend den Zielen aus [Review 11](REVIEW.md#11-globale-suche-und-antwortzeiten). Die Lastprüfung verwendet reale PostgreSQL-16- und Keycloak-26.8.3-Container, eine isolierte Datenbank und einen ASP.NET-Core-HTTP-Testhost. Gemessen wird mit `Stopwatch` vom Absenden der HTTP-Anfrage bis zur vollständig gelesenen Antwort, einschließlich Sitzungskontrolle, Datenbankzugriff und JSON-Serialisierung. Die globale Privatsuche umfasst zusätzlich den öffentlichen Katalogteil und ist daher konservativer als die reine private Suchzeit.

## Messumgebung

- Apple M4 Pro, 12 CPU-Kerne, 24 GiB RAM (macOS, ARM64), .NET SDK 10.0.405, Release-Build.
- OrbStack Docker Engine 29.8.2, Linux AArch64 mit 12 verfügbaren vCPUs und ca. 11,73 GiB RAM, PostgreSQL 16.16 (Debian Trixie).
- Tatsächlicher geprüfter MeterApp-Snapshot v2.155.0 mit 51.812 Katalogmodellen und vollständiger Identitätsstruktur. Keine zusätzlichen PostgreSQL-Extensions.
- 300 fiktive persönliche Fahrzeuge, 6.000 Fahrereignisse, 120 Besitzzeiträume, 240 Kilometerstände und 120 Kennzeichenzuordnungen. Datenbank frisch importiert/gefüllt, `ANALYZE`, acht Aufwärmanfragen je Operation.
- Je Vorgang 60 anschließend gemessene Anfragen, jeweils vier parallel. Eine reale persönliche Keycloak-Sitzung, bei der keine erneute Tokenvalidierung fällig war. Keine Verbindung zu MeterApp oder Wikimedia während der Messung. Der HTTP-Testhost läuft im selben Prozess wie der Test; Netzwerk-TLS und Reverse-Proxy-Latenz eines späteren Deployments kommen hinzu.

## Ergebnisse

| Vorgang | Ziel p95 | Vor Optimierung p95 | Nach Suchoptimierung p95 | Endstand p50 | Endstand p95 |
|---|---:|---:|---:|---:|---:|
| Katalogsuche | 300 ms | 1.008,2 ms | 370,3 ms | 70,0 ms | 75,5 ms |
| Private und öffentliche globale Suche | 200 ms | 1.020,6 ms | 380,9 ms | 76,1 ms | 84,4 ms |
| Garage | 300 ms | 320,4 ms | 323,3 ms | 4,6 ms | 5,9 ms |
| Statistik | 1.000 ms | 339,0 ms | 336,1 ms | 31,1 ms | 46,8 ms |
| Fahrt speichern | 500 ms | 318,7 ms | 320,1 ms | 3,0 ms | 3,7 ms |

Alle vereinbarten Messziele sind in dieser definierten Umgebung erreicht. Die Katalogsuche wertet Alias-Treffer satzbasiert aus, statt die Identitätsverknüpfungen für jedes Modell erneut zu durchsuchen. PostgreSQL weckt wartende Verbindungen bei der Freigabe sitzungsgebundener Advisory Locks direkt auf. Das konfigurierte Zeitlimit für Sperrwartezeiten und die instanzübergreifende Serialisierung der Tokenerneuerung gelten weiterhin. Die separate Browser-Eingabeverzögerung von 300 ms ist bereits durch Bun-Komponententests geprüft.

Im abschließenden Gesamttest des Code-Commits `d7d7c1f` wurden die Ziele auch unter paralleler Testlast erreicht. Die p95-Werte betrugen 89,3 ms (Katalog), 90,4 ms (globale Suche), 6,4 ms (Garage), 46,9 ms (Statistik) und 4,0 ms (Fahrt speichern).

Die Ergebnisse sind reproduzierbare lokale Messwerte für die oben genannte Hardware, Datenmenge und Parallelität. Der automatisierte Test protokolliert die gemessenen Werte auch in anderen Umgebungen. Für variable CI-Runner gelten keine zeitabhängigen Assertions; die fachlichen Ergebnisse und HTTP-Statuscodes werden weiterhin zwingend geprüft.

## Reproduktion

Mit bereitgestelltem, überprüftem Referenzsnapshot:

```sh
CARTRACK_TEST_METERAPP_SNAPSHOT=/path/to/verified/snapshot \
  dotnet test --project tests/CarTrack.Api.Tests -c Release \
  --filter-method '*MeasurePersonalAndCatalogRequestLatencyOnRealPostgres*' --output Detailed
```
