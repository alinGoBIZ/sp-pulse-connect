# Brief pentru Codex — instalare server „SP Pulse Connect" pe VPS

**Context:** aplicație .NET 8 de monitorizare internă. Serverul (panou web ASP.NET
Core) rulează pe Ubuntu Server în spatele Caddy (TLS automat prin Let's Encrypt).
Tot ce-ți trebuie e în acest repo — citește și `docs/INSTALARE.md`, secțiunea
„Varianta Ubuntu Server".

**Repo:** `https://github.com/alinGoBIZ/sp-pulse-connect`
(dacă e privat, îți trebuie acces de citire: deploy key sau token.)

## Precondiții (verifică-le înainte)

- Mașină de build cu **.NET 8 SDK** (orice OS; publicarea `linux-x64` merge cross-platform).
- VPS **Ubuntu Server** cu acces `sudo`/root.
- Un **domeniu cu înregistrare DNS A → IP-ul VPS-ului**, propagată.
  Obligatoriu: Caddy cere certificat Let's Encrypt și eșuează fără DNS corect.
- Porturile **80** și **443** accesibile din internet pe VPS.

## 1. Clonează și compilează serverul (pe mașina de build)

```bash
git clone https://github.com/alinGoBIZ/sp-pulse-connect.git
cd sp-pulse-connect
dotnet publish src/Server -c Release -r linux-x64 --self-contained true -o publish/Server-linux
rm -f publish/Server-linux/appsettings.Development.json
cp deploy/sp-pulse-connect.service deploy/Caddyfile deploy/install-on-vps.sh publish/Server-linux/
cp deploy/appsettings.Production.sample.json publish/Server-linux/appsettings.Production.json
```

Pe Windows există și scurtătura `./scripts/publish-server-linux.ps1`, care face exact pașii de mai sus.

## 2. Copiază folderul pe VPS

```bash
scp -r publish/Server-linux UTILIZATOR@IP_VPS:/tmp/sp-pulse-connect
```

## 3. Rulează instalatorul pe VPS (ca root, din folderul copiat)

```bash
ssh UTILIZATOR@IP_VPS
cd /tmp/sp-pulse-connect
chmod +x install-on-vps.sh Server
sudo ./install-on-vps.sh --domain DOMENIUL_TAU --password 'PAROLA_ADMIN_PANOU'
```

Instalatorul face tot singur: utilizatorul de sistem `sp-pulse-connect`, folderele
`/opt/sp-pulse-connect` + `/var/lib/sp-pulse-connect`, hash-ul parolei,
`appsettings.Production.json`, serviciul systemd (pornit + activat la boot), Caddy
(reverse proxy + TLS) și regulile ufw pentru 80/443. E sigur de re-rulat
(actualizează binarul și repornește serviciul).

Argumente utile: `--domain` (obligatoriu), `--user` (implicit `admin`),
`--password` (dacă lipsește și terminalul e interactiv, o cere), `--dest`, `--data`.

## 4. Verifică

```bash
systemctl status sp-pulse-connect --no-pager
journalctl -u sp-pulse-connect -n 30 --no-pager
```

Apoi deschide `https://DOMENIUL_TAU` și autentifică-te cu `admin` + parola dată la `--password`.

## De reținut

- Parola de admin a panoului o alege operatorul (argumentul `--password`).
- Cheia privată de semnare **nu e în repo și nu-i trebuie** pentru instalarea
  serverului (e doar pentru semnarea pachetelor de auto-update ale agentului, pas
  separat, pe mașina de build — vezi `docs/INSTALARE.md`).
- Instalarea agentului pe PC-urile angajaților vine după ce serverul merge: în panou
  → Setări → pui un cod de înscriere, apoi pe fiecare PC rulezi
  `scripts/install-agent.ps1 -Server https://DOMENIUL_TAU -Secret <cod>`.
