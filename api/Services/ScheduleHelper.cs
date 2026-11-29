using System.Text.Json;
using XlightsQueue.DTOs;
using XlightsQueue.Models;

namespace XlightsQueue.Services;

public static class ScheduleHelper {
    public const string ModeAuto = "auto";
    public const string ModeOn = "on";
    public const string ModeOff = "off";

    private static readonly JsonSerializerOptions _jsonOpts = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Normalises user/MQTT input to auto|on|off, or null if it isn't recognised.</summary>
    public static string? ParseMode(string? raw) {
        switch (raw?.Trim().ToLowerInvariant()) {
            case "auto": case "automatic": case "schedule": return ModeAuto;
            case "on": case "open": case "true": case "1": return ModeOn;
            case "off": case "closed": case "close": case "false": case "0": return ModeOff;
            default: return null;
        }
    }

    /// <summary>
    /// Is the season running? "on" and "off" are manual overrides; "auto" checks the season
    /// start/end dates (inclusive, server-local time). Missing dates mean no limit.
    /// </summary>
    public static bool IsSeasonActive(ShowConfig config, DateTime? now = null) {
        switch (config.ShowMode) {
            case ModeOn: return true;
            case ModeOff: return false;
        }
        var today = DateOnly.FromDateTime(now ?? DateTime.Now);
        if (config.SeasonStart is { } s && today < s) return false;
        if (config.SeasonEnd is { } e && today > e) return false;
        return true;
    }

    /// <summary>Is the show open right now? A manual "on" ignores the weekly hours.</summary>
    public static bool IsOpen(ShowConfig config, DateTime? now = null) => config.ShowMode switch {
        ModeOn => true,
        ModeOff => false,
        _ => IsWithinSchedule(config, now ?? DateTime.Now)
    };

    /// <summary>Season is running AND the show is inside its hours. Used for gating requests and playback.</summary>
    public static bool IsRunning(ShowConfig config) => IsSeasonActive(config) && IsOpen(config);

    /// <summary>True if the schedule uses Dawn/Sunrise/Sunset/Dusk but no location is set to work them out.</summary>
    public static bool NeedsLocation(ShowConfig config) {
        if (config.Latitude != null && config.Longitude != null) return false;
        return ParseSchedule(config.ShowScheduleJson).Any(e => e.Enabled && (SunTimes.IsSunLabel(e.Start) || SunTimes.IsSunLabel(e.End)))
            || ParseOverrides(config.DateOverridesJson).Any(o => o.Show == "hours" && (SunTimes.IsSunLabel(o.ShowStart) || SunTimes.IsSunLabel(o.ShowEnd)));
    }

    private static List<ShowScheduleEntryDto> ParseSchedule(string? json) {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<ShowScheduleEntryDto>>(json, _jsonOpts) ?? []; } catch { return []; }
    }

    public static List<DateOverrideDto> ParseOverrides(string? json) {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<DateOverrideDto>>(json, _jsonOpts) ?? []; } catch { return []; }
    }

    private static DateOverrideDto? OverrideFor(List<DateOverrideDto> overrides, DateOnly date) {
        var key = date.ToString("yyyy-MM-dd");
        return overrides.FirstOrDefault(o => o.Date == key);
    }

    /// <summary>
    /// The show's window on a date: a special date wins over the weekly schedule. No weekly schedule at
    /// all means open all day (unless a special date says otherwise). Null = closed that day.
    /// </summary>
    private static (TimeOnly Start, TimeOnly End)? ShowWindowFor(ShowConfig config, List<ShowScheduleEntryDto> schedule,
        List<DateOverrideDto> overrides, DateOnly date) {
        if (OverrideFor(overrides, date) is { } o && o.Show != "weekly") {
            if (o.Show != "hours") return null; // closed
            return Resolve(o.ShowStart, o.ShowStartOffset, o.ShowEnd, o.ShowEndOffset, date, config.Latitude, config.Longitude);
        }
        if (schedule.Count == 0) return (TimeOnly.MinValue, TimeOnly.MaxValue);
        return WindowFor(schedule, date, config.Latitude, config.Longitude);
    }

    /// <summary>
    /// Is <paramref name="now"/> inside the show hours (special dates first, then the weekly schedule)?
    /// Handles overnight windows (a Monday 17:00 to 01:00 window is still open at 00:30 Tuesday),
    /// "24:00" ends, and sun-relative times with offsets. A sun-relative time that can't be worked out
    /// (no location set) counts as closed, so the default playlist never runs outside the real schedule.
    /// </summary>
    public static bool IsWithinSchedule(ShowConfig config, DateTime now) {
        var schedule = ParseSchedule(config.ShowScheduleJson);
        var overrides = ParseOverrides(config.DateOverridesJson);
        var today = DateOnly.FromDateTime(now);
        var time = TimeOnly.FromDateTime(now);

        // Today's window, then yesterday's window if it ran past midnight.
        if (ShowWindowFor(config, schedule, overrides, today) is { } w && Inside(w, time)) return true;
        if (ShowWindowFor(config, schedule, overrides, today.AddDays(-1)) is { } y && y.Start > y.End && time <= y.End) return true;
        return false;
    }

    private static bool Inside((TimeOnly Start, TimeOnly End) w, TimeOnly t) =>
        w.Start <= w.End ? t >= w.Start && t <= w.End : t >= w.Start;

    private static (TimeOnly Start, TimeOnly End)? WindowFor(List<ShowScheduleEntryDto> schedule, DateOnly date, double? lat, double? lon) {
        var entry = schedule.FirstOrDefault(e => e.Day == date.DayOfWeek.ToString());
        if (entry == null || !entry.Enabled) return null;
        return Resolve(entry.Start, entry.StartOffset, entry.End, entry.EndOffset, date, lat, lon);
    }

    private static (TimeOnly Start, TimeOnly End)? Resolve(string start, int startOffset, string end, int endOffset, DateOnly date, double? lat, double? lon) {
        var s = ResolveTime(start, startOffset, date, lat, lon);
        var e = ResolveTime(end, endOffset, date, lat, lon);
        // Unresolvable (bad text or no location for a sun label): closed.
        return s == null || e == null ? null : (s.Value, e.Value);
    }

    public static List<IdleScheduleEntryDto> ParseIdleSchedule(string? json) {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<IdleScheduleEntryDto>>(json, _jsonOpts) ?? []; } catch { return []; }
    }

    /// <summary>The idle look for a date: a special date wins over the weekly idle schedule. Null = none.</summary>
    private static IdleScheduleEntryDto? IdleFor(List<IdleScheduleEntryDto> weekly, List<DateOverrideDto> overrides, DateOnly date) {
        if (OverrideFor(overrides, date) is { } o && o.Idle != "weekly") {
            if (o.Idle != "custom" || string.IsNullOrWhiteSpace(o.IdlePlaylist)) return null; // off
            return new IdleScheduleEntryDto(date.DayOfWeek.ToString(), o.IdleStart, o.IdleEnd, true, o.IdlePlaylist,
                o.IdleType == "sequence" ? "sequence" : "playlist", o.IdleStartOffset, o.IdleEndOffset);
        }
        return weekly.FirstOrDefault(e => e.Day == date.DayOfWeek.ToString() && e.Enabled && !string.IsNullOrWhiteSpace(e.Playlist));
    }

    /// <summary>
    /// The idle look that should be playing right now, or null. Idle playlists run during the season
    /// (Automatic mode only: "Force off" means lights off) inside that day's idle hours, whenever the
    /// show itself is closed. An overnight window belongs to the day it starts on.
    /// </summary>
    public static IdleScheduleEntryDto? ActiveIdle(ShowConfig config, DateTime? at = null) {
        if (!config.IdleEnabled || config.ShowMode != ModeAuto) return null;
        var now = at ?? DateTime.Now;
        if (!IsSeasonActive(config, now) || IsOpen(config, now)) return null;

        var weekly = ParseIdleSchedule(config.IdleScheduleJson);
        var overrides = ParseOverrides(config.DateOverridesJson);
        var today = DateOnly.FromDateTime(now);
        var time = TimeOnly.FromDateTime(now);

        if (IdleFor(weekly, overrides, today) is { } t && Resolve(t.Start, t.StartOffset, t.End, t.EndOffset, today, config.Latitude, config.Longitude) is { } w && Inside(w, time))
            return t;
        var yesterday = today.AddDays(-1);
        if (IdleFor(weekly, overrides, yesterday) is { } y && Resolve(y.Start, y.StartOffset, y.End, y.EndOffset, yesterday, config.Latitude, config.Longitude) is { } yw
            && yw.Start > yw.End && time <= yw.End)
            return y;
        return null;
    }

    /// <summary>Special dates that change the show hours, from today on (for the public Info page).</summary>
    public static List<SpecialDateDto> UpcomingSpecialDates(ShowConfig config, DateTime? at = null) {
        var today = DateOnly.FromDateTime(at ?? DateTime.Now);
        return ParseOverrides(config.DateOverridesJson)
            .Where(o => o.Show is "closed" or "hours" && DateOnly.TryParse(o.Date, out var d) && d >= today && d <= today.AddDays(60))
            .OrderBy(o => o.Date)
            .Take(20)
            .Select(o => new SpecialDateDto(o.Date, o.Label, o.Show == "closed", o.Show == "hours" ? o.ShowStart : "", o.Show == "hours" ? o.ShowEnd : ""))
            .ToList();
    }

    private static TimeOnly? ResolveTime(string? text, int offsetMinutes, DateOnly date, double? lat, double? lon) {
        if (string.IsNullOrWhiteSpace(text)) return null;

        if (SunTimes.IsSunLabel(text)) {
            if (lat == null || lon == null) return null;
            var sun = SunTimes.Resolve(text, date, lat.Value, lon.Value);
            return sun?.AddMinutes(offsetMinutes);
        }

        var trimmed = text.Trim();
        if (trimmed.StartsWith("24:", StringComparison.Ordinal)) return TimeOnly.MaxValue;
        return TimeOnly.TryParse(trimmed, out var t) ? t.AddMinutes(offsetMinutes) : null;
    }
}
