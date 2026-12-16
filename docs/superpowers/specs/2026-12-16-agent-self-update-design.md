# Design: Auto-înscriere + auto-actualizare a agentului

**Data:** 2026-12-16
**Autor:** Monitorizare Dev + Claude (Opus 4.8)
**Status:** aprobat (direcție) — în așteptarea aprobării documentului

## 1. Intenție și de ce

Proprietarul firmei vrea două lucruri, livrate ca **un singur mecanism**:

1. **Răspândirea agentului** pe multe PC-uri ale firmei fără instalare manuală, PC cu PC.
2. **Auto-actualizarea**: când apare o versiune nouă a agentului, agenții se
   actualizează singuri, fără intervenție pe fiecare mașină.

Ambele se reduc la „agentul se înscrie singur și se întreține singur": un PC nou
primește agentul printr-un bootstrapper rulat o dată; de acolo, agentul se
actualizează singur la fiecare ciclu de interogare.

Aceasta este funcția **(a)** din discuție. Distribuția generală de software
terț **(b)** este explicit în afara scopului (proiect separat).

## 2. Obiective

- Administratorul publică o versiune nouă de pe mașina de build → toți agenții
  se actualizează singuri în cel mult un ciclu de poll (~10 min), cu verificare
  de **semnătură**.
- Un PC nou: se rulează o dată un bootstrapper → agentul se instalează, se
  înscrie, pornește la logare și de atunci se întreține singur.
- **Inviolabil:** un server sau o rețea compromise nu pot împinge cod arbitrar.
  Pachetele sunt semnate cu o cheie privată ținută pe mașina de build; cheia
  publică e înglobată în agent.
- **Coerent cu postura GDPR:** agenții noi pornesc **neinformați** (nu
  colectează nimic sensibil) până când administratorul îi denumește și îi
  marchează informați; agentul își arată versiunea; panoul arată versiunea
  fiecărui agent.
- **Sigur la eșec:** o actualizare care nu pornește revine automat la versiunea
  anterioară (rollback).

## 3. Non-obiective

- Distribuție de software terț / RMM general (funcția (b)) — proiect separat.
- Operare ascunsă/stealth — agentul rămâne vizibil.
- Suport multi-platformă — doar Windows (ca agentul actual).
- Instalator MSI/MSIX sau semnare Authenticode cu certificat comercial. Folosim
  semnătura proprie; Authenticode poate fi adăugat ulterior, opțional.
- Elevare la administrator pentru actualizări (instalare per-utilizator).

## 4. Anti-obiective (eșec chiar dacă „merge")

- Un canal de update care se bazează doar pe server, fără semnătură → vector de
  malware pe toată flota. **Nu se livrează fără semnătură.**
- O actualizare care poate „bloca" un agent fără cale de revenire.
- Înscriere care lasă orice mașină din rețea să se înregistreze **și** să
  înceapă să colecteze fără ca administratorul să o denumească/informeze.
- Un downgrade silențios (o versiune mai veche „împinsă" ca „latest").

## 5. Constrângeri

- .NET 8; agent Windows-only (WinForms tray, `net8.0-windows`, WinExe).
- Server ASP.NET Core + EF Core SQLite + `SchemaEnsurer` (fără migrații EF —
  tabelele/coloanele noi se adaugă idempotent la pornire).
- Agentul se autentifică cu token Bearer; interoghează `/api/agent/config` la
  ~10 min. Config local: `agent.json` (ServerUrl, Token) lângă executabil;
  coada offline + logurile în `%LOCALAPPDATA%\Monitorizare`.
- Fără dependență de CA extern; cheia de semnare e generată și ținută de
  proprietar pe mașina de build.
- Se păstrează postura non-stealth, informed-only.
- Build-urile ies în `%TEMP%\monitorizare-build` (Directory.Build.props).

## 6. Abordări considerate

1. **Serviciu Windows + MSI + semnare Authenticode comercială + canal tip WSUS.**
   Robust, de nivel enterprise, dar cere certificat de semnare, autoring MSI și
   infrastructură de serviciu. Prea greu pentru o firmă mică. **Respins.**
2. **Tray app care se auto-actualizează, cu canal semnat propriu + bootstrapper
   de înscriere.** (ales) Agentul (deja tray app) verifică versiunea pe
   interogarea existentă, descarcă un zip semnat, îl aplică printr-un updater
   mic, revine la eșec; PC-urile noi se înscriu printr-un bootstrapper cu un cod
   secret. Fără CA, merge în LAN, integritate prin cheie publică înglobată.
3. **Push manual din panou, per-PC (tip RMM).** Administratorul apasă
   „actualizează acest PC". Este de fapt funcția (b), cere confirmare per pachet
   și e o capabilitate mai largă decât s-a cerut. **Respins** pentru scopul de
   auto-update.

**Ales: #2** — reutilizează agentul + poll-ul + tokenul existente, nu cere CA
sau infrastructură nouă, iar semnătura dă protecție la falsificare pe toată
flota chiar dacă serverul e spart.

## 7. Arhitectura soluției

### 7.1 Semnarea (integritatea)

- Algoritm: **RSA-2048 + SHA-256** (încorporat în .NET, fără dependențe noi).
- La build, `publish.ps1`:
  1. construiește agentul și îl împachetează `agent-<versiune>.zip`;
  2. calculează `sha256` al zip-ului;
  3. **semnează octeții hash-ului** cu cheia privată (`agent-signing.key`,
     ținută pe mașina de build, niciodată pe server);
  4. emite `agent-<versiune>.manifest.json` = `{ version, sha256, signatureB64 }`.
- Cheia publică (`agent-signing.pub`) e **înglobată ca resursă în agent** (și în
  server, pentru validare la upload).
- Versiunea e semver (`MAJOR.MINOR.PATCH`), citită din
  `AssemblyInformationalVersion` al agentului la runtime.

### 7.2 Publicarea unei versiuni (server + panou)

- Pagină nouă **`/Updates`** („Actualizări") în panou (cookie auth, admin):
  administratorul încarcă `agent-<v>.zip` + `agent-<v>.manifest.json`.
- La upload, serverul:
  1. recalculează `sha256` al zip-ului și verifică egalitatea cu
     `manifest.sha256` (upload corect);
  2. **verifică semnătura** cu cheia publică înglobată (respinge dacă nu
     corespunde — apărare în adâncime);
  3. verifică că `version > versiunea curentă „latest"` (fără downgrade);
  4. stochează zip-ul pe disc sub `StorageRoot/updates/` și metadatele în DB.
- Entitate nouă `AgentPackage { Id, Version, Sha256, SignatureB64, FilePath,
  UploadedUtc }`. „latest" = versiunea semver maximă.
- Pagina listează versiunile publicate, cea curentă „latest" și, per angajat,
  versiunea raportată de agent (din 7.5).

### 7.3 Endpointuri agent (Bearer)

- `GET /api/agent/update/manifest` → `{ version, sha256, signatureB64 }` pentru
  „latest", sau `204 No Content` dacă nu există niciun pachet.
- `GET /api/agent/update/package?version=<v>` → octeții zip-ului acelei versiuni
  (sau 404). *Observație confidențialitate:* parametrul e doar un număr de
  versiune, niciun secret în URL.

### 7.4 Înscrierea PC-urilor noi

- Setare nouă **`EnrollmentSecret`** (editabilă în `/Settings`, rotabilă; gol =
  înscriere dezactivată).
- Endpoint `POST /api/agent/enroll { secret, machineName }` (fără Bearer; codul
  e autentificarea):
  - dacă `EnrollmentSecret` e gol sau nu corespunde → `403`;
  - altfel creează `Employee { Name = machineName, IsInformed = false,
    AgentToken = <nou> }` și întoarce `{ token }`;
  - înscrierea se **jurnalizează** (cine/când/mașină).
- Bootstrapper `install-agent.ps1` (script PowerShell mic, livrabil prin GPO /
  USB / e-mail; nu conține binare și niciun secret înglobat):
  1. `POST /enroll { secret, machineName }` → token;
  2. `GET /update/package` (latest) cu Bearer token → zip;
  3. extrage în folderul de instalare, scrie `agent.json` (ServerUrl + token);
  4. setează pornirea la logare (`HKCU\...\Run`);
  5. pornește agentul. De aici agentul se auto-actualizează.
- **De ce e sigură înscrierea:** un agent nou e *neinformat* → nu colectează
  nimic sensibil; administratorul trebuie să-l denumească și să-l marcheze
  informat explicit. O înscriere nedorită creează doar o intrare vizibilă,
  neinformată, pe care administratorul o poate șterge. Codul e rotabil.

### 7.5 Aplicarea actualizării (agent + updater)

- **Instalare per-utilizator**, sub `%LOCALAPPDATA%\Monitorizare\app\` → update
  fără elevare. Coada/logurile rămân în `%LOCALAPPDATA%\Monitorizare\` și se
  păstrează peste actualizări. `agent.json` se păstrează.
- La fiecare tick de poll, agentul cere `/update/manifest`. Dacă
  `manifest.version > versiunea_curentă`:
  1. descarcă `/update/package`;
  2. **verifică semnătura** `signatureB64` peste octeții `sha256` cu cheia
     publică înglobată; apoi verifică că `SHA256(zip) == manifest.sha256`;
     dacă oricare pică → abandonează, loghează, reîncearcă la ciclul următor;
  3. extrage într-un folder de staging `...\app\staging\<versiune>\`;
  4. lansează `Updater.exe` (copiat într-un folder temporar ca să nu fie blocat)
     cu: folderul curent, folderul staging, calea exe-ului de repornit;
  5. agentul iese.
- `Updater.exe`:
  1. așteaptă ieșirea procesului agent;
  2. face backup al folderului curent în `...\app\backup\<versiune_veche>\`;
  3. copiază fișierele noi peste (păstrând `agent.json`);
  4. repornește agentul;
  5. **rollback:** așteaptă ca noul agent să scrie marcajul `started.ok` (cu
     versiunea nouă) în DataDir în ≤30 s. Dacă nu apare, restaurează backup-ul
     și repornește versiunea veche.
- Agentul, la pornire, scrie `started.ok` după ce inițializarea reușește.

### 7.6 Vizibilitate / GDPR

- Agentul își arată versiunea în fereastra „Ce se colectează despre mine"/„Despre".
- `/Updates` arată versiunea „latest" și istoricul; `/Employees` (sau pagina
  angajatului) arată versiunea raportată de fiecare agent + ultima actualizare.
- Agenții noi sunt neinformați implicit (modelul `Employee.IsInformed`
  implicit `false`).
- Agentul raportează versiunea lui la `/config` (sau la un câmp în heartbeat),
  ca panoul s-o afișeze.

### 7.7 Decizii operaționale (din builder-check — calcul meu, le poți schimba)

- **Agentul se livrează self-contained, single-file, `win-x64`.** PC-urile țintă
  **nu** au nevoie de runtime .NET instalat. Pachetul e mai mare (~70–90 MB) și
  la fel fiecare actualizare, dar rollout-ul și update-ul nu depind de nimic
  preinstalat — cel mai simplu pentru multe PC-uri. (Alternativa
  framework-dependent ar cere .NET 8 pe fiecare PC.)
- **Bootstrapper-ul rulează în sesiunea utilizatorului țintă** (administratorul
  logat ca acel utilizator, sau un logon script GPO în context de utilizator).
  Instalarea e per-utilizator sub `%LOCALAPPDATA%`, pornire prin `HKCU\...\Run`,
  deci update fără elevare. (Nu suportăm instalare machine-wide ca SYSTEM în
  acest proiect.)
- **Re-rularea bootstrapper-ului creează o intrare nouă** (înscrierea nu e
  idempotentă). Agentul își păstrează tokenul, deci actualizările normale nu
  re-înscriu niciodată; o re-instalare creează un angajat nou pe care
  administratorul îl șterge. Simplu și previzibil.

## 8. Ce decide constructorul (lăsat deschis)

- Forma exactă a protocolului dintre agent și `Updater.exe` (argumente, marcaje
  de sincronizare), respectând contractul din 7.5.
- Structura exactă a folderelor versionate și curățarea backup-urilor vechi
  (ex. păstrează ultimele 2).
- Modul de citire a `AssemblyInformationalVersion` și comparația semver (poate
  folosi `System.Version` pentru `MAJOR.MINOR.PATCH`).
- Serializarea canonică a manifestului pentru semnătură (se semnează octeții
  `sha256`, deci serializarea JSON nu afectează verificarea).
- Detaliile `install-agent.ps1` (parametri, mesaje), respectând pașii din 7.4.
- Limitarea ratei/He pe `/enroll` (cel puțin jurnalizare; rate-limit opțional).

## 9. Riscuri și atenuări

| Risc | Atenuare |
|------|----------|
| Server compromis împinge cod rău | Semnătură cu cheie privată off-server; agentul verifică cu cheia publică înglobată |
| Pachet corupt la transfer | Verificare SHA-256 înainte de aplicare |
| Downgrade împins ca „latest" | Serverul respinge `version <= latest` la upload; agentul aplică doar `version > curent` |
| Actualizare care nu pornește | Rollback automat la backup după lipsa `started.ok` |
| Înscriere nedorită | Agent neinformat (nu colectează), cod rotabil, jurnalizare, ștergere ușoară |
| Cheia privată pierdută/furată | Ținută doar pe mașina de build; rotație = cheie publică nouă înglobată într-o versiune nouă livrată manual o dată |
| Secret de înscriere în URL | Interzis — secretul merge în corpul POST, niciodată în URL |

## 10. Livrabile (pentru plan)

1. Semnare în `publish.ps1` + generarea perechii de chei (one-time) + înglobarea
   cheii publice (agent și server).
2. `AgentPackage` (entitate + SchemaEnsurer) + endpointuri `manifest`/`package`
   + validare la upload.
3. Pagina `/Updates` (upload + listă + istoric).
4. `EnrollmentSecret` în Settings + endpoint `/enroll` + jurnalizare.
5. Verificarea versiunii + descărcare + verificare semnătură/hash în agent.
6. `Updater.exe` + aplicare + rollback + marcaj `started.ok`.
7. Raportarea versiunii agentului + afișarea în panou; versiunea în fereastra
   agentului.
8. `install-agent.ps1` (bootstrapper).
9. Documentație: `docs/INSTALARE.md` (rollout, rotația cheii, rotația codului de
   înscriere) + avertismente.

Fiecare livrabil este testabil independent (xUnit pentru server/logica de
versiune/semnătură; `Updater.exe` și `install-agent.ps1` au verificare manuală,
ca și hook-urile Windows din agentul actual).
