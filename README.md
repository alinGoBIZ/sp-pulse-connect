# SP Pulse Connect

Aplicație internă pentru inventarul de activitate profesională pe dispozitivele companiei. În această ramură, agentul este vizibil, oferă pauză și ieșire, colectează numai în programul autorizat și nu înregistrează tastele, titlurile ferestrelor, numele documentelor, capturi automate sau audio-video. Datele operaționale sunt limitate la 30 zile.

## Structură

| Cale | Rol |
|---|---|
| `src/Server` | Panou web ASP.NET Core Razor Pages, API, EF Core/SQLite |
| `src/Agent` | Agent Windows 1.1.0, WinForms |
| `src/Updater` | Actualizare agent cu verificare și rollback |
| `src/Shared` | DTO-uri și verificarea semnăturii |
| `src/SignTool` | Semnarea pachetelor |
| `tests/Tests` | Teste xUnit |
| `deploy/` | Caddy, systemd și instalator Ubuntu |
| `scripts/` | Publicare și instalare |

## Instalare și validare

- [Instalare VPS — instrucțiuni valabile pentru această ramură](docs/INSTALARE.md)
- [Release agent — numai după validare](docs/RELEASE-AGENT.md)

Necesită .NET 10 LTS pe mașina de build. Pe Windows se rulează `dotnet test tests/Tests/Tests.csproj -c Release`. Publicare Linux: `bash scripts/publish-server-linux.sh` (sau PowerShell pe Windows).
Workflow-ul de validare produce artefactul numai dacă testele și build-ul trec. Nu publicați un release nevalidat și nu folosiți versiunile vechi ale agentului.

Cheia privată de semnare rămâne offline. Nu comiteți parole, tokenuri sau credențiale VPS. Documentele de design și `docs/BRIEF-CODEX.md` sunt istorice; nu conțin instrucțiuni de instalare valabile pentru această ramură.