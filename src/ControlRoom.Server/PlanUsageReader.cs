using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ControlRoom.Server;

/// <summary>One plan usage window: <c>Percent</c> used (0–100) and its reset time as UTC
/// <c>YYYY-MM-DDTHH:MM:SSZ</c> or <c>null</c>.</summary>
internal sealed record UsageWindow(int Percent, string? ResetsAt);

/// <summary>The last plan usage report: each window or <c>null</c>, the report time <c>At</c> (UTC, whole seconds)
/// and its age in whole seconds.</summary>
internal sealed record PlanUsage(UsageWindow? FiveHour, UsageWindow? SevenDay, string At, long AgeSeconds);

/// <summary>What <see cref="PlanUsageReader.Read"/> found: a report, no report yet (<c>Usage</c> <c>null</c>,
/// <c>Failed</c> false) or a file it refused or could not parse (<c>Failed</c> true).</summary>
internal sealed record PlanUsageRead(PlanUsage? Usage, bool Failed);

/// <summary>Reads the last plan usage report PRWatch saved in its <c>status.json</c> (<c>planUsage</c>, written from
/// a Claude run's <c>rate_limit_event</c>). The path comes only from the config key <see cref="ConfigKey"/>, never
/// from a request; by default PRWatch's own folder under <c>LocalApplicationData</c>. The file belongs to another app,
/// so it is untrusted: a no-follow <c>lstat</c> first (no entry means no data, a dangling symlink is an entry), then
/// only a regular file is read, through RoomKit's <see cref="SafeFileReader.ReadBytes"/> (no-follow, capped at
/// <see cref="MaxBytes"/>). Only <c>planUsage.fiveHour|sevenDay.{utilization,resetsAt}</c> and
/// <c>planUsage.at</c> are looked at; no other key is read or copied. It runs no other program and calls no network.
/// </summary>
internal static partial class PlanUsageReader
{
    public const string ConfigKey = "PRWATCH_STATUS_FILE";

    public const int MaxBytes = 16 * 1024 * 1024;

    public const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    private static readonly PlanUsageRead NoData = new(null, false);

    private static readonly PlanUsageRead Refused = new(null, true);

    /// <summary>PRWatch's <c>status.json</c> in its folder under <c>LocalApplicationData</c>.</summary>
    public static string DefaultPath()
    {
        return Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "PRWatch",
            "status.json");
    }

    /// <summary>The configured path, else <see cref="DefaultPath"/>.</summary>
    public static string FilePath(string? configured)
    {
        return string.IsNullOrEmpty(configured) ? DefaultPath() : configured;
    }

    /// <summary>The report in the file at <paramref name="path"/>, its age taken against <paramref name="now"/>.
    /// </summary>
    public static PlanUsageRead Read(string path, DateTimeOffset now)
    {
        PathKind kind = NoFollowStat.Of(path).Kind;
        if (kind == PathKind.Missing)
        {
            return NoData;
        }

        // A link (dangling too), FIFO or any other non-file is never opened.
        if (kind != PathKind.File)
        {
            return Refused;
        }

        byte[]? data = SafeFileReader.ReadBytes(path, MaxBytes);
        if (data is null)
        {
            return Refused;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(data);
            return Parse(document.RootElement, now);
        }
        catch (JsonException)
        {
            return Refused;
        }
    }

    /// <summary>The report in a parsed <c>status.json</c>; a root that is not an object is refused.</summary>
    public static PlanUsageRead Parse(JsonElement root, DateTimeOffset now)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Refused;
        }

        if (!root.TryGetProperty("planUsage", out JsonElement usage) || usage.ValueKind != JsonValueKind.Object)
        {
            return NoData;
        }

        DateTimeOffset? at = usage.TryGetProperty("at", out JsonElement atValue) ? ParseTime(atValue) : null;
        if (at is null)
        {
            return NoData;
        }

        TimeSpan age = now - at.Value;
        long ageSeconds = age <= TimeSpan.Zero ? 0 : (long)Math.Floor(age.TotalSeconds);
        return new PlanUsageRead(
            new PlanUsage(Window(usage, "fiveHour"), Window(usage, "sevenDay"), Format(at.Value), ageSeconds),
            false);
    }

    /// <summary><c>utilization</c> clamped to 0..1, times 100, rounded half away from zero.</summary>
    public static int Percent(double utilization)
    {
        return (int)Math.Round(Math.Clamp(utilization, 0, 1) * 100, MidpointRounding.AwayFromZero);
    }

    /// <summary>The window, or <c>null</c> when it is missing, not an object or its <c>utilization</c> is not a
    /// finite number.</summary>
    private static UsageWindow? Window(JsonElement usage, string name)
    {
        if (!usage.TryGetProperty(name, out JsonElement window) || window.ValueKind != JsonValueKind.Object
            || !window.TryGetProperty("utilization", out JsonElement utilization)
            || utilization.ValueKind != JsonValueKind.Number
            || !utilization.TryGetDouble(out double value)
            || !double.IsFinite(value))
        {
            return null;
        }

        DateTimeOffset? resets = window.TryGetProperty("resetsAt", out JsonElement resetsValue)
            ? ParseTime(resetsValue)
            : null;
        return new UsageWindow(Percent(value), resets is null ? null : Format(resets.Value));
    }

    /// <summary>A UTC time <c>YYYY-MM-DDTHH:MM:SS[.fraction]Z</c>, else <c>null</c>.</summary>
    private static DateTimeOffset? ParseTime(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        string? text = value.GetString();
        if (text is null || !TimePattern().IsMatch(text))
        {
            return null;
        }

        return DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out DateTimeOffset parsed)
            ? parsed
            : null;
    }

    /// <summary>The time in UTC, truncated to whole seconds.</summary>
    private static string Format(DateTimeOffset time)
    {
        DateTimeOffset utc = time.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerSecond)).ToString(TimeFormat, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(\.[0-9]{1,7})?Z\z", RegexOptions.CultureInvariant)]
    private static partial Regex TimePattern();
}
