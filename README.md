# Monitorizare activitate angajați

Instrument intern: un agent Windows vizibil trimite aplicația/fereastra activă și perioadele de inactivitate
la un server cu panou web pentru manager. Fără înregistrarea tastelor, fără mod ascuns; datele se șterg după 90 de zile.

- Design: [docs/2026-12-16-monitorizare-design.md](docs/2026-12-16-monitorizare-design.md)
- Instalare în firmă: [docs/INSTALARE.md](docs/INSTALARE.md)

## Dezvoltare

Necesită .NET 8 SDK. Pe Windows cu Smart App Control pornit, build-urile locale nesemnate sunt blocate.

```powershell
dotnet test                                    # 43 de teste
dotnet run --project src/Server -- --seed-demo # panou pe http://localhost:5080, cu date demo
```

În modul Development, contul de admin și parola de test sunt în `src/Server/appsettings.Development.json`.
Agentul citește `agent.json` de lângă executabil (vezi `src/Agent/agent.example.json`); tokenurile demo sunt `demo-token-0` și `demo-token-1`.

Ieșirile de build merg în `%TEMP%\monitorizare-build` (vezi `Directory.Build.props`), pentru că Windows nu încarcă DLL-uri native din căi mai lungi de 260 de caractere.

| Proiect | Rol |
|---|---|
| `src/Shared` | DTO-uri comune agent ↔ server |
| `src/Server` | API pentru agenți, panou Razor Pages, rapoarte, ștergere automată |
| `src/Agent` | Agent WinForms în tray: urmărire, coadă offline, „Ce se colectează despre mine” |
| `tests/Tests` | xUnit: API, rapoarte, panou, agent |
