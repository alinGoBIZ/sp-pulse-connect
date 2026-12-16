# Auto-înscriere + auto-actualizare agent — Plan de implementare

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Agentul se înscrie și se actualizează singur, cu pachete semnate, rollback la eșec, înscriere prin cod secret și publicare din panou.

**Architecture:** Serverul păstrează pachete de agent versionate și semnate + un manifest „latest". Agentul verifică versiunea la poll-ul existent, descarcă, verifică semnătura (cheie publică înglobată) + hash-ul, și aplică printr-un `Updater.exe` separat care face backup/rollback. PC-urile noi se înscriu cu un cod secret printr-un bootstrapper PowerShell.

**Tech Stack:** .NET 8, ASP.NET Core Razor Pages + minimal API, EF Core SQLite + SchemaEnsurer, WinForms (agent), System.Security.Cryptography (RSA-2048/SHA-256), xUnit.

**Spec:** docs/superpowers/specs/2026-12-16-agent-self-update-design.md

## Global Constraints

- .NET 8. Agent Windows-only (`net8.0-windows`, WinExe), livrat self-contained single-file `win-x64`.
- Fără dependențe NuGet noi de criptografie — doar `System.Security.Cryptography` (RSA-2048, SHA-256, semnătură PKCS#1).
- Server fără migrații EF: tabelele/coloanele noi se adaugă idempotent prin `SchemaEnsurer` la pornire; coloana non-nullable nouă primește `NOT NULL DEFAULT` (vezi SchemaEnsurer actual).
- Agent: autentificare Bearer; `agent.json` (ServerUrl, Token) lângă executabil; coadă/loguri în `%LOCALAPPDATA%\Monitorizare`.
- Non-stealth, informed-only: agenți noi `IsInformed = false`.
- Cheia privată de semnare **nu** se comite și **nu** ajunge pe server; cheia publică (`keys/agent-signing.pub`) se comite și se înglobează ca resursă în agent și server.
- Niciun secret în URL — codul de înscriere merge în corpul POST.
- Versiuni semver `MAJOR.MINOR.PATCH` via `System.Version`; fără downgrade (upload cere `version > latest`; agentul aplică doar `version > curent`).
- Build în `%TEMP%\monitorizare-build`. Instalare per-utilizator sub `%LOCALAPPDATA%`, update fără elevare, rollback la pornire eșuată.
- Text UI în română. Mesajele de commit se încheie cu `Co-Authored-By: Claude Opus 4.8 <noreply@anthropic.com>`.

## Review Focus

1. **Pachet falsificat/corupt** (octeți modificați, semnătură greșită, zip trunchiat) → respins înainte de aplicare; agentul rămâne pe versiunea veche. *(Task 7)*
2. **Downgrade/replay** (o versiune ≤ „latest" oferită ca nouă) → upload respins; agentul nu aplică niciodată ≤ curent. *(Task 3 + Task 7)*
3. **Înscriere cu `EnrollmentSecret` gol** (funcție dezactivată) → nu creează niciun angajat; cod greșit → 403; `machineName` gol → nume implicit. *(Task 5)*
4. **Actualizare cu date în coadă / `agent.json` prezent** → config + coada din `%LOCALAPPDATA%` supraviețuiesc înlocuirii fișierelor. *(Task 8)*
5. **Manifest fără niciun pachet publicat** → `204`, nu `500`; agentul tratează `204`/`404` fără să crape și reîncearcă la ciclul următor. *(Task 4 + Task 7)*

---

### Task 1: Primitive de semnare + DTO-uri (Shared)

**Files:**
- Create: `src/Shared/PackageSigning.cs`
- Modify: `src/Shared/ActivityDto.cs` (adaugă DTO-urile de update/enroll)
- Test: `tests/Tests/PackageSigningTests.cs`

**Interfaces:**
- Produces:
  - `static class PackageSigning` cu:
    - `string Sha256Hex(byte[] data)` (hex, litere mici)
    - `string Sign(byte[] data, RSA priv)` (base64 al `priv.SignData(data, SHA256, Pkcs1)`)
    - `bool Verify(byte[] data, string signatureB64, RSA pub)`
    - `(string PublicPem, string PrivatePem) GenerateKeyPairPem()`
    - `RSA LoadPublicKeyPem(string pem)`, `RSA LoadPrivateKeyPem(string pem)`
  - `record UpdateManifestDto(string Version, string Sha256, string SignatureB64)`
  - `record EnrollRequestDto(string Secret, string MachineName)`
  - `record EnrollResponseDto(string Token)`

- [ ] **Step 1: Write the failing test**

```csharp
public class PackageSigningTests
{
    [Fact]
    public void SignThenVerify_Roundtrips()
    {
        var (pub, priv) = PackageSigning.GenerateKeyPairPem();
        var data = new byte[] { 1, 2, 3, 4, 5 };
        var sig = PackageSigning.Sign(data, PackageSigning.LoadPrivateKeyPem(priv));
        Assert.True(PackageSigning.Verify(data, sig, PackageSigning.LoadPublicKeyPem(pub)));
    }

    [Fact]
    public void Verify_TamperedData_Fails()
    {
        var (pub, priv) = PackageSigning.GenerateKeyPairPem();
        var sig = PackageSigning.Sign(new byte[] { 1, 2, 3 }, PackageSigning.LoadPrivateKeyPem(priv));
        Assert.False(PackageSigning.Verify(new byte[] { 1, 2, 9 }, sig, PackageSigning.LoadPublicKeyPem(pub)));
    }

    [Fact]
    public void Sha256Hex_KnownVector()
    {
        // SHA-256 al șirului "abc" (vector standard).
        var hex = PackageSigning.Sha256Hex(System.Text.Encoding.ASCII.GetBytes("abc"));
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", hex);
    }
}
```

- [ ] **Step 2: Run to verify it fails** — Run: `dotnet test --filter FullyQualifiedName~PackageSigningTests` · Expected: FAIL (tip/metodă inexistentă).
- [ ] **Step 3: Implement `PackageSigning` and the DTOs.** RSA via `RSA.Create(2048)`; chei PEM prin `ExportRSAPublicKeyPem`/`ImportFromPem`. `Sign`/`Verify` cu `RSASignaturePadding.Pkcs1`.
- [ ] **Step 4: Run to verify it passes** — Expected: PASS.
- [ ] **Step 5: Commit** — `git commit -m "Update: primitive de semnare + DTO-uri (Shared)"`.

---

### Task 2: SignTool CLI + perechea de chei commisă

**Files:**
- Create: `src/SignTool/SignTool.csproj`, `src/SignTool/Program.cs`
- Create: `keys/agent-signing.pub` (cheia publică, commisă)
- Modify: `.gitignore` (ignoră `keys/agent-signing.key`), `Monitorizare.sln` (adaugă proiectul)
- Test: verificare manuală (CLI thin)

**Interfaces:**
- Consumes: `PackageSigning` (Task 1).
- Produces: executabil `SignTool` cu comenzile:
  - `genkey <dir>` → scrie `agent-signing.pub` + `agent-signing.key` în `<dir>`
  - `sign <zip> <privateKeyPem> <version> <outManifestJson>` → scrie `UpdateManifestDto` ca JSON

- [ ] **Step 1: Create `src/SignTool` (console, net8.0) referencing `src/Shared`.** `Program.cs` dispecerizează `genkey`/`sign` apelând `PackageSigning`.
- [ ] **Step 2: Generate the key pair** — Run: `dotnet run --project src/SignTool -- genkey keys` · Expected: apar `keys/agent-signing.pub` și `keys/agent-signing.key`.
- [ ] **Step 3: Add `keys/agent-signing.key` to `.gitignore`;** verifică `git status` nu arată cheia privată.
- [ ] **Step 4: Smoke-sign** — creează un zip oarecare, rulează `sign`, confirmă JSON cu `version`/`sha256`/`signatureB64` · Expected: manifest valid.
- [ ] **Step 5: Commit** (zip-ul de test NU se comite) — `git add src/SignTool keys/agent-signing.pub .gitignore Monitorizare.sln`.

---

### Task 3: Entitate `AgentPackage` + `UpdateService`

**Files:**
- Modify: `src/Server/Data/Entities.cs`, `src/Server/Data/AppDb.cs`
- Create: `src/Server/Updates/UpdateService.cs`, `src/Server/Updates/ServerKeys.cs`
- Test: `tests/Tests/UpdateServiceTests.cs`

**Interfaces:**
- Consumes: `PackageSigning`, `UpdateManifestDto` (Task 1); `keys/agent-signing.pub` înglobat ca resursă în Server.
- Produces:
  - `class AgentPackage { int Id; string Version; string Sha256; string SignatureB64; string FilePath; DateTime UploadedUtc; }`
  - `static class ServerKeys { RSA PublicKey(); }` (încarcă cheia publică înglobată)
  - `class UpdateService(AppDb db, IConfiguration cfg)` cu:
    - `Task<AgentPackage?> LatestAsync()` (versiunea semver maximă)
    - `Task<(bool Ok, string? Error)> AddPackageAsync(byte[] zip, UpdateManifestDto m)` — validează `Sha256Hex(zip)==m.Sha256`, `Verify(zip, m.SignatureB64, pub)`, și `CompareVersions(m.Version, latest) > 0`; scrie zip în `StorageRoot/updates/` și rândul în DB
    - `static int CompareVersions(string a, string b)` (via `System.Version`)

- [ ] **Step 1: Write the failing test**

```csharp
public class UpdateServiceTests
{
    [Fact]
    public async Task AddPackage_ValidSigned_StoredAndLatest()
    {
        var (db, conn) = TestDb.Create(); using var _ = conn;
        var (zip, m) = TestPackages.Signed("1.0.0");           // helper: zip + manifest semnat cu cheia de test
        var svc = TestPackages.Service(db);                     // UpdateService cu cheia publică de test
        var (ok, err) = await svc.AddPackageAsync(zip, m);
        Assert.True(ok, err);
        Assert.Equal("1.0.0", (await svc.LatestAsync())!.Version);
    }

    [Fact]
    public async Task AddPackage_TamperedZip_Rejected()
    {
        var (db, conn) = TestDb.Create(); using var _ = conn;
        var (zip, m) = TestPackages.Signed("1.0.0");
        zip[0] ^= 0xFF;                                         // strică octeții
        var (ok, _) = await TestPackages.Service(db).AddPackageAsync(zip, m);
        Assert.False(ok);
    }

    [Fact]
    public async Task AddPackage_NotNewerThanLatest_Rejected()
    {
        var (db, conn) = TestDb.Create(); using var _ = conn;
        var svc = TestPackages.Service(db);
        await svc.AddPackageAsync(TestPackages.Signed("2.0.0").Zip, TestPackages.Signed("2.0.0").Manifest);
        var (ok, _) = await svc.AddPackageAsync(TestPackages.Signed("1.5.0").Zip, TestPackages.Signed("1.5.0").Manifest);
        Assert.False(ok);
    }

    [Theory]
    [InlineData("1.0.1", "1.0.0", 1)]
    [InlineData("1.0.0", "1.0.0", 0)]
    [InlineData("1.2.0", "1.10.0", -1)]
    public void CompareVersions_Semver(string a, string b, int sign) =>
        Assert.Equal(sign, Math.Sign(UpdateService.CompareVersions(a, b)));
}
```

- [ ] **Step 2: Add a `TestPackages` helper** in `tests/Tests/` — generează o pereche de chei o dată, construiește un zip minim în memorie, îl semnează, și creează un `UpdateService` cu acea cheie publică (prin injectarea cheii în `ServerKeys`/un constructor de test). `Signed(version)` întoarce `(byte[] Zip, UpdateManifestDto Manifest)`.
- [ ] **Step 3: Run to verify it fails** — Expected: FAIL.
- [ ] **Step 4: Implement `AgentPackage`, DbSet, `ServerKeys`, `UpdateService`.** Adaugă tabela prin SchemaEnsurer (rulează automat). Pentru testabilitate, `UpdateService` ia cheia publică dintr-un seam (ex. `Func<RSA>` cu default `ServerKeys.PublicKey`).
- [ ] **Step 5: Run to verify it passes** — Expected: PASS.
- [ ] **Step 6: Commit** — `git commit -m "Update: AgentPackage + UpdateService (validare semnatura + no-downgrade)"`.

---

### Task 4: Endpointuri update + raportarea versiunii agentului

**Files:**
- Modify: `src/Server/Api/AgentEndpoints.cs`, `src/Server/Data/Entities.cs` (`Employee.AgentVersion` string?), `src/Server/Program.cs` (înregistrează `UpdateService`)
- Test: `tests/Tests/UpdateEndpointTests.cs`

**Interfaces:**
- Consumes: `UpdateService` (Task 3); autentificarea Bearer existentă (`AuthenticateAsync`).
- Produces:
  - `GET /api/agent/update/manifest` → `UpdateManifestDto` (200) sau `204` dacă nu există pachet
  - `GET /api/agent/update/package?version=<v>` → octeții zip (200) sau `404`
  - `AuthenticateAsync` setează `emp.AgentVersion` din antetul `X-Agent-Version` când e prezent

- [ ] **Step 1: Write the failing test**

```csharp
[Fact] public async Task Manifest_NoPackage_Returns204() { /* client agent autentificat → GET manifest → 204 */ }

[Fact] public async Task Manifest_AfterUpload_ReturnsLatest() { /* adaugă pachet 1.0.0 prin UpdateService → GET → 200 cu Version=1.0.0 */ }

[Fact] public async Task Package_UnknownVersion_Returns404() { /* GET package?version=9.9.9 → 404 */ }

[Fact] public async Task AgentVersionHeader_IsRecorded()
{
    // POST /api/agent/activity (sau /config) cu antetul X-Agent-Version: 1.4.0
    // → angajatul are AgentVersion == "1.4.0"
}
```

- [ ] **Step 2: Run to verify it fails** — Expected: FAIL (404 rute inexistente).
- [ ] **Step 3: Implement the endpoints** în `AgentEndpoints.cs` și citirea antetului în `AuthenticateAsync`. Returnează `Results.NoContent()` când `LatestAsync()` e null.
- [ ] **Step 4: Run to verify it passes** — Expected: PASS.
- [ ] **Step 5: Commit** — `git commit -m "Update: endpointuri manifest/package + raportare versiune agent"`.

---

### Task 5: Înscrierea (EnrollmentSecret + /enroll)

**Files:**
- Modify: `src/Server/Data/Entities.cs` (`Settings.EnrollmentSecret` string, default `""`), `src/Server/Api/AgentEndpoints.cs`, `src/Server/Pages/Settings.cshtml(.cs)`
- Test: `tests/Tests/EnrollTests.cs`

**Interfaces:**
- Consumes: `EnrollRequestDto`, `EnrollResponseDto` (Task 1).
- Produces: `POST /api/agent/enroll` (fără Bearer): dacă `Settings.EnrollmentSecret` e ne-gol și egal cu `req.Secret` → creează `Employee { Name = req.MachineName (sau "PC nou" dacă gol), IsInformed = false, AgentToken = Guid.NewGuid().ToString("N") }`, întoarce `{ token }`; altfel `403`. Jurnalizează (ILogger) înscrierea.

- [ ] **Step 1: Write the failing test**

```csharp
[Fact] public async Task Enroll_CorrectSecret_CreatesNotInformedEmployee()
{
    // setează EnrollmentSecret="s3cret"; POST /enroll {secret:"s3cret", machineName:"PC-01"}
    // → 200 cu token ne-gol; angajatul "PC-01" există, IsInformed==false
}

[Fact] public async Task Enroll_EmptySecretSetting_AlwaysForbidden()
{
    // EnrollmentSecret=""; POST /enroll {secret:"", machineName:"X"} → 403; niciun angajat creat
}

[Fact] public async Task Enroll_WrongSecret_Forbidden()
{
    // EnrollmentSecret="s3cret"; POST {secret:"nope"} → 403
}

[Fact] public async Task Enroll_BlankMachineName_GetsDefaultName()
{
    // {secret ok, machineName:""} → angajatul are un nume implicit ne-gol
}
```

- [ ] **Step 2: Run to verify it fails** — Expected: FAIL.
- [ ] **Step 3: Implement** coloana `EnrollmentSecret` (SchemaEnsurer: `NOT NULL DEFAULT ''`), endpointul `/enroll`, și câmpul în `/Settings` (input + text că e rotabil, gol = dezactivat).
- [ ] **Step 4: Run to verify it passes** — Expected: PASS.
- [ ] **Step 5: Commit** — `git commit -m "Update: inscriere agent prin cod secret (/enroll + Setari)"`.

---

### Task 6: Pagina „Actualizări" + link meniu

**Files:**
- Create: `src/Server/Pages/Updates.cshtml`, `src/Server/Pages/Updates.cshtml.cs`
- Modify: `src/Server/Pages/Shared/_Sidebar.cshtml`, `src/Server/Program.cs` (limită de upload pentru pagină)
- Test: `tests/Tests/UpdatesPageTests.cs`

**Interfaces:**
- Consumes: `UpdateService.AddPackageAsync`/`LatestAsync` (Task 3); angajați cu `AgentVersion` (Task 4).
- Produces: `/Updates` (cookie auth) — form de upload (`zip` + `manifest.json`), listă de versiuni publicate cu „latest", și o secțiune cu versiunea raportată per angajat.

- [ ] **Step 1: Write the failing test**

```csharp
[Fact] public async Task Upload_ValidPackage_AppearsAsLatest()
{
    // login; POST multipart la /Updates cu zip + manifest semnate (via TestPackages)
    // → GET /Updates conține versiunea; UpdateService.LatestAsync() == acea versiune
}

[Fact] public async Task Upload_BadSignature_ShowsErrorNoStore()
{
    // zip modificat → pagina arată eroare; LatestAsync() rămâne null
}
```

- [ ] **Step 2: Run to verify it fails** — Expected: FAIL.
- [ ] **Step 3: Implement** pagina (upload → `AddPackageAsync`, mesaj succes/eroare), lista, și linkul „Actualizări" în `_Sidebar.cshtml`. Setează `RequestSizeLimit` adecvat (≥150 MB) pe handler.
- [ ] **Step 4: Run to verify it passes** — Expected: PASS.
- [ ] **Step 5: Commit** — `git commit -m "Update: pagina Actualizari (upload + lista versiuni)"`.

---

### Task 7: Versiune + client update + verificare (agent)

**Files:**
- Create: `src/Agent/Update/VersionInfo.cs`, `src/Agent/Update/UpdateClient.cs`, `src/Agent/Update/UpdateInstaller.cs`, `src/Agent/Update/AgentKeys.cs`
- Modify: `src/Agent/Agent.csproj` (`<AssemblyInformationalVersion>`, înglobează `keys/agent-signing.pub`), `src/Agent/Upload/Uploader.cs` (antet `X-Agent-Version`)
- Test: `tests/Tests/VersionInfoTests.cs`, `tests/Tests/UpdateInstallerTests.cs`

**Interfaces:**
- Consumes: `PackageSigning`, `UpdateManifestDto` (Task 1); endpointurile (Task 4).
- Produces:
  - `static class VersionInfo { string Current { get; } bool IsNewer(string candidate, string current); }`
  - `static class AgentKeys { RSA PublicKey(); }` (cheia publică înglobată în agent)
  - `class UpdateClient(HttpClient http)` → `Task<UpdateManifestDto?> GetManifestAsync()`, `Task<byte[]?> DownloadAsync(string version)`
  - `class UpdateInstaller` → `bool TryVerify(byte[] zip, UpdateManifestDto m, RSA pub)` (semnătură + `Sha256Hex` == `m.Sha256`)

- [ ] **Step 1: Write the failing test**

```csharp
public class VersionInfoTests
{
    [Theory]
    [InlineData("1.0.1", "1.0.0", true)]
    [InlineData("1.0.0", "1.0.0", false)]
    [InlineData("1.2.0", "1.10.0", false)]
    public void IsNewer_Semver(string c, string cur, bool exp) =>
        Assert.Equal(exp, VersionInfo.IsNewer(c, cur));
}

public class UpdateInstallerTests
{
    [Fact] public void TryVerify_GoodPackage_True()
    {
        var (pub, priv) = PackageSigning.GenerateKeyPairPem();
        var zip = new byte[] { 9, 8, 7 };
        var m = new UpdateManifestDto("1.0.0", PackageSigning.Sha256Hex(zip),
            PackageSigning.Sign(zip, PackageSigning.LoadPrivateKeyPem(priv)));
        Assert.True(new UpdateInstaller().TryVerify(zip, m, PackageSigning.LoadPublicKeyPem(pub)));
    }

    [Fact] public void TryVerify_TamperedZip_False()
    {
        var (pub, priv) = PackageSigning.GenerateKeyPairPem();
        var zip = new byte[] { 9, 8, 7 };
        var m = new UpdateManifestDto("1.0.0", PackageSigning.Sha256Hex(zip),
            PackageSigning.Sign(zip, PackageSigning.LoadPrivateKeyPem(priv)));
        Assert.False(new UpdateInstaller().TryVerify(new byte[] { 9, 8, 6 }, m, PackageSigning.LoadPublicKeyPem(pub)));
    }
}
```

- [ ] **Step 2: Run to verify it fails** — Expected: FAIL.
- [ ] **Step 3: Implement** `VersionInfo` (citește `AssemblyInformationalVersion`, compară cu `System.Version`), `AgentKeys`, `UpdateClient`, `UpdateInstaller.TryVerify`; adaugă antetul `X-Agent-Version` în `Uploader`. Setează `<AssemblyInformationalVersion>` în csproj.
- [ ] **Step 4: Run to verify it passes** — Expected: PASS.
- [ ] **Step 5: Commit** — `git commit -m "Update: agent verifica versiunea + descarca + valideaza pachetul"`.

---

### Task 8: `Updater.exe` (aplicare + rollback) + declanșare din agent

**Files:**
- Create: `src/Updater/Updater.csproj`, `src/Updater/Program.cs`, `src/Updater/UpdatePlan.cs`
- Modify: `src/Agent/TrayApp.cs` (pe tick: verifică manifest → dacă e mai nou, extrage în staging și lansează Updater; scrie `started.ok` la pornire reușită), `Monitorizare.sln`
- Test: `tests/Tests/UpdaterTests.cs`

**Interfaces:**
- Consumes: `UpdateClient`, `UpdateInstaller`, `VersionInfo` (Task 7).
- Produces:
  - `src/Updater/UpdatePlan.cs`: `static class UpdatePlan` cu funcția pură de decizie rollback:
    `bool ShouldRollback(bool startedOkSeen, TimeSpan waited, TimeSpan timeout)` (= `!startedOkSeen && waited >= timeout`)
  - `Updater.exe`: argumente `--current <dir> --staging <dir> --backup <dir> --exe <path> --marker <path>`; așteaptă ieșirea agentului, backup → copiere (păstrează `agent.json`) → repornire → rollback dacă nu apare `--marker` în 30 s.
  - Agent: `TrayApp` apelează fluxul pe tick.

- [ ] **Step 1: Write the failing test**

```csharp
public class UpdaterTests
{
    [Theory]
    [InlineData(true, 5, 30, false)]   // started.ok văzut → fără rollback
    [InlineData(false, 30, 30, true)]  // fără marcaj la timeout → rollback
    [InlineData(false, 10, 30, false)] // încă așteptăm
    public void ShouldRollback_Logic(bool seen, int waitedS, int timeoutS, bool exp) =>
        Assert.Equal(exp, UpdatePlan.ShouldRollback(seen, TimeSpan.FromSeconds(waitedS), TimeSpan.FromSeconds(timeoutS)));
}
```

- [ ] **Step 2: Run to verify it fails** — Expected: FAIL.
- [ ] **Step 3: Implement** `UpdatePlan.ShouldRollback` (pur, testat), apoi `Updater.exe` în jurul lui (I/O de fișiere, așteptare proces — verificat manual), și declanșarea din `TrayApp` + scrierea `started.ok`. `Updater.exe` se copiază într-un folder temporar înainte de a fi lansat (să nu fie blocat). Păstrează `agent.json` și folderul de date.
- [ ] **Step 4: Run to verify it passes** — Expected: PASS (testul de logică).
- [ ] **Step 5: Commit** — `git commit -m "Update: Updater.exe (aplicare + rollback) + declansare din agent"`.

**Verificare manuală (în secțiunea de finalizare):** pe o mașină Windows, publică v1 → v2, confirmă auto-update + păstrarea `agent.json` + rollback când v2 e intenționat stricat.

---

### Task 9: Bootstrapper + `publish.ps1` (împachetare semnată)

**Files:**
- Create: `scripts/install-agent.ps1`
- Modify: `publish.ps1`
- Test: verificare manuală (script + build)

**Interfaces:**
- Consumes: `/enroll` (Task 5), `/update/package` (Task 4), `SignTool` (Task 2), `Updater.exe` (Task 8).
- Produces:
  - `install-agent.ps1 -Server <url> -Secret <cod>`: `POST /enroll` → token; `GET /update/package` (latest) cu Bearer → zip; extrage în `%LOCALAPPDATA%\Monitorizare\app`; scrie `agent.json`; setează `HKCU\...\Run`; pornește agentul.
  - `publish.ps1`: publică agentul self-contained single-file `win-x64` + `Updater.exe`, le împachetează `agent-<v>.zip`, apoi `SignTool sign ... agent-<v>.manifest.json`.

- [ ] **Step 1:** Extinde `publish.ps1` — publish agent (`-r win-x64 --self-contained -p:PublishSingleFile=true`) + Updater, zip, apel `SignTool sign` cu cheia privată din `keys/`.
- [ ] **Step 2: Run `publish.ps1`** — Expected: exit 0; apar `agent-<v>.zip` + `agent-<v>.manifest.json`.
- [ ] **Step 3: Write `install-agent.ps1`** cu pașii de mai sus; parametri obligatorii `-Server`, `-Secret`.
- [ ] **Step 4: Verificare manuală** — publică v1 în panou, rulează `install-agent.ps1` pe o mașină de test → agentul apare neinformat, raportează versiunea.
- [ ] **Step 5: Commit** — `git commit -m "Update: bootstrapper install-agent.ps1 + publish.ps1 semnat"`.

---

### Task 10: Documentație + versiunea în agent

**Files:**
- Modify: `docs/INSTALARE.md`, `src/Agent/MyDataForm.cs` (sau „Despre") pentru afișarea versiunii
- Test: verificare manuală/vizuală

**Interfaces:**
- Consumes: `VersionInfo.Current` (Task 7).

- [ ] **Step 1:** Adaugă în `docs/INSTALARE.md`: rollout cu `install-agent.ps1`, publicarea unei versiuni prin „Actualizări", rotația codului de înscriere, rotația cheii de semnare (cheie publică nouă înglobată → livrată manual o dată), și păstrarea cheii private offline.
- [ ] **Step 2:** Afișează `VersionInfo.Current` în fereastra agentului („Ce se colectează"/„Despre").
- [ ] **Step 3: Verificare vizuală** — fereastra agentului arată versiunea.
- [ ] **Step 4: Commit** — `git commit -m "Update: documentatie rollout + versiune in fereastra agentului"`.

---

## Finalizare

- Rulează suita completă: `dotnet test` · Expected: toate verzi.
- Rulează `publish.ps1` · Expected: exit 0, `Server.exe` + `agent-<v>.zip` + manifest.
- Verificare manuală Windows (Task 8/9): rollout pe un PC de test, auto-update v1→v2, rollback pe v2 stricat, păstrarea `agent.json` + coadă.
- Recenzie finală a întregii ramuri (reviewer proaspăt, model capabil), cu accent pe Review Focus 1–5.
