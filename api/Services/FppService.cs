using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using XlightsQueue.Data;
using XlightsQueue.DTOs;

namespace XlightsQueue.Services;

public class FppScheduleEntry {
    public int enabled { get; set; }
    public string playlist { get; set; } = string.Empty;
    public int day { get; set; }
    public string startTime { get; set; } = string.Empty;
    public string endTime { get; set; } = string.Empty;
    public int startTimeOffset { get; set; }
    public int endTimeOffset { get; set; }
    public string startDate { get; set; } = string.Empty;
    public string endDate { get; set; } = string.Empty;
}

public class FppCurrentPlaylist {
    public string playlist { get; set; } = string.Empty;
    public string type { get; set; } = string.Empty;
    public string description { get; set; } = string.Empty;
    /// <summary>1-based position of the running item and the number of items (FPP sends them as strings).</summary>
    public string index { get; set; } = "0";
    public string count { get; set; } = "0";
}

public class FppStatus {
    public string fppd { get; set; } = string.Empty;
    public string status_name { get; set; } = string.Empty;
    public int status { get; set; }
    public string current_sequence { get; set; } = string.Empty;
    public string current_song { get; set; } = string.Empty;
    public FppCurrentPlaylist current_playlist { get; set; } = new();
    public string seconds_remaining { get; set; } = "0";
    public string seconds_played { get; set; } = "0";

    [JsonIgnore]
    public bool IsIdle => status_name == "idle" || status == 0;
    [JsonIgnore]
    public bool IsPlayingSequence => !string.IsNullOrEmpty(current_sequence);
    [JsonIgnore]
    public bool IsPlayingPlaylist => !string.IsNullOrEmpty(current_playlist?.playlist);
    [JsonIgnore]
    public string? CurrentTrackName => !string.IsNullOrEmpty(current_song) ? current_song
        : !string.IsNullOrEmpty(current_sequence) ? current_sequence
        : null;
}

public class FppService(IDbContextFactory<AppDbContext> dbFactory, ILogger<FppService> logger) {
    private readonly ConcurrentQueue<FppCommandLogEntry> _commandLog = new();
    private const int MaxLogEntries = 30;
    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    private async Task<string> GetFppAddressAsync() {
        await using var db = await dbFactory.CreateDbContextAsync();
        var config = await db.ShowConfigs.FindAsync(1);
        return config?.FppAddress ?? "192.168.1.100";
    }

    private async Task<HttpResponseMessage?> CallAsync(string path) {
        var address = await GetFppAddressAsync();
        var url = $"http://{address}{path}";
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int statusCode = 0;
        try {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var response = await client.GetAsync(url);
            statusCode = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode) {
                var body = await response.Content.ReadAsStringAsync();
                logger.LogWarning("FPP non-2xx: {StatusCode} {Url}: {Body}", statusCode, url, body);
            }
            return response;
        } catch (Exception ex) {
            logger.LogWarning("FPP call failed: {Url}: {Message}", url, ex.Message);
            return null;
        } finally {
            sw.Stop();
            EnqueueLog(new FppCommandLogEntry(DateTime.UtcNow, url, statusCode, sw.ElapsedMilliseconds));
        }
    }

    private async Task<HttpResponseMessage?> PostJsonAsync(string path, string jsonBody) {
        var address = await GetFppAddressAsync();
        var url = $"http://{address}{path}";
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int statusCode = 0;
        try {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var content = new StringContent(jsonBody, System.Text.Encoding.UTF8, "application/json");
            var response = await client.PostAsync(url, content);
            statusCode = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode) {
                var body = await response.Content.ReadAsStringAsync();
                logger.LogWarning("FPP POST non-2xx: {StatusCode} {Url}: {Body}", statusCode, url, body);
            }
            return response;
        } catch (Exception ex) {
            logger.LogWarning("FPP POST failed: {Url}: {Message}", url, ex.Message);
            return null;
        } finally {
            sw.Stop();
            EnqueueLog(new FppCommandLogEntry(DateTime.UtcNow, $"POST {url}", statusCode, sw.ElapsedMilliseconds));
        }
    }

    private async Task<HttpResponseMessage?> PostCommandAsync(string command, object[] args) {
        var address = await GetFppAddressAsync();
        var url = $"http://{address}/api/command";
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int statusCode = 0;
        try {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var body = JsonSerializer.Serialize(new { command, args });
            var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
            var response = await client.PostAsync(url, content);
            statusCode = (int)response.StatusCode;
            return response;
        } catch (Exception ex) {
            logger.LogWarning("FPP command failed: {Command}: {Message}", command, ex.Message);
            return null;
        } finally {
            sw.Stop();
            EnqueueLog(new FppCommandLogEntry(DateTime.UtcNow, $"{url} [{command}]", statusCode, sw.ElapsedMilliseconds));
        }
    }

    /// <summary>
    /// Checks an FPP address (saved or not): is it reachable, what is it doing, and how many playlists
    /// and sequences does it have. Used by the "Test connection" button.
    /// </summary>
    public async Task<(bool Ok, string? Status, string? Version, int Playlists, int Sequences, string? Error)> TestAddressAsync(string address) {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
        try {
            using var doc = JsonDocument.Parse(await client.GetStringAsync($"http://{address}/api/fppd/status"));
            string? Str(string k) => doc.RootElement.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            async Task<int> Count(string path) {
                try {
                    using var d = JsonDocument.Parse(await client.GetStringAsync($"http://{address}{path}"));
                    return d.RootElement.ValueKind == JsonValueKind.Array ? d.RootElement.GetArrayLength() : 0;
                } catch { return 0; }
            }
            return (true, Str("status_name"), Str("version"), await Count("/api/playlists"), await Count("/api/sequence"), null);
        } catch (TaskCanceledException) {
            return (false, null, null, 0, 0, "No answer within 4 seconds. Check the address and that FPP is on.");
        } catch (HttpRequestException ex) {
            return (false, null, null, 0, 0, ex.StatusCode != null ? $"FPP answered with HTTP {(int)ex.StatusCode}." : "Can't reach that address.");
        } catch (JsonException) {
            return (false, null, null, 0, 0, "Something answered, but it doesn't look like FPP.");
        }
    }

    private void EnqueueLog(FppCommandLogEntry entry) {
        _commandLog.Enqueue(entry);
        while (_commandLog.Count > MaxLogEntries)
            _commandLog.TryDequeue(out _);
    }

    public List<FppCommandLogEntry> GetCommandLog() => _commandLog.ToList();

    // The public now-playing endpoint is unauthenticated; cache FPP's answer briefly so a crowd
    // of visitors can never hammer the (often Raspberry Pi) player.
    private FppStatus? _cachedStatus;
    private DateTime _cachedStatusAt = DateTime.MinValue;
    private readonly SemaphoreSlim _statusCacheLock = new(1, 1);

    public async Task<FppStatus?> GetStatusCachedAsync(TimeSpan maxAge) {
        if (DateTime.UtcNow - _cachedStatusAt < maxAge) return _cachedStatus;
        await _statusCacheLock.WaitAsync();
        try {
            if (DateTime.UtcNow - _cachedStatusAt < maxAge) return _cachedStatus;
            _cachedStatus = await GetStatusAsync();
            _cachedStatusAt = DateTime.UtcNow;
            return _cachedStatus;
        } finally {
            _statusCacheLock.Release();
        }
    }

    public async Task<FppStatus?> GetStatusAsync() {
        var response = await CallAsync("/api/fppd/status");
        if (response?.IsSuccessStatusCode != true) return null;
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<FppStatus>(json, _jsonOptions);
    }

    // Creates a temporary single-song playlist and starts it.
    // FPP's /api/sequence/{name}/start is for overlay sequences only, main playback requires a playlist.
    public const string IdlePlaylist = "xlq_idle";

    /// <summary>Loops one sequence forever in its own temp playlist (an idle look).</summary>
    public Task<bool> StartLoopingSequenceAsync(string sequenceName, string mediaName = "") =>
        StartSequenceAsync(sequenceName, mediaName, null, IdlePlaylist, repeat: true);

    public async Task<bool> StartSequenceAsync(string sequenceName, string mediaName = "", IReadOnlyList<JsonElement>? leadIn = null,
        string tempPlaylist = "xlq_current", bool repeat = false) {

        // Ensure .fseq extension, /api/sequence list omits it but FPP playlist entries require it
        if (!sequenceName.EndsWith(".fseq", StringComparison.OrdinalIgnoreCase))
            sequenceName += ".fseq";
        var entryType = string.IsNullOrEmpty(mediaName) ? "sequence" : "both";
        var entry = new {
            type = entryType,
            enabled = 1,
            playOnce = 0,
            sequenceName,
            mediaName,
            duration = 0
        };
        var payload = JsonSerializer.Serialize(new {
            name = tempPlaylist,
            repeat = repeat ? 1 : 0,
            loopCount = 0,
            random = 0,
            leadIn = (IEnumerable<object>?)leadIn?.Cast<object>() ?? Array.Empty<object>(),
            mainPlaylist = new[] { entry },
            leadOut = Array.Empty<object>()
        });

        var created = await PostJsonAsync($"/api/playlist/{tempPlaylist}", payload);
        if (created?.IsSuccessStatusCode != true) {
            logger.LogWarning("Failed to create temp playlist for '{Sequence}'", sequenceName);
            return false;
        }

        return await PostThenGetAsync($"/api/playlist/{tempPlaylist}/start");
    }

    /// <summary>
    /// The lead-in and lead-out entries of an FPP playlist (the "turn the moving heads on / off" part).
    /// Returned as FPP wrote them so any entry type (command, pause, script...) works. Empty if FPP
    /// doesn't answer, so a hiccup never stops the show from playing.
    /// </summary>
    public async Task<(List<JsonElement> LeadIn, List<JsonElement> LeadOut)> GetLeadEntriesAsync(string name) {
        List<JsonElement> leadIn = [], leadOut = [];
        var response = await CallAsync($"/api/playlist/{Uri.EscapeDataString(name)}");
        if (response?.IsSuccessStatusCode != true) return (leadIn, leadOut);
        try {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            List<JsonElement> Read(params string[] keys) {
                foreach (var k in keys)
                    if (doc.RootElement.TryGetProperty(k, out var a) && a.ValueKind == JsonValueKind.Array)
                        return a.EnumerateArray().Select(e => e.Clone()).ToList();
                return [];
            }
            leadIn = Read("leadIn", "lead_in");
            leadOut = Read("leadOut", "lead_out");
        } catch (Exception ex) {
            logger.LogWarning("Failed to read lead-in/out for FPP playlist '{Name}': {Message}", name, ex.Message);
        }
        return (leadIn, leadOut);
    }

    /// <summary>Plays a list of FPP playlist entries once (used for a playlist's lead-out).</summary>
    public async Task<bool> StartEntriesAsync(IReadOnlyList<JsonElement> entries) {
        const string TempPlaylist = "xlq_current";
        var payload = JsonSerializer.Serialize(new {
            name = TempPlaylist, repeat = 0, loopCount = 0, random = 0,
            leadIn = Array.Empty<object>(), mainPlaylist = entries, leadOut = Array.Empty<object>()
        });
        var created = await PostJsonAsync($"/api/playlist/{TempPlaylist}", payload);
        if (created?.IsSuccessStatusCode != true) return false;
        return await PostThenGetAsync($"/api/playlist/{TempPlaylist}/start");
    }

    // FPP 10.3+ deprecates state-changing GET routes (FPP 11 will require POST).
    // Use POST first; fall back to the old GET for older FPP versions.
    private async Task<bool> PostThenGetAsync(string path) {
        var post = await PostJsonAsync(path, "{}");
        if (post?.IsSuccessStatusCode == true) return true;
        var get = await CallAsync(path);
        return get?.IsSuccessStatusCode == true;
    }

    // POST (or legacy GET) /api/playlist/{name}/start
    public async Task<bool> StartPlaylistAsync(string name) {
        return await PostThenGetAsync($"/api/playlist/{Uri.EscapeDataString(name)}/start");
    }

    /// <summary>
    /// Starts a playlist looping (its lead-in runs once, the main section repeats) whatever its own
    /// repeat setting. Falls back to a plain start on FPP versions without the command.
    /// </summary>
    public async Task<bool> StartPlaylistRepeatingAsync(string name) {
        var res = await PostCommandAsync("Start Playlist", [name, "true", "false"]);
        if (res?.IsSuccessStatusCode == true) return true;
        return await StartPlaylistAsync(name);
    }

    /// <summary>
    /// Starts a playlist at a given item (1-based), keeping the playlist's own repeat setting.
    /// Falls back to a normal start from the top if FPP refuses.
    /// </summary>
    public async Task<bool> StartPlaylistAtItemAsync(string name, int item) {
        var repeat = false;
        var info = await CallAsync($"/api/playlist/{Uri.EscapeDataString(name)}");
        if (info?.IsSuccessStatusCode == true) {
            try {
                using var doc = JsonDocument.Parse(await info.Content.ReadAsStringAsync());
                if (doc.RootElement.TryGetProperty("repeat", out var r))
                    repeat = r.ValueKind == JsonValueKind.True || (r.ValueKind == JsonValueKind.Number && r.GetInt32() != 0)
                        || (r.ValueKind == JsonValueKind.String && r.GetString() is "1" or "true");
            } catch { /* keep default */ }
        }
        var res = await PostCommandAsync("Start Playlist At Item", [name, item.ToString(), repeat ? "true" : "false", "false"]);
        if (res?.IsSuccessStatusCode == true) return true;
        return await StartPlaylistAsync(name);
    }

    /// <summary>
    /// Asks FPP to stop the running playlist after the current item finishes (it then plays the
    /// playlist's lead-out and goes idle), instead of cutting the song off.
    /// </summary>
    public async Task<bool> StopGracefullyAsync() {
        var res = await PostCommandAsync("Stop Gracefully", ["false"]);
        if (res?.IsSuccessStatusCode == true) return true;
        return await PostThenGetAsync("/api/playlists/stopgracefully");
    }

    // POST (or legacy GET) /api/playlists/stop
    public async Task<bool> StopPlaylistAsync() {
        return await PostThenGetAsync("/api/playlists/stop");
    }

    // GET /api/playlist/{name} → parse entries from mainPlaylist section
    /// <summary>The songs in one FPP playlist, or null if FPP couldn't be read (so callers don't mistake a failure for an empty playlist).</summary>
    public async Task<List<(string SequenceName, string MediaName, double Duration)>?> GetPlaylistSequencesAsync(string name) {
        var response = await CallAsync($"/api/playlist/{Uri.EscapeDataString(name)}");
        if (response?.IsSuccessStatusCode != true) return null;
        var json = await response.Content.ReadAsStringAsync();

        var result = new List<(string, string, double)>();
        try {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            foreach (var sectionKey in new[] { "mainPlaylist", "main_playlist" }) {
                if (!root.TryGetProperty(sectionKey, out var section)) continue;
                if (section.ValueKind != JsonValueKind.Array) continue;

                foreach (var entry in section.EnumerateArray()) {
                    var seqName = string.Empty;
                    foreach (var key in new[] { "sequenceName", "sequence_name" })
                        if (entry.TryGetProperty(key, out var p)) { seqName = p.GetString() ?? ""; break; }

                    if (string.IsNullOrEmpty(seqName)) continue;

                    var mediaName = string.Empty;
                    foreach (var key in new[] { "mediaName", "media_name" })
                        if (entry.TryGetProperty(key, out var p)) { mediaName = p.GetString() ?? ""; break; }

                    double dur = 0;
                    if (entry.TryGetProperty("duration", out var d)) d.TryGetDouble(out dur);

                    result.Add((seqName, mediaName, dur));
                }
                break;
            }
        } catch (Exception ex) {
            logger.LogWarning("Failed to parse FPP playlist detail for '{Name}': {Message}", name, ex.Message);
            return null;
        }

        return result;
    }

    /// <summary>Reads one FPP setting (e.g. Latitude). Best effort: returns null if FPP doesn't answer.</summary>
    public async Task<string?> GetSettingAsync(string name) {
        var response = await CallAsync($"/api/settings/{Uri.EscapeDataString(name)}");
        if (response?.IsSuccessStatusCode != true) return null;
        var json = (await response.Content.ReadAsStringAsync()).Trim();
        try {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object) {
                foreach (var key in new[] { "value", name }) {
                    if (root.TryGetProperty(key, out var v)) return v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString();
                }
                return null;
            }
            return root.ValueKind == JsonValueKind.String ? root.GetString() : root.ToString();
        } catch {
            return json.Trim('"');
        }
    }

    // GET /api/schedule → array of schedule entries
    public async Task<List<FppScheduleEntry>> GetScheduleAsync() {
        var response = await CallAsync("/api/schedule");
        if (response?.IsSuccessStatusCode != true) return [];
        var json = await response.Content.ReadAsStringAsync();
        try { return JsonSerializer.Deserialize<List<FppScheduleEntry>>(json, _jsonOptions) ?? []; } catch { return []; }
    }

    // Maps FPP day integer to the weekday names it covers (0=Sunday..6=Saturday)
    public static IEnumerable<string> FppDayToDayNames(int day) {
        string[] all = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
        return day switch {
            >= 0 and <= 6 => [all[day]],
            7 => all,                                                              // Every Day
            8 => ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"],        // Weekdays
            9 => ["Saturday", "Sunday"],                                           // Weekends
            10 => ["Monday", "Wednesday", "Friday"],                               // Mon/Wed/Fri
            11 => ["Tuesday", "Thursday"],                                          // Tue/Thu
            12 => ["Monday", "Tuesday", "Wednesday", "Thursday"],                  // Mon–Thu
            13 => ["Friday", "Saturday"],                                           // Fri–Sat
            _ => []
        };
    }

    // GET /api/playlists → plain JSON array
    public async Task<List<string>> GetPlaylistsAsync() {
        var response = await CallAsync("/api/playlists");
        if (response?.IsSuccessStatusCode != true) return [];
        var json = await response.Content.ReadAsStringAsync();
        // xlq_* are this app's own temporary playlists, never something to pick or import
        try { return (JsonSerializer.Deserialize<List<string>>(json, _jsonOptions) ?? []).Where(n => !n.StartsWith("xlq_", StringComparison.OrdinalIgnoreCase)).ToList(); } catch { return []; }
    }

    // GET /api/sequence → plain JSON array of names
    public async Task<List<string>> GetSequencesAsync() {
        var response = await CallAsync("/api/sequence");
        if (response?.IsSuccessStatusCode != true) return [];
        var json = await response.Content.ReadAsStringAsync();
        try { return JsonSerializer.Deserialize<List<string>>(json, _jsonOptions) ?? []; } catch { return []; }
    }
}
