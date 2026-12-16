namespace Monitorizare.Agent;

static class Program
{
    [STAThread]
    static void Main()
    {
        // O singură instanță per utilizator.
        using var mutex = new Mutex(true, @"Local\Monitorizare.Agent", out var first);
        if (!first) return;

        ApplicationConfiguration.Initialize();
        var settings = AgentSettings.Load(out var error);
        if (settings is null)
        {
            MessageBox.Show(error, "SP Pulse Connect", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        using var app = new TrayApp(settings);
        Application.ApplicationExit += (_, _) => app.Dispose();
        Application.Run(app);
    }
}
