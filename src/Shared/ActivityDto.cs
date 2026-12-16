namespace Monitorizare.Shared;

/// <summary>O sesiune de activitate (fereastră activă sau inactivitate) trimisă de agent.</summary>
public record ActivityDto(
    Guid ClientSessionId,
    string ProcessName,
    string WindowTitle,
    DateTime StartUtc,
    DateTime EndUtc,
    bool IsIdle);

/// <summary>Un eveniment de montare/demontare a unui dispozitiv USB de stocare.</summary>
public record UsbEventDto(Guid ClientId, string Action, string DeviceName, DateTime WhenUtc);

/// <summary>Un document deschis (numele preluat din titlul ferestrei).</summary>
public record OpenFileDto(Guid ClientId, string Path, DateTime WhenUtc);

/// <summary>Un segment de text tastat într-o fereastră (înregistrarea tastelor; vizibilă angajatului în agent).</summary>
public record KeystrokeDto(Guid ClientId, string ProcessName, string WindowTitle, string Text, DateTime StartUtc, DateTime EndUtc);

/// <summary>Configurația pe care agentul o citește de la server.</summary>
public record AgentConfigDto(
    bool ScreenshotsEnabled,
    int ScreenshotIntervalMinutes,
    int IdleThresholdSeconds,
    bool KeystrokesEnabled = false);
