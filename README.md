# SP Pulse Connect

Aplicație internă de monitorizare a activității pe calculatoarele de serviciu, pentru
echipa Social Plus. Un **server** (panou web ASP.NET Core) colectează datele trimise de
un **agent** rulat pe PC-urile angajaților. Monitorizarea este transparentă și legală:
agentul nu e ascuns, angajatul semnează o informare, iar colectarea pornește doar după
ce PC-ul e marcat ca „informat".

## Structură

| Cale | Ce conține |
|------|------------|
| `src/Server` | Panoul web + API (ASP.NET Core Razor Pages, EF Core/SQLite, auth admin) |
| `src/Agent` | Agentul Windows (WinForms tray) — captează activitatea și o urcă |
| `src/Updater` | Executabil separat pentru auto-update cu backup/rollback |
| `src/Shared` | DTO-uri comune + semnarea pachetelor |
| `src/SignTool` | Unealtă de semnare a pachetelor de agent |
| `tests/Tests` | Suita xUnit |
| `deploy/` | Fișiere de deployment (systemd, Caddy, instalator VPS) |
| `scripts/` | Scripturi de build, publicare și instalare |
| `docs/` | Documentație |

## Pornire rapidă

- **Instalare server (VPS / Windows):** [`docs/INSTALARE.md`](docs/INSTALARE.md)
- **Brief de instalare pentru un agent automat (Codex etc.):** [`docs/BRIEF-CODEX.md`](docs/BRIEF-CODEX.md)
- **Release și semnare a agentului (auto-update):** [`docs/RELEASE-AGENT.md`](docs/RELEASE-AGENT.md)

## Build și teste

```bash
dotnet build
dotnet test
```

Publicare server pentru Ubuntu Server (din folderul proiectului):

```powershell
.\scripts\publish-server-linux.ps1
```

## Securitate

- Cheia **privată** de semnare (`keys/agent-signing.key`) **nu se comite niciodată** și nu
  ajunge pe server — stă doar pe mașina de build (e în `.gitignore`). În repo e doar cheia
  **publică** (`keys/agent-signing.pub`), înglobată în agent pentru verificarea actualizărilor.
- Codul de înscriere a PC-urilor noi merge în corpul cererii POST, niciodată în URL.
- Tehnologii: .NET 8, ASP.NET Core, EF Core (SQLite), WinForms, semnare RSA-2048/SHA-256.
