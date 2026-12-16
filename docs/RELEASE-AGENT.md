# Fluxul de release și semnare al agentului

> **Ramura de hardening:** validați CI și testarea pilot înainte de a publica. Dezinstalați/opriți agenții anteriori pentru a elimina vechea colectare locală. Distribuiți numai executabile construite din commitul revizuit, cu versiune cel puțin 1.1.0 și mai mare decât ultima versiune distribuită. Nu utilizați un pachet vechi sau bootstrapper-ul de instalare înainte de verificarea independentă a semnăturii.

Agentul se actualizează singur cu pachete **semnate**. Acest document descrie cum
construiești, semnezi și publici o versiune nouă, și cum o preiau agenții.

## 1. Cheile de semnare

- Algoritm: **RSA-2048 / SHA-256 (PKCS#1)**.
- **Cheia privată** `keys/agent-signing.key` (PEM PKCS#8): stă **doar pe mașina de
  build**, e în `.gitignore`, **nu se comite niciodată** și **nu ajunge pe server**.
- **Cheia publică** `keys/agent-signing.pub` (PEM): comisă în repo și **înglobată în
  agent** la compilare; cu ea verifică agentul semnătura fiecărui update.
- Perechea curentă din `keys/` este validă (cheia publică derivată din privată coincide
  cu `.pub` din repo). **Fă backup securizat al cheii private** — fără ea nu mai poți
  publica update-uri pe care agenții existenți să le accepte.

Generarea unei perechi noi (doar la configurare inițială sau la rotație):

```powershell
dotnet run --project src/SignTool -c Release -- genkey keys
```

## 2. Publicarea unei versiuni noi

1. Alege numărul de versiune (semver). Trebuie să fie **strict mai mare** decât cel
   curent — agentul refuză downgrade-ul.
2. Rulează scriptul de publicare (pe mașina de build, Windows):

   ```powershell
   .\scripts\publish.ps1 -Version 1.1.0
   ```

   Opțional:
   - `-SignKey <cale>` — altă cale pentru cheia privată (implicit `keys/agent-signing.key`).
   - `-CertThumbprint <amprentă>` — semnare Authenticode a `Agent.exe`/`Server.exe` (vezi §5).

3. Rezultă în `publish\`:
   - `agent-1.1.0.zip` — pachetul (`Agent.exe` + `Updater.exe`);
   - `agent-1.1.0.manifest.json` — manifestul semnat: `{ Version, Sha256, SignatureB64 }`.

   (Semnarea pachetului se face automat, prin `SignTool`. Dacă vrei să semnezi manual un
   zip existent: `dotnet run --project src/SignTool -c Release -- sign <zip> keys/agent-signing.key 1.1.0 <manifest.json>`.)

## 3. Distribuția prin panou

4. În panou → **Actualizări**: încarcă `agent-1.1.0.zip` **împreună cu**
   `agent-1.1.0.manifest.json`.
5. Serverul reține pachetul versionat și îl marchează drept „latest".

## 4. Ce fac agenții (automat)

La verificarea periodică, fiecare agent cere manifestul „latest". Dacă versiunea e mai
mare decât a lui:

1. descarcă pachetul;
2. verifică **SHA-256** și **semnătura** cu cheia publică înglobată — pachet nesemnat,
   semnat cu altă cheie sau alterat = **respins**;
3. aplică prin `Updater.exe`: backup → copiere peste (păstrând `agent.json` și coada
   locală) → repornire;
4. dacă noul agent nu scrie markerul `started.ok` în ~30 secunde, Updater face
   **rollback** la versiunea anterioară.

Fără downgrade, fără pași manuali pe PC-urile angajaților.

## 5. Cele două semnături — nu le confunda

| Semnătură | Rol | Obligatorie? |
|-----------|-----|--------------|
| **Pachet (RSA, acest document)** | Lanțul de încredere al auto-update-ului; fără ea agentul respinge update-ul | **Da** — o face `publish.ps1` automat |
| **Authenticode** (`-CertThumbprint`) | Semnează `Agent.exe`/`Server.exe` cu un certificat de code-signing, ca Smart App Control / SmartScreen să nu blocheze agentul la prima pornire | Opțională; necesită Windows SDK + certificat real |

## 6. Rotația cheii (dacă cheia privată e compromisă)

1. Generează o pereche nouă: `dotnet run --project src/SignTool -c Release -- genkey keys`.
2. Înlocuiește `keys/agent-signing.pub` în repo (commit) și recompilează agentul.
3. **Redistribuie o dată** agentul nou către toate PC-urile (prin înscriere/bootstrap),
   fiindcă agenții existenți au cheia publică veche înglobată și n-ar accepta pachete
   semnate cu noua cheie.
4. După ce toate PC-urile rulează agentul nou, update-urile ulterioare merg normal.
