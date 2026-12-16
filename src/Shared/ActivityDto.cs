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

/// <summary>Manifestul unei versiuni de agent: versiunea, hash-ul SHA-256 (hex) și semnătura (base64).</summary>
public record UpdateManifestDto(string Version, string Sha256, string SignatureB64);

/// <summary>Cererea de înscriere a unui PC nou: codul secret și numele mașinii.</summary>
public record EnrollRequestDto(string Secret, string MachineName);

/// <summary>Răspunsul la înscriere: tokenul agentului.</summary>
public record EnrollResponseDto(string Token);

/// <summary>Configurația pe care agentul o citește de la server.</summary>
public record AgentConfigDto(
    bool ScreenshotsEnabled,
    int ScreenshotIntervalMinutes,
    int IdleThresholdSeconds,
    bool KeystrokesEnabled = false);
