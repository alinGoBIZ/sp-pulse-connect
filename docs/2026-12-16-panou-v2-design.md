# Panou v2 + funcții în stil Teramind — Design

Data: 2026-12-16 · Status: în așteptarea aprobării · Extinde [designul inițial](2026-12-16-monitorizare-design.md)

## Scop
Ridicăm panoul de la un tabel simplu la un panou de ansamblu cu grafice și tendințe și adăugăm funcțiile de monitorizare în stil Teramind, pentru o singură firmă (firma utilizatorului).

## Obiective

### A. Panou (interfață)
- **Pagina principală = panou de ansamblu:** patru carduri sus (angajați activi acum, ore active azi, productivitate medie azi, diferența față de săptămâna trecută); grafic cu productivitatea echipei pe 30 de zile; top aplicații/site-uri colorate pe categorii; clasament angajați cu mini-diagramă pe ultima săptămână.
- **Stare live:** punct verde/galben/gri lângă fiecare nume (activ / inactiv / deconectat), din ultima trimitere a agentului.
- **Bara zilei:** bandă orizontală pe pagina angajatului, colorată productiv/neproductiv/neutru/inactiv, cu detaliu la trecerea mouse-ului.
- **Harta pe ore:** zile × ore, cu intensitatea activității.
- **Aspect:** meniu lateral închis la culoare, carduri albe, paletă verde/roșu/gri unitară, plus mod întunecat opțional.

### B. Organizare și reguli
- **Departamente:** grupezi angajații pe echipe și filtrezi totul pe echipă.
- **Program de lucru:** ore de lucru configurabile; rapoartele numără doar timpul din program.
- **Alerte:** reguli simple vizibile în panou (ex. „peste 1h pe site-uri neproductive azi”, „agent deconectat de 2 zile”).

### C. Funcții de monitorizare noi (datele colectate de agent)
- **Fișiere deschise:** calea fișierului deschis/activ (nu conținutul).
- **Dispozitive USB:** conectarea/deconectarea unui stick sau disc extern.
- **Timp pe fiecare site:** deja avem titlul; raportăm explicit pe domeniu.
- **Capturi de ecran:** există (oprite implicit).
- **Înregistrarea tastelor (keylogging):** vezi mai jos.

## Înregistrarea tastelor — condiții ferme
Decizia utilizatorului, peste recomandarea mea explicită de a n-o face (motiv: GDPR/Legea 190/2018 — keyloggingul e în general disproporționat în UE și mută pe utilizator răspunderea pentru parolele și mesajele private captate). Se construiește DOAR astfel:
- **Vizibil, niciodată ascuns.** Agentul rămâne în tray; textul tastat apare și în fereastra „Ce se colectează despre mine”.
- **Doar angajați informați.** Serverul refuză (403) dacă `IsInformed == false`.
- **Suprimare parțială pentru zone sensibile:** nu se înregistrează cât timp fereastra activă aparține unei aplicații din lista de excepții (manager de parole, pagini de bancă după titlu/domeniu). Onest: un hook global de tastatură nu cunoaște tipul câmpului, deci suprimarea e parțială, nu garantată.
- **Retenție 90 de zile**, ca restul datelor.
- **Avertisment în `INSTALARE.md`:** necesită aprobarea unui jurist înainte de folosire.

## Non-obiective
- Citirea conținutului e-mailurilor/mesajelor; vizionare ecran în direct; mod ascuns/stealth. Rămân excluse.
- Mai multe firme (SaaS), macOS/Linux.

## Decizii tehnice (alegerea mea)
- **Keylogging:** hook global `WH_KEYBOARD_LL` în agent; tastele se adună într-un buffer per fereastră activă și se trimit ca „fragmente de text” legate de sesiune (nu timp exact per tastă), în loturi, prin aceeași coadă offline. Entitate nouă `Keystroke { Id, EmployeeId, WindowTitle, ProcessName, Text, StartUtc, EndUtc }`.
- **USB:** `WM_DEVICECHANGE` în agent → entitate `UsbEvent { EmployeeId, Action(Connected/Removed), DeviceName, WhenUtc }`.
- **Fișiere:** din titlul ferestrei extragem calea când e un document (fără watcher pe tot discul, ca să nu încărcăm agentul).
- **Stare live:** câmp `Employee.LastSeenUtc`, actualizat la fiecare primire; activ dacă ultima sesiune e sub 2 min și nu e inactivă.
- **Departamente/program/alerte:** entități `Department`, `WorkSchedule`, `AlertRule`; evaluarea alertelor în `RetentionJob` extins sau un job nou.
- **Interfață:** rămânem pe Razor Pages + Bootstrap 5 + Chart.js; adăugăm un layout cu meniu lateral și un fișier CSS propriu. Modul întunecat: comutator cu clasă pe `<body>`, salvat în cookie.
- Tot codul nou rămâne testat (xUnit), ca până acum.

## Ce rămâne la cel care construiește
Nuanțele de aspect, pragurile implicite ale alertelor, lista inițială de aplicații-excepție pentru suprimarea tastelor.
