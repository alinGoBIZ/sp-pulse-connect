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
    string WorkStart = "08:00",
    string WorkEnd = "18:00",
    string WorkDays = "12345")
{
    public bool IsWithinWorkSchedule(DateTime nowUtc)
    {
        if (!TimeOnly.TryParseExact(WorkStart, "HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var from)
            || !TimeOnly.TryParseExact(WorkEnd, "HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var to)
            || from == to) return false;
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Bucharest"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("GTB Standard Time"); }
        var ro = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone);
        var time = TimeOnly.FromDateTime(ro);
        var day = ro.DayOfWeek;
        bool IsDay(DayOfWeek d) => WorkDays?.Contains((char)('0' + (int)d)) == true;
        return from < to ? IsDay(day) && time >= from && time < to
            : (IsDay(day) && time >= from) || (IsDay(ro.AddDays(-1).DayOfWeek) && time < to);
    }
}

