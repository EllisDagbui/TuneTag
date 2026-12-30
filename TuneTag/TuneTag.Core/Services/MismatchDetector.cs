using System.Text.RegularExpressions;
using TuneTag.Core.Models;

namespace TuneTag.Core.Services;

/// <summary>
/// Compares original filename and existing audio tags against proposed MusicBrainz/AcoustID results.
/// Explicitly distinguishes generic filenames (e.g. "Audio 1.mp3", "Track 01.flac") from
/// conflicting artist/song filenames and detects live, remix, and clean/explicit version variances.
/// </summary>
public sealed partial class MismatchDetector
{
    [GeneratedRegex(@"^(?:audio|track|song|recording|voice|clip|untitled|file|music|rec|sample)[\s_\-#]*\d*$|^[\d\s_\-#]+$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GenericFilenameRegex();

    [GeneratedRegex(@"^\d{1,3}[\s._\-]+", RegexOptions.Compiled)]
    private static partial Regex LeadingTrackNumberRegex();

    private static readonly string[] LiveMarkers = ["live", "concert", "unplugged", "acoustic live", "at wembley", "tour"];
    private static readonly string[] RemixMarkers = ["remix", "mix", "edit", "dub", "instrumental", "karaoke", "acoustic", "demo", "remaster", "vip"];
    private static readonly string[] CleanMarkers = ["clean", "radio edit", "censored", "edited"];
    private static readonly string[] ExplicitMarkers = ["explicit", "uncensored", "parental advisory"];

    public MismatchAnalysis Analyze(
        TrackRecord track,
        IdentificationCandidate? proposed,
        IReadOnlyList<IdentificationCandidate> allCandidates)
    {
        if (proposed is null)
        {
            bool genericUnidentified = IsGenericFilename(track.FileName);
            return new MismatchAnalysis
            {
                Flags = genericUnidentified ? MismatchFlags.GenericFilename : MismatchFlags.None,
                FilenameStatus = genericUnidentified ? "Generic filename" : "Unverified",
                MetadataStatus = "Unidentified",
                PrimaryNotice = genericUnidentified ? "Generic filename — song not yet identified." : "Song not identified.",
                Details = genericUnidentified
                    ? ["Filename does not contain descriptive artist or title information."]
                    : ["No reliable identification match available for comparison."]
            };
        }

        var flags = MismatchFlags.None;
        var details = new List<string>();
        string stem = Path.GetFileNameWithoutExtension(track.FileName).Trim();
        string cleanedStem = LeadingTrackNumberRegex().Replace(stem, string.Empty).Trim();

        // 1. Filename analysis
        string filenameStatus;
        if (IsGenericFilename(track.FileName))
        {
            flags |= MismatchFlags.GenericFilename;
            filenameStatus = "Generic filename";
            details.Add($"Generic filename \"{track.FileName}\" does not identify the song \"{proposed.Title}\" by {proposed.Artist}.");
        }
        else
        {
            var (parsedArtist, parsedTitle) = ParseArtistTitleFromFilename(cleanedStem);
            bool titleMatches = MatchesAnySegment(cleanedStem, parsedTitle, proposed.Title);
            bool artistMatches = parsedArtist is null
                ? ConfidenceScoringEngine.NormalizeToken(cleanedStem).Contains(
                    ConfidenceScoringEngine.NormalizeToken(proposed.Artist), StringComparison.Ordinal)
                : ConfidenceScoringEngine.StringSimilarity(parsedArtist, proposed.Artist) >= 0.72;

            if (parsedArtist is not null && !artistMatches)
            {
                flags |= MismatchFlags.FilenameDifferentArtist;
                details.Add($"Filename indicates artist \"{parsedArtist}\", but audio identified as \"{proposed.Artist}\".");
            }

            if (!titleMatches)
            {
                flags |= MismatchFlags.FilenameDifferentTitle;
                details.Add($"Filename does not match identified song \"{proposed.Title}\".");
            }

            filenameStatus = (flags.HasFlag(MismatchFlags.FilenameDifferentArtist), flags.HasFlag(MismatchFlags.FilenameDifferentTitle)) switch
            {
                (true, true) => "Filename artist & song mismatch",
                (true, false) => "Filename artist mismatch",
                (false, true) => "Filename song mismatch",
                _ => "Filename matches"
            };
        }

        // 2. Existing metadata tag comparison
        var orig = track.OriginalMetadata;
        bool hasOrigArtist = !ConfidenceScoringEngine.IsGenericPlaceholder(orig.Artist);
        bool hasOrigTitle = !ConfidenceScoringEngine.IsGenericPlaceholder(orig.Title);
        bool hasOrigAlbum = !ConfidenceScoringEngine.IsGenericPlaceholder(orig.Album);

        if (hasOrigArtist && ConfidenceScoringEngine.StringSimilarity(orig.Artist, proposed.Artist) < 0.72)
        {
            flags |= MismatchFlags.MetadataArtistConflict;
            details.Add($"Existing artist tag \"{orig.Artist}\" conflicts with identified artist \"{proposed.Artist}\".");
        }

        if (hasOrigTitle && ConfidenceScoringEngine.StringSimilarity(orig.Title, proposed.Title) < 0.72)
        {
            flags |= MismatchFlags.MetadataTitleConflict;
            details.Add($"Existing title tag \"{orig.Title}\" conflicts with identified title \"{proposed.Title}\".");
        }

        if (hasOrigAlbum && !string.IsNullOrWhiteSpace(proposed.Album) &&
            ConfidenceScoringEngine.StringSimilarity(orig.Album, proposed.Album) < 0.65)
        {
            flags |= MismatchFlags.MetadataAlbumConflict;
            details.Add($"Existing album tag \"{orig.Album}\" conflicts with identified release \"{proposed.Album}\".");
        }

        string metadataStatus;
        if (!hasOrigArtist && !hasOrigTitle && !hasOrigAlbum)
        {
            metadataStatus = "Original tags missing";
        }
        else if (flags.HasFlag(MismatchFlags.MetadataArtistConflict) ||
                 flags.HasFlag(MismatchFlags.MetadataTitleConflict) ||
                 flags.HasFlag(MismatchFlags.MetadataAlbumConflict))
        {
            metadataStatus = "Metadata conflict detected";
        }
        else
        {
            metadataStatus = "Metadata matches";
        }

        // 3. Multiple competing recordings
        int distinctRecordings = allCandidates
            .Select(c => $"{ConfidenceScoringEngine.NormalizeToken(c.Artist)}|{ConfidenceScoringEngine.NormalizeToken(c.Title)}")
            .Distinct()
            .Count();

        if (distinctRecordings > 1)
        {
            flags |= MismatchFlags.MultipleCompetingRecordings;
            details.Add($"{distinctRecordings} distinct recordings matched this audio fingerprint; verify the selected candidate.");
        }

        // 4. Version / edition discrepancy detection (Live vs Studio, Remix/Alternate, Clean vs Explicit)
        string origCombined = $"{track.FileName} {orig.Title} {orig.Album}".ToLowerInvariant();
        string propCombined = $"{proposed.Title} {proposed.Album} {proposed.Disambiguation}".ToLowerInvariant();

        if (HasMarkerDiscrepancy(origCombined, propCombined, LiveMarkers))
        {
            flags |= MismatchFlags.PossibleLiveVsStudio;
            details.Add("Possible live vs. studio recording difference between file metadata and identified release.");
        }

        if (HasMarkerDiscrepancy(origCombined, propCombined, RemixMarkers))
        {
            flags |= MismatchFlags.PossibleRemixOrAlternate;
            details.Add("Possible remix, acoustic, remaster, or alternate version difference detected.");
        }

        if (HasMarkerDiscrepancy(origCombined, propCombined, CleanMarkers) ||
            HasMarkerDiscrepancy(origCombined, propCombined, ExplicitMarkers))
        {
            flags |= MismatchFlags.PossibleCleanVsExplicit;
            details.Add("Clean vs. explicit edition marker differs; verify release before applying tags.");
        }

        string primaryNotice = flags switch
        {
            var f when f.HasFlag(MismatchFlags.FilenameDifferentArtist) || f.HasFlag(MismatchFlags.FilenameDifferentTitle)
                => "Filename does not match identified song.",
            var f when f.HasFlag(MismatchFlags.MetadataArtistConflict) || f.HasFlag(MismatchFlags.MetadataTitleConflict)
                => "Existing tags conflict with identified song.",
            var f when f.HasFlag(MismatchFlags.GenericFilename)
                => "Generic filename — filename does not match identified song.",
            var f when f.HasFlag(MismatchFlags.MultipleCompetingRecordings)
                => "Multiple possible recordings exist — review alternatives.",
            var f when f.HasFlag(MismatchFlags.MetadataAlbumConflict)
                => "Album release differs from existing album tag.",
            var f when f.HasFlag(MismatchFlags.PossibleLiveVsStudio) || f.HasFlag(MismatchFlags.PossibleRemixOrAlternate) || f.HasFlag(MismatchFlags.PossibleCleanVsExplicit)
                => "Possible edition/version difference (live, remix, or clean/explicit).",
            _ => "Filename and metadata align with identified song."
        };

        return new MismatchAnalysis
        {
            Flags = flags,
            FilenameStatus = filenameStatus,
            MetadataStatus = metadataStatus,
            PrimaryNotice = primaryNotice,
            Details = details
        };
    }

    public static bool IsGenericFilename(string fileName)
    {
        string stem = Path.GetFileNameWithoutExtension(fileName).Trim();
        if (string.IsNullOrWhiteSpace(stem)) return true;
        return GenericFilenameRegex().IsMatch(stem);
    }

    public static bool MatchesFilter(TrackRecord track, LibraryFilterKind filter) => filter switch
    {
        LibraryFilterKind.All => true,
        LibraryFilterKind.MatchingInformation =>
            track.Confidence.Level is ConfidenceLevel.VeryHigh or ConfidenceLevel.High &&
            !track.Mismatch.HasFilenameMismatch &&
            !track.Mismatch.HasMetadataMismatch &&
            !track.Mismatch.IsGenericFilename,
        LibraryFilterKind.FilenameMismatch => track.Mismatch.HasFilenameMismatch,
        LibraryFilterKind.MetadataMismatch => track.Mismatch.HasMetadataMismatch,
        LibraryFilterKind.GenericFilename => track.Mismatch.IsGenericFilename,
        LibraryFilterKind.MultipleMatches => track.Mismatch.Flags.HasFlag(MismatchFlags.MultipleCompetingRecordings) || track.Candidates.Count > 1,
        LibraryFilterKind.NeedsReview =>
            track.Confidence.RequiresUserReview ||
            track.Mismatch.HasFilenameMismatch ||
            track.Mismatch.HasMetadataMismatch ||
            track.Mismatch.HasVersionWarning,
        LibraryFilterKind.Unidentified => track.Confidence.Level == ConfidenceLevel.Unidentified,
        LibraryFilterKind.MissingArtwork => !track.OriginalMetadata.HasArtwork,
        LibraryFilterKind.MissingMetadata =>
            string.IsNullOrWhiteSpace(track.OriginalMetadata.Title) ||
            string.IsNullOrWhiteSpace(track.OriginalMetadata.Artist) ||
            string.IsNullOrWhiteSpace(track.OriginalMetadata.Album),
        _ => true
    };

    private static (string? Artist, string Title) ParseArtistTitleFromFilename(string stem)
    {
        string[] separators = [" - ", " – ", " — ", " _ "];
        foreach (string sep in separators)
        {
            int idx = stem.IndexOf(sep, StringComparison.Ordinal);
            if (idx > 0 && idx < stem.Length - sep.Length)
            {
                string left = stem[..idx].Trim();
                string right = stem[(idx + sep.Length)..].Trim();
                if (!string.IsNullOrWhiteSpace(left) && !string.IsNullOrWhiteSpace(right))
                {
                    return (left, right);
                }
            }
        }
        return (null, stem);
    }

    private static bool MatchesAnySegment(string fullStem, string parsedTitle, string identifiedTitle)
    {
        if (ConfidenceScoringEngine.StringSimilarity(parsedTitle, identifiedTitle) >= 0.70) return true;
        string normStem = ConfidenceScoringEngine.NormalizeToken(fullStem);
        string normTitle = ConfidenceScoringEngine.NormalizeToken(identifiedTitle);
        return !string.IsNullOrEmpty(normTitle) && normStem.Contains(normTitle, StringComparison.Ordinal);
    }

    private static bool HasMarkerDiscrepancy(string orig, string proposed, string[] markers)
    {
        bool origHas = markers.Any(m => orig.Contains(m, StringComparison.OrdinalIgnoreCase));
        bool propHas = markers.Any(m => proposed.Contains(m, StringComparison.OrdinalIgnoreCase));
        return origHas != propHas;
    }
}
