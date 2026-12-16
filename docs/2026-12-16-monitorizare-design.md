# Aplicație de monitorizare a activității angajaților — Design

Data: 2026-12-16 · Status: aprobat

## Scop și motivație
Instrument intern, pentru o singură firmă (firma utilizatorului), care îi arată managerului cum își petrec angajații timpul de lucru la calculator: cât timp sunt activi, ce aplicații și site-uri folosesc și cât de productiv e timpul. Inspirat de Teramind, dar adaptat la GDPR și la legislația muncii din România.

## Obiective
- Un agent pentru Windows care colectează: aplicația și fereastra activă (din titlu reiese și site-ul), timpul activ și cel inactiv, opțional capturi de ecran periodice.
- Un panou web pentru manager: lista angajaților cu ore active, ore inactive și scor de productivitate; graficul zilei pe aplicații; categorii de aplicații setate de manager; rapoarte săptămânale exportabile în Excel/CSV.
- Ștergerea automată a datelor mai vechi de 90 de zile.

## Ce nu intră acum (non-obiective)
- Varianta pentru mai multe firme (SaaS), facturare.
- Agenți pentru macOS sau Linux.
- Alerte în timp real, blocarea site-urilor sau aplicațiilor.

## Ce nu facem niciodată (anti-obiective)
- Înregistrarea tastelor (keylogging), modul ascuns sau stealth, citirea conținutului e-mailurilor sau al conversațiilor.
- Monitorizarea unui angajat care nu a fost informat. Contul lui rămâne inactiv până când managerul confirmă că angajatul a fost informat.

## Constrângeri
- GDPR și art. 5 din Legea 190/2018: angajații sunt informați dinainte, monitorizarea e proporțională, datele se păstrează un timp limitat.
- Agentul se vede: iconiță în tray, plus o fereastră „Ce se colectează despre mine” cu datele trimise azi.
- Pe calculator nu e instalat încă niciun mediu de dezvoltare.

## Variante luate în calcul
1. **.NET 8 pentru tot** (agent WinForms în tray + server ASP.NET Core + SQLite). Un singur limbaj și un singur SDK de instalat. Acces nativ la API-urile Windows. **Aleasă.**
2. Agent în Python + server Node.js. Două limbaje, iar agentul se împachetează mai greu ca .exe.
3. Agent Electron. Prea greu pentru un proces care rulează în fundal toată ziua.

## Decizii tehnice (alegerea mea)
- Soluție .NET 8 cu proiectele: `Agent` (WinForms, tray), `Server` (ASP.NET Core: API + panou Razor Pages), `Shared` (modele comune), `Tests` (xUnit).
- Bază de date SQLite, prin EF Core.
- Agentul verifică fereastra activă la fiecare 5 secunde (GetForegroundWindow), iar inactivitatea o află cu GetLastInputInfo (pragul implicit: 5 minute). Sesiunile se grupează local și se trimit la server la fiecare minut. Dacă serverul nu răspunde, rămân în coadă.
- Autentificarea agentului: un token per angajat, generat din panou.
- Autentificarea managerului: utilizator și parolă cu cookie, cu un singur cont de admin la început.
- Capturile de ecran sunt dezactivate implicit. Se activează per firmă, la un interval configurabil.
- Scorul de productivitate = timpul productiv / timpul activ.

## Lăsate la decizia celui care construiește
Aspectul panoului, biblioteca de grafice (de ex. Chart.js), formatul exact al rapoartelor.
