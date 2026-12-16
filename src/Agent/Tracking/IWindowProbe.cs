namespace Monitorizare.Agent.Tracking;

/// <summary>Ce vede agentul: fereastra din prim-plan și de cât timp nu s-a atins mouse-ul/tastatura.</summary>
public interface IWindowProbe
{
    (string Process, string Title) GetForeground();
    TimeSpan GetIdleTime();
}
