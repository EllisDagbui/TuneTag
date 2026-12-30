using TuneTag.Core.Models;

namespace TuneTag.Core.Services;

/// <summary>
/// Provides safe filename/folder organization previews, duplicate detection,
/// and artist/album naming inconsistency discovery without modifying files automatically.
/// </summary>
public sealed class LibraryOrganizerEngine
{
    private static readonly HashSet<string> ReservedWindowsNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    private static readonly char[] InvalidFileNameChars =
        Path.GetInvalidFileNameChars().Concat(['<', '>', ':', '"', '/', '\\', '|', '?', '*']).Distinct().ToArray();

    public IReadOnlyList<RenamePreviewItem> BuildRenamePreview(
        IEnumerable<TrackRecord> tracks,
        string fileNameTemplate,
        bool organizeIntoFolders,
        string? rootMusicDirectory = null,
        string? folderTemplate = null)
    {
        var previews = new List<RenamePreviewItem>();
        var targetPathCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var track in tracks)
        {
            var meta = track.ProposedMetadata ?? track.OriginalMetadata;
            string ext = Path.GetExtension(track.FilePath);
            string directory = Path.GetDirectoryName(track.FilePath) ?? string.Empty;

            string proposedPath;
            string? warning = null;

            if (string.IsNullOrWhiteSpace(meta.Title) || string.IsNullOrWhiteSpace(meta.Artist))
            {
                warning = "Missing Artist or Title metadata; fallback values used in preview.";
            }

            if (organizeIntoFolders)
            {
                string baseDir = !string.IsNullOrWhiteSpace(rootMusicDirectory) ? rootMusicDirectory : directory;
                string renderedRelative = RenderTemplate(
                    string.IsNullOrWhiteSpace(folderTemplate) ? "{Artist}/{Album}/{Track:00} - {Title}" : folderTemplate,
                    meta);

                var segments = renderedRelative
                    .Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries)
                    .Select(SanitizePathSegment)
                    .ToArray();

                string fileStem = segments.Length > 0 ? segments[^1] : SanitizePathSegment(Path.GetFileNameWithoutExtension(track.FileName));
                string folderPart = segments.Length > 1 ? Path.Combine(segments[..^1]) : string.Empty;
                proposedPath = Path.Combine(baseDir, folderPart, fileStem + ext);
            }
            else
            {
                string renderedName = SanitizePathSegment(RenderTemplate(
                    string.IsNullOrWhiteSpace(fileNameTemplate) ? "{Artist} - {Title}" : fileNameTemplate,
                    meta));
                proposedPath = Path.Combine(directory, renderedName + ext);
            }

            bool hasConflict = false;
            if (targetPathCounts.TryGetValue(proposedPath, out int existingCount))
            {
                hasConflict = true;
                targetPathCounts[proposedPath] = existingCount + 1;
                warning = "Destination filename collides with another track in this batch.";
            }
            else
            {
                targetPathCounts[proposedPath] = 1;
            }

            previews.Add(new RenamePreviewItem(
                track.Id,
                track.FilePath,
                proposedPath,
                hasConflict,
                warning));
        }

        return previews;
    }

    public IReadOnlyList<DuplicateGroup> DetectDuplicates(IEnumerable<TrackRecord> tracks)
    {
        var trackList = tracks.ToList();
        var groups = new List<DuplicateGroup>();
        var groupedTrackIds = new HashSet<string>(StringComparer.Ordinal);

        // 1. Exact acoustic fingerprint hash duplicates (most reliable)
        foreach (var fpGroup in trackList
            .Where(t => !string.IsNullOrWhiteSpace(t.FingerprintHash))
            .GroupBy(t => t.FingerprintHash!, StringComparer.Ordinal)
            .Where(g => g.Count() > 1))
        {
            var members = fpGroup.OrderByDescending(t => t.BitrateKbps).ThenByDescending(t => t.FileSizeBytes).ToList();
            groups.Add(new DuplicateGroup(
                $"fp:{fpGroup.Key}",
                "Matching Chromaprint audio fingerprint",
                members));
            foreach (var m in members) groupedTrackIds.Add(m.Id);
        }

        // 2. Normalized Artist + Title + similar duration fallback for un-fingerprinted tracks
        foreach (var metaGroup in trackList
            .Where(t => !groupedTrackIds.Contains(t.Id))
            .Select(t => new
            {
                Track = t,
                Meta = t.ProposedMetadata ?? t.OriginalMetadata
            })
            .Where(x => !ConfidenceScoringEngine.IsGenericPlaceholder(x.Meta.Artist) &&
                        !ConfidenceScoringEngine.IsGenericPlaceholder(x.Meta.Title))
            .GroupBy(x => $"{ConfidenceScoringEngine.NormalizeToken(x.Meta.Artist)}|{ConfidenceScoringEngine.NormalizeToken(x.Meta.Title)}")
            .Where(g => g.Count() > 1))
        {
            var members = metaGroup.Select(x => x.Track).OrderByDescending(t => t.BitrateKbps).ToList();
            double minDur = members.Min(m => m.DurationSeconds);
            double maxDur = members.Max(m => m.DurationSeconds);
            if (maxDur - minDur <= 8.0)
            {
                groups.Add(new DuplicateGroup(
                    $"meta:{metaGroup.Key}",
                    "Same Artist, Title, and duration (±8s)",
                    members));
            }
        }

        return groups;
    }

    public IReadOnlyList<(string CanonicalKey, IReadOnlyList<string> Variants)> FindInconsistentArtistNames(
        IEnumerable<TrackRecord> tracks)
    {
        return tracks
            .Select(t => t.OriginalMetadata.Artist)
            .Where(a => !string.IsNullOrWhiteSpace(a) && !ConfidenceScoringEngine.IsGenericPlaceholder(a))
            .GroupBy(ConfidenceScoringEngine.NormalizeToken)
            .Select(g => (CanonicalKey: g.Key, Variants: (IReadOnlyList<string>)g.Distinct(StringComparer.Ordinal).OrderBy(x => x).ToList()))
            .Where(x => x.Variants.Count > 1)
            .ToList();
    }

    public IReadOnlyList<(string CanonicalKey, IReadOnlyList<string> Variants)> FindInconsistentAlbumNames(
        IEnumerable<TrackRecord> tracks)
    {
        return tracks
            .Select(t => t.OriginalMetadata.Album)
            .Where(a => !string.IsNullOrWhiteSpace(a) && !ConfidenceScoringEngine.IsGenericPlaceholder(a))
            .GroupBy(ConfidenceScoringEngine.NormalizeToken)
            .Select(g => (CanonicalKey: g.Key, Variants: (IReadOnlyList<string>)g.Distinct(StringComparer.Ordinal).OrderBy(x => x).ToList()))
            .Where(x => x.Variants.Count > 1)
            .ToList();
    }

    public static string RenderTemplate(string template, AudioMetadataSnapshot meta)
    {
        string artist = string.IsNullOrWhiteSpace(meta.Artist) ? "Unknown Artist" : meta.Artist.Trim();
        string albumArtist = string.IsNullOrWhiteSpace(meta.AlbumArtist) ? artist : meta.AlbumArtist.Trim();
        string album = string.IsNullOrWhiteSpace(meta.Album) ? "Unknown Album" : meta.Album.Trim();
        string title = string.IsNullOrWhiteSpace(meta.Title) ? "Untitled" : meta.Title.Trim();
        string year = meta.Year?.ToString() ?? "0000";
        string track2 = meta.TrackNumber.HasValue ? meta.TrackNumber.Value.ToString("D2") : "00";
        string track1 = meta.TrackNumber.HasValue ? meta.TrackNumber.Value.ToString() : "0";
        string disc = meta.DiscNumber.HasValue ? meta.DiscNumber.Value.ToString() : "1";

        return template
            .Replace("{AlbumArtist}", albumArtist, StringComparison.OrdinalIgnoreCase)
            .Replace("{Artist}", artist, StringComparison.OrdinalIgnoreCase)
            .Replace("{Album}", album, StringComparison.OrdinalIgnoreCase)
            .Replace("{Title}", title, StringComparison.OrdinalIgnoreCase)
            .Replace("{Year}", year, StringComparison.OrdinalIgnoreCase)
            .Replace("{Track:00}", track2, StringComparison.OrdinalIgnoreCase)
            .Replace("{Track}", track1, StringComparison.OrdinalIgnoreCase)
            .Replace("{Disc}", disc, StringComparison.OrdinalIgnoreCase);
    }

    public static string SanitizePathSegment(string segment)
    {
        string cleaned = new string(segment.Select(c => InvalidFileNameChars.Contains(c) ? '_' : c).ToArray())
            .Trim()
            .TrimEnd('.');

        if (string.IsNullOrWhiteSpace(cleaned))
        {
            cleaned = "Untitled";
        }

        if (ReservedWindowsNames.Contains(cleaned))
        {
            cleaned = $"_{cleaned}";
        }

        return cleaned.Length > 120 ? cleaned[..120].TrimEnd() : cleaned;
    }
}
