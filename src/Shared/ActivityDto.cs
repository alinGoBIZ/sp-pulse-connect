namespace Monitorizare.Shared;

/// <summary>O sesiune de activitate (fereastră activă sau inactivitate) trimisă de agent.</summary>
public record ActivityDto(
    Guid ClientSessionId,
    string ProcessName,
    string WindowTitle,
    DateTime StartUtc,
    DateTime EndUtc,
    bool IsIdle);

/// <summary>Configurația pe care agentul o citește de la server.</summary>
public record AgentConfigDto(
    bool ScreenshotsEnabled,
    int ScreenshotIntervalMinutes,
    int IdleThresholdSeconds);
