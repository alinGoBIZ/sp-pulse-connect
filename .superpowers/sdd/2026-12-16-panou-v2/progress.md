# SDD ledger — plan: docs/superpowers/plans/2026-12-16-panou-v2.md
Pre-flight: shared interfaces — DashboardService (Task 1) consumed by Pages (Task 2,4), ReportService extins (Task 3,5), entitati noi in AppDb folosite peste tot. Verificat: semnaturile din plan sunt coerente.
Task 1: complete (HEAD 90fc83e, tests: dotnet test -> exit 0 — 51 passed (log: task-1-tests.log))
Task 2: complete (3b5c7c0, tests: dotnet test -> 55 passed (log: task-2-tests.log))
Task 3: complete (54e2793, tests: dotnet test -> 58 passed (log: task-3-tests.log))
Task 4: Ruling: Employees.cshtml folosea InformedAtUtc!.Value fara garda — pica la un angajat informat fara data (ex. seed de test). Reparat cu 'is DateTime' — cost daca gresesc: nul; afiseaza badge-ul fara linia 'din <data>'.
Task 4: complete (0024d09, tests: dotnet test -> 60 passed (log: task-4-tests.log))
Task 5: complete (c16aff5, tests: dotnet test -> 64 passed (log: task-5-tests.log))
Task 6: complete (5cdefe8, tests: dotnet test -> 68 passed (log: task-6-tests.log))
Task 7: complete (21ad9f6, tests: dotnet test -> 73 passed (log: task-7-tests.log))
Task 8: complete (56bcfdd, tests: dotnet test -> 80 passed (log: task-8-tests.log))
Task 9: tests -> 80 passed; demo parcurs in browser (panou, pagina angajat: bara zilei/harta/USB/fisiere/taste, departamente, program, alerte); publish.ps1 -> exit 0 (Server.exe + Agent.exe, log: publish.log).
Task 9: recenzie intreaga ramura (fb3b42e..HEAD) trimisa la un recenzor proaspat (model capabil).
Final review: fresh reviewer (opus). Critical #1 (Settings.KeystrokesEnabled NULL pe upgrade) + Important #2 (tura de noapte) reparate RED->GREEN, suita 83/83 (log: task-9-fixpass-tests.log).
Final: fixed SchemaEnsurer NULL column — SchemaEnsurer_AddsNonNullableColumn_WithDefault RED->GREEN, suita 83/83.
Final: fixed overnight schedule — OvernightShift_CountsAcrossMidnight + ClampsMorningEdge RED->GREEN, suita 83/83.
Final: minor (deferred): N+1 in GetLiveAsync/GetLeaderboard/GetTeamTrend + AlertService pe fiecare pagina (OK la scara mica).
Final: minor (deferred): bara zilei + harta pe ore nu aplica programul (doar agregatele il aplica) — inconsecventa vizuala.
Final: minor (deferred): zile lucratoare toate debifate -> nu se numara nimic, fara avertisment (Settings).
Final: minor (deferred): using Server.Pages nefolosit in AlertEvaluator.cs si AlertService.cs.
