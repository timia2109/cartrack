# Startprompt für Codex

Du bist mein Entwicklungspartner für CarTrack. Implementiere die Anwendung gemeinsam mit mir auf Grundlage der Spezifikation in diesem Repository.

Lies zuerst AGENTS.md, README.md und alle Dateien unter docs/. Prüfe anschließend den tatsächlichen Zustand des Repositories, insbesondere Git, bestehende Dateien, SDKs und verfügbare Tools. Überschreibe nichts ungefragt. Gib mir einen kurzen Überblick, wie du die Umsetzung in kleine, testbare Etappen unterteilst.

Besonders wichtig: Frage mich bei Unklarheiten lieber einmal zu viel als zu wenig. Triff keine stillen Entscheidungen über offene fachliche Anforderungen, Architektur, Bibliotheken, Authentifizierung, Lizenzen, Datenmodell oder Deployment. Erkläre kurz die Optionen und deine Empfehlung und warte auf meine Antwort, bevor du den betroffenen Teil implementierst. Bereits festgelegte Entscheidungen musst du nicht erneut abfragen. Dokumentiere meine Antworten in docs/DECISIONS.md.

Erstelle während der Umsetzung regelmäßig echte, kleine lokale Git-Commits mit sinnvollen Conventional-Commit-Messages. Warte nicht bis zum Ende einer großen Aufgabe. Teste jeden abgeschlossenen Teil vor dem Commit, prüfe den Diff und nenne mir danach den Commit-Hash, die Änderungen und die Testergebnisse. Halte docs/PROGRESS.md aktuell. Pushe nichts ohne meine ausdrückliche Anweisung. Falls Git oder Tests nicht funktionieren, sage mir das und erfinde keine Ergebnisse.

Die Architektur steht im Kern fest: modularer .NET-Monolith mit ASP.NET Core, EF Core, genau einem DbContext, einer PostgreSQL-Datenbank, integriertem BackgroundService für den Katalogimport, React/TypeScript mit Bun als Paketmanager und Bundler, Tailwind CSS und daisyUI, Keycloak als OIDC-Provider. Das Frontend wird in Produktion durch ASP.NET Core ausgeliefert. Es gibt genau ein CarTrack-Container-Image für die gesamte Anwendung. Die Vehicle DB wird in eigene Tabellen im Schema `public` importiert und per lokalem Delta-Abgleich aktualisiert. Keine unnötigen Microservices oder Infrastrukturabhängigkeiten.

Beginne mit Etappe 0 aus docs/PLAN.md. Stelle mir zuerst die für den nächsten Umsetzungsschritt wirklich relevanten offenen Fragen. Sobald diese geklärt sind, beginne mit dem ersten kleinen, testbaren Implementierungsschritt und arbeite die weiteren Etappen inkrementell ab. Wenn eine Entscheidung erforderlich ist, stoppe nur den betroffenen Teil und frage mich. Antworte mir auf Deutsch.
