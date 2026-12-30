using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using TuneTag.Core.Interfaces;
using TuneTag.Core.Models;

namespace TuneTag.Infrastructure.Api;

/// <summary>
/// Thread-safe minimum-interval rate limiter respecting AcoustID (3 req/s) and MusicBrainz (1 req/s) policies.
/// </summary>
public sealed class ApiRateLimiter : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly TimeSpan _minInterval;
    private DateTimeOffset _lastRequestUtc = DateTimeOffset.MinValue;

    public ApiRateLimiter(TimeSpan minInterval) => _minInterval = minInterval;

    public async Task WaitTurnAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var elapsed = DateTimeOffset.UtcNow - _lastRequestUtc;
            if (elapsed < _minInterval)
            {
                await Task.Delay(_minInterval - elapsed, ct).ConfigureAwait(false);
            }
            _lastRequestUtc = DateTimeOffset.UtcNow;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();
}

/// <summary>
/// AcoustID v2 API client (https://api.acoustid.org/v2/lookup).
/// Sends only the Chromaprint fingerprint and track duration — never the audio file itself.
/// </summary>
public sealed class AcoustIdClient : IAcoustIdClient, IDisposable
{
    private const string LookupEndpoint = "https://api.acoustid.org/v2/lookup";
    private readonly HttpClient _http;
    private readonly ApiRateLimiter _rateLimiter = new(TimeSpan.FromMilliseconds(360)); // <= 3 req/sec

    public AcoustIdClient(HttpClient httpClient)
    {
        _http = httpClient;
    }

    public async Task<IReadOnlyList<IdentificationCandidate>> LookupAsync(
        string fingerprint,
        int durationSeconds,
        string apiKey,
        CancellationToken ct = default)
    {
        string cleanedKey = apiKey.Trim().Trim('"', '\'');
        if (string.IsNullOrWhiteSpace(cleanedKey))
        {
            throw new InvalidOperationException(
                "AcoustID API key is not configured. Register a free Application API key at https://acoustid.org/new-application and paste it in Settings.");
        }

        await _rateLimiter.WaitTurnAsync(ct).ConfigureAwait(false);

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client"] = cleanedKey,
            ["duration"] = Math.Max(1, durationSeconds).ToString(),
            ["fingerprint"] = fingerprint,
            ["meta"] = "recordings recordingids releases releasegroups tracks"
        });

        using var req = new HttpRequestMessage(HttpMethod.Post, LookupEndpoint) { Content = form };
        req.Headers.UserAgent.Add(new ProductInfoHeaderValue("TuneTag", "1.0.0"));

        using var response = await _http.SendAsync(req, ct).ConfigureAwait(false);
        string json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new HttpRequestException("AcoustID rate limit reached (HTTP 429). Please retry shortly.", null, response.StatusCode);
        }

        if (!response.IsSuccessStatusCode)
        {
            try
            {
                using var errDoc = JsonDocument.Parse(json);
                if (errDoc.RootElement.TryGetProperty("error", out var err) &&
                    err.TryGetProperty("message", out var msg))
                {
                    throw new InvalidOperationException(FormatAcoustIdError(msg.GetString()));
                }
            }
            catch (JsonException)
            {
                // Fall through to HTTP status error
            }
            response.EnsureSuccessStatusCode();
        }

        return ParseAcoustIdResponse(json);
    }

    private static string FormatAcoustIdError(string? message)
    {
        string raw = string.IsNullOrWhiteSpace(message) ? "AcoustID returned an error." : message.Trim();
        if (raw.Contains("invalid api key", StringComparison.OrdinalIgnoreCase))
        {
            return "AcoustID error: invalid API key. Use an Application API key from acoustid.org/new-application (not a User key from acoustid.org/api-key) with no extra spaces or quotes.";
        }
        return $"AcoustID error: {raw}";
    }

    public static IReadOnlyList<IdentificationCandidate> ParseAcoustIdResponse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (root.TryGetProperty("status", out var statusProp) &&
            !string.Equals(statusProp.GetString(), "ok", StringComparison.OrdinalIgnoreCase))
        {
            string? msg = root.TryGetProperty("error", out var err) && err.TryGetProperty("message", out var m)
                ? m.GetString()
                : null;
            throw new InvalidOperationException(FormatAcoustIdError(msg));
        }

        if (!root.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var candidatesByRecording = new Dictionary<string, IdentificationCandidate>(StringComparer.OrdinalIgnoreCase);
        var supportCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var result in results.EnumerateArray())
        {
            double score = result.TryGetProperty("score", out var scoreProp) ? scoreProp.GetDouble() : 0.0;
            if (!result.TryGetProperty("recordings", out var recordings) || recordings.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var rec in recordings.EnumerateArray())
            {
                string? recId = rec.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
                if (string.IsNullOrWhiteSpace(recId)) continue;

                supportCounts[recId] = supportCounts.GetValueOrDefault(recId) + 1;

                string title = rec.TryGetProperty("title", out var tProp) ? tProp.GetString() ?? string.Empty : string.Empty;
                int? duration = rec.TryGetProperty("duration", out var dProp) && dProp.TryGetDouble(out double dVal)
                    ? (int)Math.Round(dVal)
                    : null;

                string artist = string.Empty;
                if (rec.TryGetProperty("artists", out var artists) && artists.ValueKind == JsonValueKind.Array)
                {
                    var names = artists.EnumerateArray()
                        .Select(a => a.TryGetProperty("name", out var n) ? n.GetString() : null)
                        .Where(n => !string.IsNullOrWhiteSpace(n));
                    artist = string.Join(", ", names);
                }

                string? releaseId = null;
                string album = string.Empty;
                int? year = null;
                int? trackNumber = null;
                int? discNumber = null;
                string? country = null;

                if (rec.TryGetProperty("releasegroups", out var rgs) && rgs.ValueKind == JsonValueKind.Array)
                {
                    foreach (var rg in rgs.EnumerateArray())
                    {
                        if (string.IsNullOrWhiteSpace(album) && rg.TryGetProperty("title", out var rgTitle))
                        {
                            album = rgTitle.GetString() ?? string.Empty;
                        }
                        if (rg.TryGetProperty("releases", out var rels) && rels.ValueKind == JsonValueKind.Array)
                        {
                            var firstRel = rels.EnumerateArray().FirstOrDefault();
                            if (firstRel.ValueKind == JsonValueKind.Object)
                            {
                                releaseId ??= firstRel.TryGetProperty("id", out var rid) ? rid.GetString() : null;
                                if (firstRel.TryGetProperty("date", out var dateObj) &&
                                    dateObj.TryGetProperty("year", out var yProp) &&
                                    yProp.TryGetInt32(out int yVal))
                                {
                                    year ??= yVal;
                                }
                                country ??= firstRel.TryGetProperty("country", out var cProp) ? cProp.GetString() : null;
                                if (firstRel.TryGetProperty("mediums", out var mediums) && mediums.ValueKind == JsonValueKind.Array)
                                {
                                    var med = mediums.EnumerateArray().FirstOrDefault();
                                    if (med.ValueKind == JsonValueKind.Object)
                                    {
                                        if (med.TryGetProperty("position", out var mPos) && mPos.TryGetInt32(out int dp))
                                            discNumber ??= dp;
                                        if (med.TryGetProperty("tracks", out var trks) && trks.ValueKind == JsonValueKind.Array)
                                        {
                                            var trk = trks.EnumerateArray().FirstOrDefault();
                                            if (trk.ValueKind == JsonValueKind.Object &&
                                                trk.TryGetProperty("position", out var tPos) &&
                                                tPos.TryGetInt32(out int tp))
                                            {
                                                trackNumber ??= tp;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        if (releaseId is not null) break;
                    }
                }

                if (!candidatesByRecording.TryGetValue(recId, out var existing) || score > existing.AcoustIdScore)
                {
                    candidatesByRecording[recId] = new IdentificationCandidate
                    {
                        RecordingId = recId,
                        ReleaseId = releaseId,
                        Title = title,
                        Artist = artist,
                        Album = album,
                        AlbumArtist = artist,
                        Year = year,
                        TrackNumber = trackNumber,
                        DiscNumber = discNumber,
                        DurationSeconds = duration,
                        AcoustIdScore = score,
                        SupportingFingerprintMatches = supportCounts[recId],
                        ReleaseCountry = country,
                        ArtworkUrl = releaseId is not null
                            ? $"https://coverartarchive.org/release/{releaseId}/front-500"
                            : null
                    };
                }
            }
        }

        return candidatesByRecording.Values
            .Select(c => c with { SupportingFingerprintMatches = supportCounts.GetValueOrDefault(c.RecordingId, 1) })
            .OrderByDescending(c => c.AcoustIdScore)
            .ThenByDescending(c => c.SupportingFingerprintMatches)
            .ToList();
    }

    public void Dispose() => _rateLimiter.Dispose();
}

/// <summary>
/// MusicBrainz WS/2 API client respecting the strict 1 request/second rate limit
/// and mandatory descriptive User-Agent header.
/// </summary>
public sealed class MusicBrainzClient : IMusicBrainzClient, IDisposable
{
    private const string BaseUrl = "https://musicbrainz.org/ws/2/recording/";
    private readonly HttpClient _http;
    private readonly ApiRateLimiter _rateLimiter = new(TimeSpan.FromMilliseconds(1250));
    private const int MaxAttempts = 3;

    public MusicBrainzClient(HttpClient httpClient)
    {
        _http = httpClient;
    }

    public async Task<IdentificationCandidate?> EnrichRecordingAsync(
        IdentificationCandidate candidate,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(candidate.RecordingId)) return candidate;

        string url = $"{BaseUrl}{Uri.EscapeDataString(candidate.RecordingId)}?inc=artists+releases+release-groups+genres+media&fmt=json";

        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            await _rateLimiter.WaitTurnAsync(ct).ConfigureAwait(false);

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.UserAgent.Clear();
            req.Headers.UserAgent.Add(new ProductInfoHeaderValue("TuneTag", "1.0.0"));
            req.Headers.UserAgent.Add(new ProductInfoHeaderValue("(https://github.com/EllisDagbui/TuneTag)"));
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _http.SendAsync(req, ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return candidate;
            }

            if (response.StatusCode == HttpStatusCode.ServiceUnavailable || response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                if (attempt == MaxAttempts)
                {
                    // Preserve the valid AcoustID candidate instead of failing the whole track.
                    return candidate;
                }

                TimeSpan delay = TimeSpan.FromMilliseconds(1500 * attempt);
                if (response.Headers.RetryAfter?.Delta is TimeSpan retryDelta && retryDelta > TimeSpan.Zero)
                {
                    delay = retryDelta > TimeSpan.FromSeconds(6) ? TimeSpan.FromSeconds(6) : retryDelta;
                }
                else if (response.Headers.RetryAfter?.Date is DateTimeOffset retryDate)
                {
                    var diff = retryDate - DateTimeOffset.UtcNow;
                    if (diff > TimeSpan.Zero)
                    {
                        delay = diff > TimeSpan.FromSeconds(6) ? TimeSpan.FromSeconds(6) : diff;
                    }
                }

                await Task.Delay(delay, ct).ConfigureAwait(false);
                continue;
            }

            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return ParseRecordingJson(json, candidate);
        }

        return candidate;
    }

    public static IdentificationCandidate ParseRecordingJson(string json, IdentificationCandidate seed)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        string title = root.TryGetProperty("title", out var tProp) && !string.IsNullOrWhiteSpace(tProp.GetString())
            ? tProp.GetString()!
            : seed.Title;

        string? disambiguation = root.TryGetProperty("disambiguation", out var disProp)
            ? disProp.GetString()
            : seed.Disambiguation;

        int? durationSec = root.TryGetProperty("length", out var lenProp) && lenProp.TryGetInt64(out long ms)
            ? (int)Math.Round(ms / 1000.0)
            : seed.DurationSeconds;

        string artist = seed.Artist;
        if (root.TryGetProperty("artist-credit", out var credits) && credits.ValueKind == JsonValueKind.Array)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in credits.EnumerateArray())
            {
                if (c.TryGetProperty("name", out var n)) sb.Append(n.GetString());
                if (c.TryGetProperty("joinphrase", out var jp)) sb.Append(jp.GetString());
            }
            if (sb.Length > 0) artist = sb.ToString().Trim();
        }

        string genre = seed.Genre;
        if (root.TryGetProperty("genres", out var genres) && genres.ValueKind == JsonValueKind.Array)
        {
            var topGenre = genres.EnumerateArray()
                .OrderByDescending(g => g.TryGetProperty("count", out var cnt) && cnt.TryGetInt32(out int v) ? v : 0)
                .Select(g => g.TryGetProperty("name", out var gn) ? gn.GetString() : null)
                .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
            if (!string.IsNullOrWhiteSpace(topGenre)) genre = topGenre;
        }

        string album = seed.Album;
        string? releaseId = seed.ReleaseId;
        int? year = seed.Year;
        int? trackNumber = seed.TrackNumber;
        int? discNumber = seed.DiscNumber;
        string? country = seed.ReleaseCountry;

        if (root.TryGetProperty("releases", out var releases) && releases.ValueKind == JsonValueKind.Array)
        {
            // Prefer official studio album releases over bootlegs/compilations
            JsonElement? bestRelease = null;
            foreach (var rel in releases.EnumerateArray())
            {
                string status = rel.TryGetProperty("status", out var st) ? st.GetString() ?? "" : "";
                if (bestRelease is null || string.Equals(status, "Official", StringComparison.OrdinalIgnoreCase))
                {
                    bestRelease = rel;
                    if (string.Equals(status, "Official", StringComparison.OrdinalIgnoreCase)) break;
                }
            }

            if (bestRelease is JsonElement br)
            {
                releaseId = br.TryGetProperty("id", out var rid) ? rid.GetString() : releaseId;
                if (br.TryGetProperty("title", out var rt) && !string.IsNullOrWhiteSpace(rt.GetString()))
                    album = rt.GetString()!;
                if (br.TryGetProperty("date", out var dateStr) && dateStr.GetString() is { Length: >= 4 } ds &&
                    int.TryParse(ds[..4], out int parsedYear))
                    year = parsedYear;
                country = br.TryGetProperty("country", out var cProp) ? cProp.GetString() : country;

                if (br.TryGetProperty("media", out var media) && media.ValueKind == JsonValueKind.Array)
                {
                    var firstMed = media.EnumerateArray().FirstOrDefault();
                    if (firstMed.ValueKind == JsonValueKind.Object)
                    {
                        if (firstMed.TryGetProperty("position", out var mp) && mp.TryGetInt32(out int dp))
                            discNumber = dp;
                        if (firstMed.TryGetProperty("track", out var tracks) && tracks.ValueKind == JsonValueKind.Array)
                        {
                            var trk = tracks.EnumerateArray().FirstOrDefault();
                            if (trk.ValueKind == JsonValueKind.Object &&
                                trk.TryGetProperty("position", out var tp) &&
                                tp.TryGetInt32(out int tNum))
                            {
                                trackNumber = tNum;
                            }
                        }
                    }
                }
            }
        }

        return seed with
        {
            Title = title,
            Artist = artist,
            Album = album,
            AlbumArtist = string.IsNullOrWhiteSpace(seed.AlbumArtist) ? artist : seed.AlbumArtist,
            Year = year,
            Genre = genre,
            TrackNumber = trackNumber,
            DiscNumber = discNumber,
            DurationSeconds = durationSec,
            ReleaseId = releaseId,
            Disambiguation = disambiguation,
            ReleaseCountry = country,
            ArtworkUrl = releaseId is not null ? $"https://coverartarchive.org/release/{releaseId}/front-500" : null
        };
    }

    public void Dispose() => _rateLimiter.Dispose();
}

/// <summary>
/// Cover Art Archive client retrieving front cover images by MusicBrainz Release MBID.
/// </summary>
public sealed class CoverArtArchiveClient : ICoverArtClient
{
    private const int MaxArtworkBytes = 10 * 1024 * 1024; // 10 MB safety cap
    private readonly HttpClient _http;

    public CoverArtArchiveClient(HttpClient httpClient)
    {
        _http = httpClient;
    }

    public async Task<ArtworkDownloadResult> DownloadFrontCoverAsync(
        string releaseMbid,
        int maxDimensionPx = 500,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(releaseMbid))
        {
            return new ArtworkDownloadResult(false, null, null, "No MusicBrainz release ID available for cover art lookup.");
        }

        string suffix = maxDimensionPx <= 250 ? "front-250" : maxDimensionPx <= 500 ? "front-500" : "front";
        string url = $"https://coverartarchive.org/release/{Uri.EscapeDataString(releaseMbid)}/{suffix}";

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.UserAgent.Add(new ProductInfoHeaderValue("TuneTag", "1.0.0"));

            using var response = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new ArtworkDownloadResult(false, null, null, "No front cover artwork exists in Cover Art Archive for this release.");
            }

            if (!response.IsSuccessStatusCode)
            {
                return new ArtworkDownloadResult(false, null, null, $"Cover Art Archive returned HTTP {(int)response.StatusCode}.");
            }

            if (response.Content.Headers.ContentLength is > MaxArtworkBytes)
            {
                return new ArtworkDownloadResult(false, null, null, "Artwork exceeds the 10 MB maximum size limit.");
            }

            byte[] bytes = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            if (bytes.Length == 0 || bytes.Length > MaxArtworkBytes)
            {
                return new ArtworkDownloadResult(false, null, null, "Downloaded artwork payload was empty or oversized.");
            }

            string mime = response.Content.Headers.ContentType?.MediaType ?? "image/jpeg";
            return new ArtworkDownloadResult(true, bytes, mime, null);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return new ArtworkDownloadResult(false, null, null, "Cover art download timed out.");
        }
        catch (HttpRequestException ex)
        {
            return new ArtworkDownloadResult(false, null, null, $"Artwork download failed (network unavailable or server error): {ex.Message}");
        }
    }
}
