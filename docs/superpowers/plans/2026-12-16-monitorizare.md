# Monitorizare activitate angajați — Plan de implementare

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Agent Windows vizibil + server web cu panou pentru manager, care arată timpul activ/inactiv, aplicațiile folosite și productivitatea angajaților unei singure firme.

**Architecture:** Soluție .NET 8 cu patru proiecte. `Agent` (WinForms în tray) colectează sesiuni de activitate și le trimite prin HTTP la `Server` (ASP.NET Core: API JSON + panou Razor Pages, EF Core peste SQLite). `Shared` ține DTO-urile comune. Logica (agregare, clasificare, rapoarte) e scrisă pur, în spatele unor interfețe, ca să poată fi testată fără Windows API și fără rețea.

**Tech Stack:** .NET 8 SDK, ASP.NET Core Razor Pages, EF Core 8 + Microsoft.EntityFrameworkCore.Sqlite, WinForms, xUnit, Microsoft.AspNetCore.Mvc.Testing, Chart.js (CDN) în panou.

**Spec:** `docs/2026-12-16-monitorizare-design.md`

## Global Constraints

- Fără keylogging, fără mod ascuns, fără citirea conținutului e-mailurilor sau al conversațiilor.
- Agentul are mereu iconiță în tray și fereastra „Ce se colectează despre mine”.
- Un angajat cu `IsInformed == false` nu poate trimite date: serverul răspunde 403.
- Datele mai vechi de **90 de zile** se șterg automat.
- Interval de verificare a ferestrei: **5 s**. Prag de inactivitate implicit: **5 min**. Trimitere la server: **la 60 s**.
- Capturile de ecran sunt **dezactivate implicit**.
- Scor productivitate = timp productiv / timp activ (0 dacă timpul activ e 0).
- Toate orele se stochează în UTC. Panoul afișează în ora României (`Europe/Bucharest`).
- Textele din interfață sunt în română.

## Review Focus

1. **Sesiune peste miezul nopții:** o sesiune 23:58–00:03 (ora RO) se împarte corect între cele două zile în raport → test în Task 3.
2. **Server oprit ore întregi / agent repornit:** sesiunile din coadă supraviețuiesc repornirii agentului și se trimit după → test în Task 7.
3. **Trimitere duplicată** (timeout după ce serverul a salvat deja): nu se dublează timpul → `ClientSessionId` unic, test în Task 2.
4. **Titluri de fereastră lungi sau cu diacritice** (ă, ș, ț): se păstrează corect și se trunchiază la 512 caractere → test în Task 2.
5. **Angajat neinformat sau token revocat:** agentul primește 403 și afișează „Monitorizare inactivă — contactați managerul”, fără să piardă datele din coadă → teste în Task 2 și Task 7.

---

### Task 0: Mediu de lucru și schelet

**Files:** Create: `Monitorizare.sln`, `src/Shared/`, `src/Server/`, `src/Agent/`, `tests/Tests/`, `.gitignore`

- [ ] **Step 1:** Instalează .NET 8 SDK și Git (`winget install Microsoft.DotNet.SDK.8` și `winget install Git.Git`). Cere acordul utilizatorului înainte de instalare.
- [ ] **Step 2:** `git init`; `dotnet new sln -n Monitorizare`; `dotnet new classlib -o src/Shared`; `dotnet new webapp -o src/Server`; `dotnet new winforms -o src/Agent`; `dotnet new xunit -o tests/Tests`. Adaugă toate proiectele în sln. Tests referă Shared, Server și Agent (Agent cu `<TargetFramework>net8.0-windows</TargetFramework>`, la fel și Tests).
- [ ] **Step 3:** Verificare: rulează `dotnet build` și `dotnet test`. Ambele trebuie să reușească.
- [ ] **Step 4:** Commit „schelet soluție”.

### Task 1: Modele și baza de date

**Files:** Create: `src/Shared/ActivityDto.cs`, `src/Server/Data/AppDb.cs`, `src/Server/Data/Entities.cs`. Test: `tests/Tests/DbTests.cs`

**Interfaces — Produces:**
- `record ActivityDto(Guid ClientSessionId, string ProcessName, string WindowTitle, DateTime StartUtc, DateTime EndUtc, bool IsIdle)` (Shared)
- `record AgentConfigDto(bool ScreenshotsEnabled, int ScreenshotIntervalMinutes, int IdleThresholdSeconds)` (Shared)
- Entități: `Employee { int Id; string Name; string AgentToken; bool IsInformed; DateTime? InformedAtUtc }`, `ActivitySession { long Id; int EmployeeId; Guid ClientSessionId (unic); string ProcessName; string WindowTitle (max 512); DateTime StartUtc; DateTime EndUtc; bool IsIdle }`, `AppCategory { int Id; string Pattern; Category Category }` cu `enum Category { Neutral, Productive, Unproductive }`, `Screenshot { long Id; int EmployeeId; DateTime TakenUtc; string FilePath }`, `Settings { int Id=1; bool ScreenshotsEnabled=false; int ScreenshotIntervalMinutes=10; int IdleThresholdSeconds=300 }`
- `AppDb : DbContext` cu `DbSet`-uri pentru toate entitățile.

- [ ] **Step 1:** Test `ClientSessionId_IsUnique`: insereaz două sesiuni cu același `ClientSessionId` în SQLite in-memory; `SaveChanges` aruncă `DbUpdateException`.
- [ ] **Step 2:** Rulează testul; trebuie să eșueze (tipurile nu există încă).
- [ ] **Step 3:** Implementează entitățile și `AppDb` (index unic pe `ClientSessionId`, index pe `(EmployeeId, StartUtc)`). Folosește `EnsureCreated` la pornire (fără migrații în v1).
- [ ] **Step 4:** Rulează testul; trebuie să treacă.
- [ ] **Step 5:** Commit.

### Task 2: API de primire date de la agent

**Files:** Create: `src/Server/Api/AgentEndpoints.cs`. Modify: `src/Server/Program.cs`. Test: `tests/Tests/AgentApiTests.cs`

**Interfaces — Produces:** `POST /api/agent/activity` (body `ActivityDto[]`, header `Authorization: Bearer <AgentToken>`) → 200 `{ accepted: int }`; `GET /api/agent/config` → `AgentConfigDto`; `POST /api/agent/screenshot` (multipart, câmp `file`) → 200.

- [ ] **Step 1:** Scrie testele cu `WebApplicationFactory`:
  - `UnknownToken_Returns401`
  - `NotInformedEmployee_Returns403` și nu salvează nimic
  - `ValidBatch_SavesSessions`: 2 DTO-uri → `accepted == 2`, 2 rânduri în DB
  - `DuplicateBatch_IsIgnored`: același lot trimis de 2 ori → tot 2 rânduri, al doilea răspuns are `accepted == 0`
  - `LongDiacriticTitle_TruncatedTo512`: titlu „Ședință țară ” × 100 → salvat cu `Length == 512`, începe cu „Ședință țară”
  - `EndBeforeStart_Rejected400`
- [ ] **Step 2:** Rulează testele; trebuie să eșueze.
- [ ] **Step 3:** Implementează endpoint-urile. Duplicatele se filtrează după `ClientSessionId` deja existente. Capturile se salvează în `data/screenshots/{employeeId}/{yyyyMMddHHmmss}.jpg`. Dacă `ScreenshotsEnabled == false`, endpoint-ul de capturi răspunde 403.
- [ ] **Step 4:** Rulează testele; trebuie să treacă.
- [ ] **Step 5:** Commit.

### Task 3: Clasificare și rapoarte

**Files:** Create: `src/Server/Reports/AppClassifier.cs`, `src/Server/Reports/ReportService.cs`. Test: `tests/Tests/ReportTests.cs`

**Interfaces — Produces:**
- `AppClassifier(IEnumerable<AppCategory>)` cu `Category Classify(string processName, string windowTitle)`. Primul `Pattern` care apare (case-insensitive) în proces sau în titlu câștigă; dacă niciunul nu se potrivește → `Neutral`.
- `record DaySummary(int EmployeeId, DateOnly Day, TimeSpan Active, TimeSpan Idle, TimeSpan Productive, double Score, IReadOnlyList<(string App, TimeSpan Time)> TopApps)`
- `ReportService(AppDb)` cu `Task<IReadOnlyList<DaySummary>> GetDayAsync(DateOnly dayRo)` și `Task<IReadOnlyList<DaySummary>> GetRangeAsync(int employeeId, DateOnly fromRo, DateOnly toRo)`

- [ ] **Step 1:** Scrie testele:
  - `Classify_MatchesTitle`: pattern „youtube” → titlul „Video - YouTube - Chrome” e `Unproductive`
  - `Score_IsProductiveOverActive`: 2h productiv + 2h neutru + 1h inactiv → `Score == 0.5`, `Idle == 1h`
  - `Score_ZeroWhenNoActivity` → 0
  - `SessionAcrossMidnight_SplitByRomanianDay`: o sesiune 21:58–22:03 UTC pe 2026-12-16 (23:58–00:03 ora RO) → 2 min pe 16 și 3 min pe 17
- [ ] **Step 2:** Rulează testele; trebuie să eșueze.
- [ ] **Step 3:** Implementează. Ziua o determini cu `TimeZoneInfo.FindSystemTimeZoneById("Europe/Bucharest")`. Sesiunile care trec de granița zilei se taie la miezul nopții, ora RO.
- [ ] **Step 4:** Rulează testele; trebuie să treacă.
- [ ] **Step 5:** Commit.

### Task 4: Ștergerea datelor vechi

**Files:** Create: `src/Server/Jobs/RetentionJob.cs` (`BackgroundService`). Test: `tests/Tests/RetentionTests.cs`

**Interfaces — Produces:** `static Task<int> RetentionJob.PurgeAsync(AppDb db, DateTime nowUtc, string screenshotRoot)`. Rulează o dată la 24h.

- [ ] **Step 1:** Test `Purge_RemovesOlderThan90Days`: sesiuni la 91 și la 89 de zile → rămâne doar cea de 89. Captura de la 91 de zile e ștearsă și din DB, și de pe disc.
- [ ] **Step 2:** Rulează testul; trebuie să eșueze.
- [ ] **Step 3:** Implementează (`ExecuteDeleteAsync` pentru sesiuni; pentru capturi, întâi ștergi fișierul, apoi rândul).
- [ ] **Step 4:** Rulează testul; trebuie să treacă.
- [ ] **Step 5:** Commit.

### Task 5: Panoul managerului

**Files:** Create: `src/Server/Pages/Login.cshtml`, `Index.cshtml` (azi: toți angajații), `Employee.cshtml` (graficul zilei + capturi), `Employees.cshtml` (adăugare, token, bifa „informat”), `Categories.cshtml`, `Settings.cshtml`, `src/Server/Pages/Export.cshtml.cs`. Test: `tests/Tests/DashboardTests.cs`

**Interfaces — Consumes:** `ReportService`, `AppDb`. **Produces:** `GET /Export?employeeId=&from=&to=` → CSV.

- [ ] **Step 1:** Scrie testele:
  - `Dashboard_RequiresLogin` (redirect 302 spre `/Login`)
  - `Login_WithAdminFromConfig_Succeeds` (utilizator și parolă din `appsettings` → secțiunea `Admin:User` / `Admin:PasswordHash`, hash PBKDF2 prin `PasswordHasher<string>`)
  - `NewEmployee_IsNotInformed_AndHasToken` (token de 32 de octeți aleatorii, Base64Url)
  - `MarkInformed_SetsInformedAt`
  - `Export_ReturnsCsvWithHeader`: prima linie este `Data;Activ (ore);Inactiv (ore);Productiv (ore);Scor`, iar fișierul începe cu BOM UTF-8 ca să se deschidă corect în Excel
- [ ] **Step 2:** Rulează testele; trebuie să eșueze.
- [ ] **Step 3:** Implementează paginile (autentificare cu cookie, `[Authorize]` pe toate în afară de Login). Graficul zilei se face cu Chart.js (bare orizontale pe aplicații). Pe pagina de angajați apare textul: „Bifați doar după ce angajatul a semnat informarea privind monitorizarea.”
- [ ] **Step 4:** Rulează testele; trebuie să treacă. Apoi rulează `dotnet run` în Server, verifică paginile în browser și fă o captură de ecran.
- [ ] **Step 5:** Commit.

### Task 6: Agent — urmărirea activității

**Files:** Create: `src/Agent/Tracking/IWindowProbe.cs`, `Win32Probe.cs`, `ActivityTracker.cs`. Test: `tests/Tests/TrackerTests.cs`

**Interfaces — Produces:**
- `interface IWindowProbe { (string Process, string Title) GetForeground(); TimeSpan GetIdleTime(); }`, implementată în `Win32Probe` cu `GetForegroundWindow`, `GetWindowText`, `GetWindowThreadProcessId` și `GetLastInputInfo`
- `ActivityTracker(IWindowProbe probe, TimeSpan idleThreshold)` cu `void Tick(DateTime nowUtc)` și `IReadOnlyList<ActivityDto> Drain()`. `Drain` returnează sesiunile închise; sesiunea curentă rămâne deschisă.

- [ ] **Step 1:** Scrie testele cu un probe fals:
  - `SameWindow_ExtendsSession`: 3 tick-uri la 5 s pe aceeași fereastră → o singură sesiune de 10 s după schimbarea ferestrei
  - `WindowChange_ClosesSession`
  - `IdleOverThreshold_StartsIdleSession`: idle ≥ 300 s → o sesiune nouă cu `IsIdle = true`, iar începutul ei e retras cu durata inactivității
  - `Drain_EmptiesClosedSessions`
- [ ] **Step 2:** Rulează testele; trebuie să eșueze.
- [ ] **Step 3:** Implementează.
- [ ] **Step 4:** Rulează testele; trebuie să treacă.
- [ ] **Step 5:** Commit.

### Task 7: Agent — coada locală și trimiterea la server

**Files:** Create: `src/Agent/Upload/OfflineQueue.cs`, `Uploader.cs`. Test: `tests/Tests/UploaderTests.cs`

**Interfaces — Produces:**
- `OfflineQueue(string filePath)` cu `void Enqueue(IEnumerable<ActivityDto>)`, `IReadOnlyList<ActivityDto> Peek(int max)` și `void Remove(IEnumerable<Guid> ids)`. Fișier JSON în `%LOCALAPPDATA%\Monitorizare\queue.json`, scris atomic (fișier temporar + `File.Replace`).
- `enum UploadStatus { Ok, Offline, NotAuthorized }`
- `Uploader(HttpClient, OfflineQueue, string token)` cu `Task<UploadStatus> FlushAsync()`, în loturi de maxim 500.

- [ ] **Step 1:** Scrie testele (cu `HttpMessageHandler` fals):
  - `Queue_SurvivesRestart`: enqueue, apoi o instanță nouă pe același fișier → `Peek` returnează aceleași elemente
  - `Flush_Success_RemovesFromQueue`
  - `Flush_ServerDown_KeepsQueue_ReturnsOffline`
  - `Flush_403_KeepsQueue_ReturnsNotAuthorized`
- [ ] **Step 2:** Rulează testele; trebuie să eșueze.
- [ ] **Step 3:** Implementează.
- [ ] **Step 4:** Rulează testele; trebuie să treacă.
- [ ] **Step 5:** Commit.

### Task 8: Agent — iconiță în tray, transparență și capturi

**Files:** Create: `src/Agent/TrayApp.cs`, `src/Agent/MyDataForm.cs`, `src/Agent/ScreenshotTaker.cs`, `src/Agent/agent.json` (ServerUrl, Token). Modify: `src/Agent/Program.cs`. Test: `tests/Tests/AgentConfigTests.cs`

**Interfaces — Consumes:** `ActivityTracker`, `Uploader`, `GET /api/agent/config`, `POST /api/agent/screenshot`.

- [ ] **Step 1:** Test `StatusText_ForEachUploadStatus`: `TrayApp.StatusText(UploadStatus.Ok)` → „Monitorizare activă”; `Offline` → „Monitorizare activă — server indisponibil, datele se păstrează local”; `NotAuthorized` → „Monitorizare inactivă — contactați managerul”.
- [ ] **Step 2:** Rulează testul; trebuie să eșueze.
- [ ] **Step 3:** Implementează. Timerele sunt: tick la 5 s, flush la 60 s, config la 10 min. Meniul iconiței are „Ce se colectează despre mine” (o listă cu sesiunile de azi trimise și cele din coadă, plus textul „Nu se înregistrează tastele apăsate și nici conținutul mesajelor.”) și „Despre”. Nu există opțiunea „Ieșire” pentru angajat. Capturile se fac doar când `ScreenshotsEnabled` e activat, salvate JPEG la calitate 60, iar înainte de fiecare captură apare un balon de notificare: „Se face o captură de ecran”.
- [ ] **Step 4:** Rulează testele; trebuie să treacă. Apoi test manual: pornești serverul și agentul, aștepți 2 minute și verifici că activitatea apare în panou.
- [ ] **Step 5:** Commit.

### Task 9: Instalare

**Files:** Create: `docs/INSTALARE.md`, `scripts/publish.ps1`

- [ ] **Step 1:** `publish.ps1` rulează `dotnet publish` pentru Agent (self-contained, single-file, win-x64) și pentru Server.
- [ ] **Step 2:** `INSTALARE.md` descrie: pornirea serverului, crearea angajaților, tokenurile, instalarea agentului cu pornire automată (shortcut în `shell:startup`), plus un model de notă de informare GDPR pentru angajați (de verificat cu un jurist).
- [ ] **Step 3:** Semnarea agentului: `publish.ps1` acceptă opțional un certificat sau un cont Microsoft Trusted Signing și semnează `Agent.exe` cu `signtool`. `INSTALARE.md` explică de ce e necesar (Smart App Control blochează executabilele nesemnate) și include un script care verifică starea Smart App Control pe un calculator (`HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy` → `VerifiedAndReputablePolicyState`: 0 = oprit, 1 = pornit, 2 = evaluare).
- [ ] **Step 4:** Verificare: rulează scriptul și pornește `.exe`-ul rezultat.
- [ ] **Step 5:** Commit.
