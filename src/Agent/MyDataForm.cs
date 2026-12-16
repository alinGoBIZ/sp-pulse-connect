using Monitorizare.Shared;

namespace Monitorizare.Agent;

/// <summary>Fereastra „Ce se colectează despre mine”: arată angajatului exact ce s-a trimis azi și ce așteaptă în coadă.</summary>
public sealed class MyDataForm : Form
{
    public MyDataForm(IReadOnlyList<ActivityDto> sent, IReadOnlyList<ActivityDto> pending, bool screenshotsEnabled, int screenshotMinutes,
        IReadOnlyList<KeystrokeDto>? keystrokes = null, bool keystrokesEnabled = false)
    {
        keystrokes ??= [];
        Text = $"SP Pulse Connect — ce se colectează despre mine (versiune {Monitorizare.Agent.Update.VersionInfo.Current})";
        Width = 900;
        Height = 600;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);

        var info = new Label
        {
            Dock = DockStyle.Top,
            Height = 160,
            Padding = new Padding(12),
            Text =
                "Acest program înregistrează, pe durata programului de lucru:\n" +
                "  • numele aplicației și titlul ferestrei active (de ex. „Buget.xlsx - Excel”);\n" +
                "  • perioadele de inactivitate (fără mouse/tastatură);\n" +
                "  • numele documentelor deschise și conectarea/deconectarea stick-urilor USB;\n" +
                (screenshotsEnabled
                    ? $"  • o captură de ecran la fiecare {screenshotMinutes} minute (veți vedea o notificare înainte).\n"
                    : "  • capturile de ecran sunt DEZACTIVATE.\n") +
                (keystrokesEnabled
                    ? "  • TEXTUL TASTAT (înregistrarea tastelor este ACTIVĂ; managerii de parole și paginile bancare sunt excluse). Vedeți mai jos ce s-a înregistrat.\n"
                    : "  • înregistrarea tastelor este DEZACTIVATĂ.\n") +
                "Nu se înregistrează conținutul mesajelor sau al documentelor.",
        };

        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
        list.Columns.Add("Interval", 140);
        list.Columns.Add("Aplicație", 130);
        list.Columns.Add("Fereastră", 470);
        list.Columns.Add("Stare", 110);

        foreach (var (s, state) in sent.Select(s => (s, "trimis")).Concat(pending.Select(p => (p, "în așteptare")))
                     .OrderByDescending(x => x.Item1.StartUtc))
        {
            var interval = $"{s.StartUtc.ToLocalTime():HH:mm:ss} – {s.EndUtc.ToLocalTime():HH:mm:ss}";
            list.Items.Add(new ListViewItem(new[] { interval, s.IsIdle ? "(inactiv)" : s.ProcessName, s.WindowTitle, state }));
        }

        foreach (var k in keystrokes.OrderByDescending(k => k.StartUtc))
        {
            var interval = $"{k.StartUtc.ToLocalTime():HH:mm:ss} – {k.EndUtc.ToLocalTime():HH:mm:ss}";
            var item = new ListViewItem(new[] { interval, k.ProcessName, $"⌨ {k.Text}", "tastat" });
            item.BackColor = Color.FromArgb(255, 249, 219);
            list.Items.Add(item);
        }

        var footer = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 30,
            Padding = new Padding(12, 6, 12, 6),
            Text = $"Astăzi: {sent.Count} înregistrări trimise, {pending.Count} în așteptare. Pentru întrebări, contactați managerul.",
        };

        Controls.Add(list);
        Controls.Add(footer);
        Controls.Add(info);
    }
}
