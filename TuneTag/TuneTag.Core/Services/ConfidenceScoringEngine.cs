using TuneTag.Core.Models;

namespace TuneTag.Core.Services;

/// <summary>
/// Documented internal evidence-based confidence scoring engine.
/// Produces deterministic scores derived strictly from observable fingerprint,
/// MusicBrainz recording agreement, metadata completeness, and existing tag evidence.
/// Scores are internal TuneTag certainty classifications, not official AcoustID probabilities.
/// </summary>
public sealed class ConfidenceScoringEngine
{
    public ConfidenceAssessment Evaluate(
        TrackRecord track,
        IReadOnlyList<IdentificationCandidate> candidates,
        IdentificationCandidate? selectedCandidate,
        ConfidenceThresholds? thresholds = null)
    {
        thresholds ??= new ConfidenceThresholds();

        if (selectedCandidate is null || candidates.Count == 0)
        {
            return new ConfidenceAssessment
            {
                OverallPercentage = 0,
                Level = ConfidenceLevel.Unidentified,
                FingerprintConfidenceScore = 0,
                MetadataCompletenessScore = 0,
                ExistingTagAgreementScore = 0,
                RequiresUserReview = true,
                SummaryLabel = "Unidentified",
                Explanation = "No reliable AcoustID fingerprint match or MusicBrainz recording was returned.",
                EvidenceFactors =
                [
                    "AcoustID returned zero qualifying recordings.",
                    "Manual identification or metadata editing is required."
                ]
            };
        }

        var factors = new List<string>();

        // 1. Fingerprint Identification Confidence (0-100)
        double rawAcoustId = Math.Clamp(selectedCandidate.AcoustIdScore, 0.0, 1.0);
        double fpBase = rawAcoustId * 75.0; // Up to 75 pts from raw fingerprint similarity
        factors.Add($"AcoustID fingerprint match score: {rawAcoustId:P1} ({fpBase:F1}/75 pts).");

        // Supporting fingerprint submissions (up to 10 pts)
        double supportBonus = selectedCandidate.SupportingFingerprintMatches switch
        {
            >= 10 => 10.0,
            >= 5 => 8.0,
            >= 2 => 5.0,
            1 => 2.0,
            _ => 0.0
        };
        factors.Add($"Supporting fingerprint submissions: {selectedCandidate.SupportingFingerprintMatches} (+{supportBonus:F1}/10 pts).");

        // Duration consistency with audio file (up to 8 pts, penalty if diverging > 15s)
        double durationScore = 4.0;
        if (selectedCandidate.DurationSeconds is int candDur && candDur > 0 && track.DurationSeconds > 0)
        {
            double diff = Math.Abs(candDur - track.DurationSeconds);
            if (diff <= 3.0)
            {
                durationScore = 8.0;
                factors.Add($"Track duration closely matches MusicBrainz recording ({diff:F1}s difference, +8.0 pts).");
            }
            else if (diff <= 10.0)
            {
                durationScore = 5.0;
                factors.Add($"Track duration within acceptable range ({diff:F1}s difference, +5.0 pts).");
            }
            else
            {
                durationScore = -8.0;
                factors.Add($"Track duration differs by {diff:F1}s — may indicate radio edit, extended mix, or live version (-8.0 pts).");
            }
        }

        // Competing recordings penalty & recording agreement (up to +7 pts or down to -22 pts)
        var distinctRecordings = candidates
            .GroupBy(c => NormalizeKey(c.Artist, c.Title))
            .ToList();

        double agreementDelta;
        if (distinctRecordings.Count == 1)
        {
            agreementDelta = 7.0;
            factors.Add("All returned recordings agree on the same song and artist (+7.0 pts).");
        }
        else
        {
            double secondBestScore = candidates
                .Where(c => NormalizeKey(c.Artist, c.Title) != NormalizeKey(selectedCandidate.Artist, selectedCandidate.Title))
                .Select(c => c.AcoustIdScore)
                .DefaultIfEmpty(0)
                .Max();

            double margin = rawAcoustId - secondBestScore;
            if (margin < 0.05)
            {
                agreementDelta = -18.0;
                factors.Add($"Multiple competing recordings with nearly identical fingerprint scores (margin {margin:P1}, -18.0 pts).");
            }
            else if (margin < 0.15)
            {
                agreementDelta = -9.0;
                factors.Add($"Competing recordings exist with moderate score separation (margin {margin:P1}, -9.0 pts).");
            }
            else
            {
                agreementDelta = 0.0;
                factors.Add($"Alternative recordings exist but top candidate leads clearly (margin {margin:P1}).");
            }
        }

        int fingerprintConfidence = (int)Math.Round(Math.Clamp(fpBase + supportBonus + durationScore + agreementDelta, 0.0, 100.0));

        // 2. Metadata Completeness Score (0-100) — tracked separately from fingerprint confidence
        int completeness = 0;
        if (!string.IsNullOrWhiteSpace(selectedCandidate.Title)) completeness += 25;
        if (!string.IsNullOrWhiteSpace(selectedCandidate.Artist)) completeness += 25;
        if (!string.IsNullOrWhiteSpace(selectedCandidate.Album)) completeness += 18;
        if (selectedCandidate.Year is >= 1900 and <= 2100) completeness += 12;
        if (!string.IsNullOrWhiteSpace(selectedCandidate.ReleaseId)) completeness += 10;
        if (selectedCandidate.TrackNumber is > 0) completeness += 5;
        if (!string.IsNullOrWhiteSpace(selectedCandidate.Genre)) completeness += 5;
        factors.Add($"MusicBrainz metadata completeness: {completeness}% (tracked independently from fingerprint accuracy).");

        // 3. Existing Filename & Tag Agreement Score (0-100)
        int tagAgreement = ComputeExistingTagAgreement(track, selectedCandidate, out string agreementNote);
        factors.Add(agreementNote);

        // Weighted internal overall certainty:
        // Fingerprint evidence dominates (75%), metadata consistency (15%), tag agreement/penalty (10%).
        // Crucially, missing original tags or generic filenames must NOT artificially punish a genuine fingerprint match.
        bool hasMeaningfulExistingTags =
            !string.IsNullOrWhiteSpace(track.OriginalMetadata.Title) &&
            !IsGenericPlaceholder(track.OriginalMetadata.Title) &&
            !string.IsNullOrWhiteSpace(track.OriginalMetadata.Artist) &&
            !IsGenericPlaceholder(track.OriginalMetadata.Artist);

        double overallRaw;
        if (hasMeaningfulExistingTags)
        {
            overallRaw = (fingerprintConfidence * 0.78) + (completeness * 0.12) + (tagAgreement * 0.10);
            if (tagAgreement < 30 && fingerprintConfidence < 92)
            {
                // Conflicting existing tags on a non-overwhelming fingerprint warrant caution
                overallRaw -= 8.0;
                factors.Add("Existing metadata conflicts with proposed recording; reduced certainty so user reviews before applying (-8.0 pts).");
            }
        }
        else
        {
            // No meaningful original metadata (e.g. Audio 1.mp3 with empty tags): rely on fingerprint + MB consistency
            overallRaw = (fingerprintConfidence * 0.86) + (completeness * 0.14);
        }

        // Guardrail: Strong fingerprint match with competing recordings cannot be Very High
        if (distinctRecordings.Count > 1 && overallRaw >= thresholds.VeryHighMinimum)
        {
            overallRaw = thresholds.VeryHighMinimum - 1;
            factors.Add("Capped below Very High because multiple candidate recordings were returned.");
        }

        int overallPct = (int)Math.Round(Math.Clamp(overallRaw, 0.0, 100.0));
        var level = Classify(overallPct, thresholds);

        bool requiresReview = level is ConfidenceLevel.Low or ConfidenceLevel.Medium or ConfidenceLevel.Unidentified
                              || distinctRecordings.Count > 1
                              || (hasMeaningfulExistingTags && tagAgreement < 40);

        string summaryLabel = level switch
        {
            ConfidenceLevel.VeryHigh => "Very High",
            ConfidenceLevel.High => "High",
            ConfidenceLevel.Medium => "Medium — Needs Review",
            ConfidenceLevel.Low => "Low — Uncertain",
            _ => "Unidentified"
        };

        string explanation = level switch
        {
            ConfidenceLevel.VeryHigh =>
                $"Internal TuneTag score ({overallPct}%): strong fingerprint alignment ({fingerprintConfidence}%), consistent MusicBrainz release metadata ({completeness}%), and no competing recordings.",
            ConfidenceLevel.High =>
                $"Internal TuneTag score ({overallPct}%): reliable fingerprint match ({fingerprintConfidence}%). Review album/release details before bulk apply.",
            ConfidenceLevel.Medium =>
                $"Internal TuneTag score ({overallPct}%): moderate evidence ({fingerprintConfidence}% fingerprint, {completeness}% metadata completeness). Manual confirmation recommended.",
            ConfidenceLevel.Low =>
                $"Internal TuneTag score ({overallPct}%): weak or conflicting evidence. Do not apply automatically without inspecting alternatives.",
            _ => "No reliable match found."
        };

        return new ConfidenceAssessment
        {
            OverallPercentage = overallPct,
            Level = level,
            FingerprintConfidenceScore = fingerprintConfidence,
            MetadataCompletenessScore = completeness,
            ExistingTagAgreementScore = tagAgreement,
            RequiresUserReview = requiresReview,
            SummaryLabel = summaryLabel,
            Explanation = explanation,
            EvidenceFactors = factors
        };
    }

    public static ConfidenceLevel Classify(int percentage, ConfidenceThresholds thresholds)
    {
        if (percentage <= 0) return ConfidenceLevel.Unidentified;
        if (percentage >= thresholds.VeryHighMinimum) return ConfidenceLevel.VeryHigh;
        if (percentage >= thresholds.HighMinimum) return ConfidenceLevel.High;
        if (percentage >= thresholds.MediumMinimum) return ConfidenceLevel.Medium;
        return ConfidenceLevel.Low;
    }

    private static int ComputeExistingTagAgreement(
        TrackRecord track,
        IdentificationCandidate candidate,
        out string note)
    {
        var orig = track.OriginalMetadata;
        bool hasTitle = !string.IsNullOrWhiteSpace(orig.Title) && !IsGenericPlaceholder(orig.Title);
        bool hasArtist = !string.IsNullOrWhiteSpace(orig.Artist) && !IsGenericPlaceholder(orig.Artist);
        bool hasAlbum = !string.IsNullOrWhiteSpace(orig.Album) && !IsGenericPlaceholder(orig.Album);

        if (!hasTitle && !hasArtist && !hasAlbum)
        {
            note = "Original tags are empty or generic; agreement marked neutral (50%) so empty files can still be identified from audio.";
            return 50;
        }

        double totalWeight = 0;
        double matchedWeight = 0;

        if (hasTitle)
        {
            totalWeight += 0.45;
            matchedWeight += 0.45 * StringSimilarity(orig.Title, candidate.Title);
        }
        if (hasArtist)
        {
            totalWeight += 0.40;
            matchedWeight += 0.40 * StringSimilarity(orig.Artist, candidate.Artist);
        }
        if (hasAlbum)
        {
            totalWeight += 0.15;
            matchedWeight += 0.15 * StringSimilarity(orig.Album, candidate.Album);
        }

        int score = totalWeight > 0 ? (int)Math.Round((matchedWeight / totalWeight) * 100.0) : 50;
        note = $"Agreement with existing metadata tags: {score}%.";
        return score;
    }

    public static double StringSimilarity(string a, string b)
    {
        string na = NormalizeToken(a);
        string nb = NormalizeToken(b);
        if (string.IsNullOrEmpty(na) || string.IsNullOrEmpty(nb)) return 0.0;
        if (na == nb) return 1.0;
        if (na.Contains(nb, StringComparison.Ordinal) || nb.Contains(na, StringComparison.Ordinal)) return 0.85;

        int distance = LevenshteinDistance(na, nb);
        int maxLen = Math.Max(na.Length, nb.Length);
        return maxLen == 0 ? 1.0 : Math.Max(0.0, 1.0 - (double)distance / maxLen);
    }

    private static int LevenshteinDistance(string s, string t)
    {
        int n = s.Length, m = t.Length;
        var prev = new int[m + 1];
        var curr = new int[m + 1];
        for (int j = 0; j <= m; j++) prev[j] = j;

        for (int i = 1; i <= n; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= m; j++)
            {
                int cost = s[i - 1] == t[j - 1] ? 0 : 1;
                curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
            }
            (prev, curr) = (curr, prev);
        }
        return prev[m];
    }

    private static string NormalizeKey(string artist, string title) =>
        $"{NormalizeToken(artist)}|{NormalizeToken(title)}";

    public static string NormalizeToken(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var chars = input.ToLowerInvariant()
            .Where(c => char.IsLetterOrDigit(c) || char.IsWhiteSpace(c))
            .ToArray();
        return string.Join(' ', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    public static bool IsGenericPlaceholder(string? value)
    {
        string norm = NormalizeToken(value);
        if (string.IsNullOrEmpty(norm)) return true;
        return norm is "unknown" or "unknown artist" or "unknown album" or "unknown title"
            or "untitled" or "audio" or "track" or "various";
    }
}
