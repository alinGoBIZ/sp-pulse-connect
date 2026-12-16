using Monitorizare.Shared;

namespace Monitorizare.Agent;

/// <summary>Fereastra „Ce se colectează despre mine”: arată angajatului exact ce s-a trimis azi și ce așteaptă în coadă.</summary>
public sealed class MyDataForm : Form
{
    public MyDataForm(IReadOnlyList<ActivityDto> sent, IReadOnlyList<ActivityDto> pending, bool screenshotsEnabled, int screenshotMinutes)
    {
        Text = "Ce se colectează despre mine";
        Width = 900;
        Height = 600;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);

        var info = new Label
        {
            Dock = DockStyle.Top,
            Height = 110,
            Padding = new Padding(12),
            Text =
                "Acest program înregistrează, pe durata programului de lucru:\n" +
                "  • numele aplicației și titlul ferestrei active (de ex. „Buget.xlsx - Excel”);\n" +
                "  • perioadele de inactivitate (fără mouse/tastatură);\n" +
                (screenshotsEnabled
                    ? $"  • o captură de ecran la fiecare {screenshotMinutes} minute (veți vedea o notificare înainte).\n"
                    : "  • capturile de ecran sunt DEZACTIVATE.\n") +
                "Nu se înregistrează tastele apăsate și nici conținutul mesajelor sau al documentelor.",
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
