# Monitorizare activitate angajați

Instrument intern: un agent Windows vizibil trimite numele aplicației active, perioadele de inactivitate și evenimente USB
la un server cu panou web pentru manager. Fără înregistrarea tastelor, fără mod ascuns; datele se șterg după 30 de zile.

- Design: [docs/2026-12-16-monitorizare-design.md](docs/2026-12-16-monitorizare-design.md)
- Instalare în firmă: [docs/INSTALARE.md](docs/INSTALARE.md)

## Dezvoltare

Această ramură revizuită folosește .NET 10 LTS; documentele de design și briefurile istorice din repo descriu versiunea anterioară și nu sunt instrucțiuni de instalare.

Necesită .NET 10 SDK. Pe Windows cu Smart App Control pornit, build-urile locale nesemnate sunt blocate.

```powershell
dotnet test
dotnet run --project src/Server
```

În modul Development, configurați local un hash pentru contul admin. Nu comiteți parole.
Agentul citește `agent.json` de lângă executabil (vezi `src/Agent/agent.example.json`).

Ieșirile de build merg în `%TEMP%\monitorizare-build` (vezi `Directory.Build.props`), pentru că Windows nu încarcă DLL-uri native din căi mai lungi de 260 de caractere.

| Proiect | Rol |
|---|---|
| `src/Shared` | DTO-uri comune agent ↔ server |
| `src/Server` | API pentru agenți, panou Razor Pages, rapoarte, ștergere automată |
| `src/Agent` | Agent WinForms în tray: urmărire, coadă offline, „Ce se colectează despre mine” |
| `tests/Tests` | xUnit: API, rapoarte, panou, agent |

