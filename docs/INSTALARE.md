# Instalare — SP Pulse Connect

Aplicația are două părți:

- **Serverul** (panoul managerului + baza de date) — pe un singur calculator, pornit tot timpul.
- **Agentul** — pe fiecare calculator de angajat; trimite datele la server.

## 1. Construirea pachetelor

Pe calculatorul de dezvoltare, din folderul proiectului:

```powershell
.\scripts\publish.ps1
```

Rezultă `publish\Server` și `publish\Agent`.

## 2. Serverul

Serverul rulează la fel pe Linux sau Windows. **Recomandat: Ubuntu Server** (mai ieftin, HTTPS automat). Varianta Windows e mai jos.

### Varianta Ubuntu Server (recomandat)

Pe un VPS cu **Ubuntu Server 24.04 LTS**, în spatele unui reverse-proxy **Caddy** care termină TLS (certificat Let's Encrypt gratuit, reînnoit automat). Serverul ascultă doar pe `127.0.0.1:5080`; din afară se ajunge la el doar prin HTTPS, prin Caddy. Un singur script face toată instalarea.

**Înainte:** cumpărați un domeniu (sau subdomeniu) și adăugați-i o înregistrare DNS **A** (și **AAAA** dacă aveți IPv6) spre IP-ul VPS-ului. Deschideți porturile **80** și **443** în firewall-ul providerului (Caddy are nevoie de ele pentru certificat).

1. Pe calculatorul de dezvoltare (Windows), construiți pachetul Linux:

   ```powershell
   .\scripts\publish-server-linux.ps1
   ```

   Rezultă `publish\Server-linux` (binarul `Server` + scriptul `install-on-vps.sh` + șabloanele de deployment).
2. Copiați folderul pe VPS, de ex. cu `scp`:

   ```powershell
   scp -r .\publish\Server-linux user@vps:/tmp/sp-pulse-connect
   ```

3. Pe VPS, rulați instalatorul unic (ca root), cu domeniul vostru:

   ```bash
   cd /tmp/sp-pulse-connect && chmod +x install-on-vps.sh
   sudo ./install-on-vps.sh --domain pulse.exemplu.ro
   ```

   Vă cere parola de administrator, apoi face tot: utilizator de sistem, folderele în `/opt/sp-pulse-connect` + `/var/lib/sp-pulse-connect`, `appsettings.Production.json`, serviciul systemd (pornit și activat la boot), instalarea și configurarea Caddy (HTTPS), regulile ufw. Parola o puteți da și neinteractiv cu `--password '...'`. Scriptul e sigur de re-rulat (actualizează binarul și repornește).
4. Deschideți `https://pulse.exemplu.ro` și autentificați-vă.

În agent (`install-agent.ps1`), folosiți `https://pulse.exemplu.ro` ca server — **fără port** (443 e implicit pentru HTTPS).

> **Actualizarea serverului** mai târziu: re-publicați (`publish-server-linux.ps1`), copiați folderul pe VPS și rulați din nou `install-on-vps.sh` cu același domeniu. Datele din `/var/lib/sp-pulse-connect` rămân neatinse.

#### Instalare într-o singură comandă (din GitHub Release)

În loc de `scp` + script manual, puteți publica serverul ca **GitHub Release** și instala VPS-ul cu o singură comandă.

**O singură dată, pe calculatorul de dezvoltare** (necesită un repo GitHub și `gh` autentificat):

```powershell
git remote add origin https://github.com/OWNER/REPO.git   # dacă nu există deja
git push -u origin master
gh auth login
.\scripts\release-server-linux.ps1 -Version v1.0.0
```

Scriptul construiește pachetul Linux, îl arhivează și îl urcă în Release-ul `v1.0.0`.

**Pe VPS (Ubuntu), o singură comandă** — dacă repo-ul e **public**:

```bash
curl -fsSL https://raw.githubusercontent.com/OWNER/REPO/master/deploy/bootstrap-vps.sh \
  | sudo bash -s -- --repo OWNER/REPO --domain pulse.exemplu.ro
```

Dacă repo-ul e **privat**, creați un token fin (GitHub → Settings → Developer settings → Fine-grained tokens, doar *Contents: Read-only* pe acest repo) și folosiți-l atât la descărcarea scriptului, cât și la asset:

```bash
TOKEN=github_pat_...
curl -fsSL -H "Authorization: Bearer $TOKEN" -H "Accept: application/vnd.github.raw" \
  https://api.github.com/repos/OWNER/REPO/contents/deploy/bootstrap-vps.sh \
  | sudo bash -s -- --repo OWNER/REPO --token "$TOKEN" --domain pulse.exemplu.ro
```

Bootstrap-ul descarcă pachetul din Release, îl dezarhivează și rulează `install-on-vps.sh` (același instalator). Pentru o versiune anume adăugați `--version v1.1.0` (implicit `latest`). La actualizări: publicați un Release nou și rulați din nou aceeași comandă pe VPS.

### Varianta Windows

1. Copiați `publish\Server` pe calculatorul-server, de ex. în `C:\SPPulseConnect`.
2. Alegeți parola de administrator și generați-i hash-ul:

   ```powershell
   C:\SPPulseConnect\Server.exe hash-password "parola-voastra"
   ```

3. Puneți utilizatorul și hash-ul în `C:\SPPulseConnect\appsettings.json`:

   ```json
   "Admin": { "User": "admin", "PasswordHash": "<hash-ul afișat>" },
   "Storage": { "Root": "C:\\SPPulseConnect\\data" },
   "Urls": "http://0.0.0.0:5080"
   ```

4. Permiteți portul în firewall și instalați serverul ca serviciu Windows (PowerShell ca Administrator):

   ```powershell
   New-NetFirewallRule -DisplayName "SP Pulse Connect" -Direction Inbound -Protocol TCP -LocalPort 5080 -Action Allow
   sc.exe create SPPulseConnect binPath= "C:\SPPulseConnect\Server.exe" start= auto
   sc.exe start SPPulseConnect
   ```

5. Deschideți `http://<calculator-server>:5080` și autentificați-vă.

> **HTTPS:** în rețeaua internă HTTP e acceptabil pentru început, dar tokenurile agenților și parola circulă necriptat.
> Pentru acces din afara biroului folosiți obligatoriu HTTPS (un certificat pe server sau un reverse proxy).

Datele (baza `sp-pulse-connect.db` și capturile) stau în folderul din `Storage:Root`. Faceți backup periodic la el.

## 3. Pentru fiecare angajat (înscriere prin cod secret)

Agentul se **înscrie singur** cu un cod secret și își descarcă singur ultima versiune de la server — nu trebuie să copiați `Agent.exe` pe fiecare calculator.

1. **O singură dată**, în panou → **Setări** → **Înscrierea PC-urilor noi**: puneți un cod secret și salvați. (Câmp gol = înscrierea e dezactivată.)
2. **O singură dată**, publicați o versiune de agent (vezi secțiunea 5 → **Actualizări**).
3. **Informarea.** Angajatul primește și semnează informarea privind monitorizarea (model mai jos).
4. Pe calculatorul angajatului, logat ca **el** (nu ca administrator), în PowerShell:

   ```powershell
   .\install-agent.ps1 -Server http://<calculator-server>:5080 -Secret <codul din Setări>
   ```

   Scriptul se înscrie (primește un token), descarcă ultima versiune, o instalează în `%LOCALAPPDATA%\SPPulseConnect\app`, scrie `agent.json`, pornește agentul și îl setează să pornească la logare (`HKCU\...\Run`). Fără drepturi de administrator, fără elevare.
5. În panou, angajatul apare automat ca **NEINFORMAT**. Apăsați **Informat** doar după ce a semnat informarea — până atunci serverul îi refuză datele.

Angajatul vede iconița în bara de lângă ceas. Cu dublu-clic deschide „Ce se colectează despre mine”; fereastra arată și versiunea agentului.

## 4. Semnarea agentului

Pe calculatoarele cu **Smart App Control** pornit, Windows blochează programele nesemnate.
`check-sac.ps1` (rulat automat de `install-agent.ps1`) spune dacă e cazul.

Variante:

- **Microsoft Trusted Signing** — serviciu Azure, aprox. 10 $/lună (verificați prețul și condițiile de eligibilitate actuale).
- **Certificat de semnare a codului** (OV) de la un furnizor (Sectigo, DigiCert etc.), câteva sute de euro pe an.

Cu un certificat instalat în Windows:

```powershell
.\scripts\publish.ps1 -CertThumbprint <amprenta certificatului>
```

Dacă calculatoarele sunt administrate prin Intune sau domeniu, IT-ul poate permite agentul și printr-o regulă.

## 5. Actualizări și rotația cheilor

### Publicarea unei versiuni noi

1. Măriți versiunea și construiți pachetul semnat (cheia privată stă offline — vezi mai jos):

   ```powershell
   .\scripts\publish.ps1 -Version 1.1.0 -SignKey <cale\agent-signing.key>
   ```

   Rezultă `publish\agent-1.1.0.zip` + `publish\agent-1.1.0.manifest.json`.
2. În panou → **Actualizări** → încărcați cele două fișiere (`.zip` și `.json`). Serverul verifică hash-ul și semnătura și refuză o versiune care nu e mai nouă decât „latest”.
3. Agenții observă noua versiune la următorul ciclu (max. 10 minute), o descarcă, verifică semnătura + hash-ul cu cheia publică înglobată, și o aplică printr-un `Updater.exe` separat. Dacă noul agent nu pornește în 30 s, updaterul **revine automat** la versiunea anterioară. `agent.json` și coada locală din `%LOCALAPPDATA%` supraviețuiesc actualizării.

Versiunile sunt **semver** (`MAJOR.MINOR.PATCH`); nu se poate publica sau aplica o versiune ≤ cea curentă.

### Rotația codului de înscriere

Schimbați codul în **Setări** → **Înscrierea PC-urilor noi** oricând. Codul vechi devine imediat invalid; instalările deja făcute nu sunt afectate (folosesc tokenul lor). Goliți câmpul ca să dezactivați complet înscrierea.

### Rotația cheii de semnare

Cheia publică e înglobată în agent **și** în server. Ca s-o schimbați:

1. Generați o pereche nouă: `dotnet run --project src/SignTool -- genkey keys` (suprascrie `keys/agent-signing.pub` + `keys/agent-signing.key`).
2. Reconstruiți și redistribuiți agentul **o singură dată** cu cheia publică nouă (instalare manuală, ca la prima dată) — altfel agenții vechi vor respinge pachetele semnate cu cheia nouă.
3. De aici înainte, semnați pachetele cu noua cheie privată.

### Cheia privată stă offline

`keys/agent-signing.key` **nu** se comite (e în `.gitignore`) și **nu** ajunge niciodată pe server. Păstrați-o pe un suport offline (ex. stick criptat). Dacă e pierdută, nu mai puteți publica actualizări până nu rotiți cheia (pașii de mai sus). Dacă e compromisă, rotiți-o imediat. Serverul are doar cheia **publică**, deci nici măcar un server spart nu poate semna un pachet fals.

## 6. Ce colectează și ce nu

| Colectează | Nu colectează |
|---|---|
| Numele aplicației și titlul ferestrei active | Tastele apăsate |
| Perioadele de inactivitate (peste pragul setat) | Conținutul e-mailurilor, mesajelor, documentelor |
| Capturi de ecran — doar dacă sunt activate în Setări, cu notificare | Nimic când agentul nu rulează / angajatul nu e informat |

Datele mai vechi de 90 de zile se șterg automat.

## 7. Model de informare a angajaților

> **De verificat cu un jurist înainte de folosire.** Legea 190/2018 (art. 5) și GDPR cer, printre altele: un interes
> legitim care prevalează, informarea prealabilă completă, consultarea sindicatului/reprezentanților salariaților,
> încercarea unor metode mai puțin intruzive înainte și o durată de stocare proporțională (max. 30 de zile, cu excepții
> justificate). Perioada implicită de 90 de zile din aplicație trebuie confirmată sau redusă de jurist.

---

**Informare privind monitorizarea activității pe calculatorul de serviciu**

Subscrisa [Firma], cu sediul în [...], vă informează că, începând cu data de [...], pe calculatorul de serviciu
alocat dumneavoastră va funcționa un program de monitorizare a activității.

**Scopul:** [de ex. organizarea și evaluarea încărcării cu sarcini, protecția datelor firmei].

**Ce date se colectează:** numele aplicației și titlul ferestrei active; intervalele de activitate și inactivitate;
[dacă e cazul: capturi de ecran la fiecare N minute, cu notificare prealabilă].

**Ce NU se colectează:** conținutul e-mailurilor, mesajelor sau documentelor. Tastele apăsate **nu** se
înregistrează decât dacă funcția este activată explicit de angajator (oprită implicit — vezi avertismentul
juridic de mai jos).

**Cine are acces:** [funcția persoanei/persoanelor].

**Cât timp se păstrează:** [...] zile, apoi datele se șterg automat.

**Drepturile dumneavoastră:** acces la date, rectificare, ștergere, restricționare, opoziție și plângere la ANSPDCP.
Puteți vedea oricând ce date au fost trimise din iconița programului („Ce se colectează despre mine”).

Contact: [persoană/responsabil cu protecția datelor].

Am luat la cunoștință,
Nume: ______________  Semnătura: ______________  Data: __________

---

## ⚠️ Înregistrarea tastelor — avertisment juridic important

Aplicația poate înregistra **textul tastat** (keylogging). Această funcție este **oprită implicit**
și nu trebuie activată fără o analiză juridică.

**Riscul juridic (UE / România):**
- Înregistrarea tastelor este una dintre cele mai intruzive forme de monitorizare. Conform GDPR
  (principiul proporționalității, art. 5) și Legii nr. 190/2018, în raporturile de muncă ea este, în
  general, **disproporționată** și, în multe situații, **ilegală**. Autoritatea de supraveghere
  (ANSPDCP) a sancționat angajatori pentru monitorizare excesivă.
- Activarea ei fără temei solid vă expune la **amenzi** și la **plângeri** ale angajaților.

**Înainte de a activa această funcție, obligatoriu:**
1. Obțineți **aprobarea scrisă a unui jurist / DPO**, cu o evaluare a impactului asupra protecției
   datelor (DPIA) care justifică necesitatea și proporționalitatea.
2. Informați **explicit și în scris** fiecare angajat vizat (funcția apare în informarea de mai sus
   și în fereastra „Ce se colectează despre mine”). Colectarea pornește **doar** pentru angajații
   marcați „Informat”.
3. Stabiliți un temei legal clar și limitați strict scopul, durata și accesul.

**Măsuri tehnice deja incluse:**
- Managerii de parole (KeePass, 1Password, Bitwarden) și paginile al căror titlu conține „bancă/bank/parolă”
  sunt **excluse automat** — textul tastat în ele nu este înregistrat și nu părăsește calculatorul.
- Agentul arată angajatului, în timp real, textul înregistrat („Ce se colectează despre mine”).
- Datele se șterg automat după 90 de zile.

> Dacă nu aveți aprobare juridică, **nu activați** înregistrarea tastelor din pagina Setări.
