using System.Diagnostics;
using Monitorizare.Updater;

// Updater.exe — aplică o actualizare a agentului și revine la eșec.
//   --current <dir> --staging <dir> --backup <dir> --exe <path> --marker <path> --wait-pid <pid>
// Pașii: așteaptă ieșirea agentului → backup → copiază noul peste (păstrează agent.json)
//        → repornește → dacă nu apare markerul în 30s, restaurează backup-ul și repornește vechiul.

var a = ParseArgs(args);
string Current = a.GetValueOrDefault("current", "");
string Staging = a.GetValueOrDefault("staging", "");
string Backup = a.GetValueOrDefault("backup", "");
string Exe = a.GetValueOrDefault("exe", "");
string Marker = a.GetValueOrDefault("marker", "");
var timeout = TimeSpan.FromSeconds(30);

if (Current == "" || Staging == "" || Backup == "" || Exe == "")
{
    Console.Error.WriteLine("Argumente lipsă.");
    return 2;
}

// 1. Așteaptă ieșirea agentului (ca fișierele să nu fie blocate).
if (a.TryGetValue("wait-pid", out var pidStr) && int.TryParse(pidStr, out var pid))
    WaitForExit(pid, TimeSpan.FromSeconds(60));

try
{
    // 2. Backup al versiunii curente.
    if (Directory.Exists(Backup)) Directory.Delete(Backup, recursive: true);
    CopyDir(Current, Backup);

    // 3. Copiază fișierele noi peste cele curente, păstrând agent.json.
    CopyDir(Staging, Current, keep: "agent.json");

    // 4. Repornește noul agent și așteaptă markerul de pornire.
    if (File.Exists(Marker)) File.Delete(Marker);
    Launch(Exe);

    var sw = Stopwatch.StartNew();
    while (!UpdatePlan.ShouldRollback(File.Exists(Marker), sw.Elapsed, timeout))
    {
        if (File.Exists(Marker)) return 0; // pornire reușită
        Thread.Sleep(500);
    }

    // 5. Rollback: restaurează backup-ul și repornește versiunea veche.
    CopyDir(Backup, Current, keep: "agent.json");
    Launch(Exe);
    Console.Error.WriteLine("Actualizare eșuată — am revenit la versiunea anterioară.");
    return 1;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Eroare la actualizare: {ex.Message}");
    return 1;
}

static Dictionary<string, string> ParseArgs(string[] args)
{
    var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i + 1 < args.Length; i += 2)
        if (args[i].StartsWith("--")) d[args[i][2..]] = args[i + 1];
    return d;
}

static void WaitForExit(int pid, TimeSpan max)
{
    try
    {
        var p = Process.GetProcessById(pid);
        p.WaitForExit((int)max.TotalMilliseconds);
    }
    catch (ArgumentException) { /* procesul deja a ieșit */ }
}

static void Launch(string exe) => _ = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });

static void CopyDir(string from, string to, string? keep = null)
{
    Directory.CreateDirectory(to);
    foreach (var dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
        Directory.CreateDirectory(UpdatePaths.MapInto(from, to, dir));
    foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
    {
        var dest = UpdatePaths.MapInto(from, to, file);
        if (keep is not null && Path.GetFileName(file).Equals(keep, StringComparison.OrdinalIgnoreCase) && File.Exists(dest))
            continue; // păstrează fișierul existent (ex. agent.json)
        File.Copy(file, dest, overwrite: true);
    }
}
