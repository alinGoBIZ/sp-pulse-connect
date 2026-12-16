# Instalare — Monitorizare activitate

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

1. Copiați `publish\Server` pe calculatorul-server, de ex. în `C:\Monitorizare`.
2. Alegeți parola de administrator și generați-i hash-ul:

   ```powershell
   C:\Monitorizare\Server.exe hash-password "parola-voastra"
   ```

3. Puneți utilizatorul și hash-ul în `C:\Monitorizare\appsettings.json`:

   ```json
   "Admin": { "User": "admin", "PasswordHash": "<hash-ul afișat>" },
   "Storage": { "Root": "C:\\Monitorizare\\data" },
   "Urls": "http://0.0.0.0:5080"
   ```

4. Permiteți portul în firewall și instalați serverul ca serviciu Windows (PowerShell ca Administrator):

   ```powershell
   New-NetFirewallRule -DisplayName "Monitorizare" -Direction Inbound -Protocol TCP -LocalPort 5080 -Action Allow
   sc.exe create Monitorizare binPath= "C:\Monitorizare\Server.exe" start= auto
   sc.exe start Monitorizare
   ```

5. Deschideți `http://<calculator-server>:5080` și autentificați-vă.

> **HTTPS:** în rețeaua internă HTTP e acceptabil pentru început, dar tokenurile agenților și parola circulă necriptat.
> Pentru acces din afara biroului folosiți obligatoriu HTTPS (un certificat pe server sau un reverse proxy).

Datele (baza `monitorizare.db` și capturile) stau în folderul din `Storage:Root`. Faceți backup periodic la el.

## 3. Pentru fiecare angajat

1. **Informarea.** Angajatul primește și semnează informarea privind monitorizarea (model mai jos).
2. În panou → **Angajați** → **Adaugă**. Copiați tokenul afișat (apare o singură dată; la nevoie, „Token nou”).
3. Pe calculatorul angajatului, din folderul `publish\Agent`, în PowerShell ca Administrator:

   ```powershell
   .\install-agent.ps1 -ServerUrl http://<calculator-server>:5080 -Token <tokenul>
   ```

   Scriptul verifică Smart App Control, copiază agentul în `C:\Program Files\Monitorizare` și îl pornește automat la logare.
4. În panou, apăsați **Informat** la angajatul respectiv. Până atunci serverul refuză datele lui.

Angajatul vede iconița în bara de lângă ceas. Cu dublu-clic deschide „Ce se colectează despre mine”.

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

## 5. Ce colectează și ce nu

| Colectează | Nu colectează |
|---|---|
| Numele aplicației și titlul ferestrei active | Tastele apăsate |
| Perioadele de inactivitate (peste pragul setat) | Conținutul e-mailurilor, mesajelor, documentelor |
| Capturi de ecran — doar dacă sunt activate în Setări, cu notificare | Nimic când agentul nu rulează / angajatul nu e informat |

Datele mai vechi de 90 de zile se șterg automat.

## 6. Model de informare a angajaților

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
