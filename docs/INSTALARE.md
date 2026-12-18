# Instalare — SP Pulse Connect (versiunea întărită)

## Varianta Ubuntu Server

Serverul ASP.NET Core/.NET 10 LTS rulează pe Ubuntu 24.04 LTS, x86-64, prin systemd și Caddy. Agentul Windows 1.1.0 este separat. .NET 8 nu mai este baza de producție a acestei ramuri; publicarea self-contained include runtime-ul .NET 10. Nu folosiți versiunile vechi ale agentului sau asset-urile vechi din Releases.

### Precondiții
- .NET 10 SDK pe mașina de build; porturile 80/443 deschise spre VPS și DNS A/AAAA corect.
- SSH prin cheie, cont cu sudo; nu publicați parole, tokenuri sau cheia privată de semnare.
- VPS dedicat sau Caddy configurat manual dacă VPS-ul găzduiește alte site-uri. Instalatorul refuză să suprascrie un Caddyfile străin.
- Înainte de orice upgrade: backup securizat al bazei existente, cu perioada de retenție a backupului stabilită. Migrarea elimină datele vechi de keylogging, titlurile ferestrelor și numele documentelor din baza activă. Backupurile existente nu sunt șterse automat.

### Publicare și instalare

Pe Linux, din checkout-ul branchului verificat:

```bash
./scripts/publish-server-linux.sh
```

Pe Windows, `powershell -File scripts/publish-server-linux.ps1` copiază aceleași fișiere. Alternativ, workflow-ul de validare produce pachetul Linux doar după teste și publicare reușite. Verificați commitul și rezultatul CI înainte de a folosi pachetul.

Copiați folderul publicat pe VPS prin SCP cu cheia SSH. Din folderul copiat, pe VPS:

```bash
chmod +x install-on-vps.sh Server
sudo ./install-on-vps.sh --domain pulse.exemplu.ro
```

Introduceți **interactiv** o parolă dedicată administratorului panoului (minimum 12 caractere), diferită de cea SSH. Nu folosiți `--password`; instalatorul nu mai acceptă parole în argumente. Binarul ascultă exclusiv pe `127.0.0.1:5080`; Caddy asigură TLS. Domain A/AAAA și firewallul providerului trebuie validate separat. Instalatorul trebuie rulat doar pe un VPS dedicat și va refuza configurațiile Caddy preexistente neadministrate de el.

Verificați:

```bash
systemctl status sp-pulse-connect --no-pager
journalctl -u sp-pulse-connect -n 30 --no-pager
systemctl status caddy --no-pager
```

Accesați panoul exclusiv prin HTTPS. Nu activați înscrierea înainte de documentarea temeiului și aprobarea politicii interne. Păstrați `/var/lib/sp-pulse-connect` protejat și testați restaurarea backupului. Pentru alt reverse proxy configurați-l manual, fără a-l expune direct pe Kestrel.

## Agenți Windows

Folosiți doar agenți revizuiți (1.1.0 sau ulterior, construiți din acest branch sau un commit auditat), semnați cu cheia privată păstrată offline. Serverul refuză datele agenților vechi; antetul de versiune nu este un mecanism de autentificare. Nu publicați un pachet vechi prin panoul Administrare/Actualizări. Distribuiți bootstrapper-ul și cheia publică dintr-o sursă internă verificată.

Agentul este vizibil, oferă pauză și ieșire; colectarea pornește numai după autorizarea serverului, în programul definit (ora României), și se oprește când autorizarea expiră. Nu colectează text tastat, titluri de ferestre, documente, capturi automate sau audio-video. Se limitează la numele aplicației, intervale de activitate/inactivitate și evenimente USB. Înscrierea în panou nu înlocuiește justificarea legală și informarea completă a angajatului.

Datele operaționale mai vechi de 30 zile sunt eliminate automat la pornirea serverului și apoi la interval de o oră; o retenție mai scurtă poate fi necesară în funcție de scop. Datele locale ale agentului sunt limitate și coada este abandonată la retragerea autorizării; istoricul local de activitate este curățat la utilizarea aplicației. Nu sunt incluse funcții de webcam/microfon.

Înainte de rollout, consultați juristul/DPO pentru scop, necesitate, proporționalitate, politica de retenție și informarea salariaților; validați tehnic pe un dispozitiv de test. Utilizați TLS și parolă unică de admin; accesul la panou trebuie limitat la personalul autorizat, preferabil prin VPN sau restricții de rețea la nivelul infrastructurii.
