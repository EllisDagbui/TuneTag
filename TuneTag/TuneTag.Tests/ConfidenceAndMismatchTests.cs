using TuneTag.Core.Models;
using TuneTag.Core.Services;
using Xunit;

namespace TuneTag.Tests;

public sealed class ConfidenceAndMismatchTests
{
    private readonly ConfidenceScoringEngine _confidence = new();
    private readonly MismatchDetector _mismatch = new();

    [Fact]
    public void EmptyTrackWithGenericFilename_StrongSingleMatch_ScoresVeryHighAndFlagsGenericFilename()
    {
        var track = new TrackRecord
        {
            FileName = "Audio 1.mp3",
            FilePath = @"C:\Music\Audio 1.mp3",
            Format = AudioFormat.Mp3,
            DurationSeconds = 263,
            OriginalMetadata = new AudioMetadataSnapshot { Title = "Unknown", Artist = "Unknown" }
        };

        var candidate = new IdentificationCandidate
        {
            RecordingId = "mb-rec-perfect-001",
            ReleaseId = "mb-rel-divide-001",
            Title = "Perfect",
            Artist = "Ed Sheeran",
            Album = "÷ (Divide)",
            Year = 2017,
            TrackNumber = 5,
            Genre = "Pop",
            DurationSeconds = 263,
            AcoustIdScore = 0.99,
            SupportingFingerprintMatches = 14
        };

        var conf = _confidence.Evaluate(track, [candidate], candidate);
        var mis = _mismatch.Analyze(track, candidate, [candidate]);

        Assert.Equal(ConfidenceLevel.VeryHigh, conf.Level);
        Assert.InRange(conf.OverallPercentage, 95, 100);
        Assert.True(mis.IsGenericFilename);
        Assert.Equal("Generic filename", mis.FilenameStatus);
        Assert.False(mis.HasFilenameMismatch); // Generic filenames must NOT be labelled as artist mismatch
    }

    [Fact]
    public void CompetingRecordings_CapConfidenceBelowVeryHighAndFlagMultipleMatches()
    {
        var track = new TrackRecord
        {
            FileName = "04 - Shadowplay.flac",
            DurationSeconds = 235,
            OriginalMetadata = new AudioMetadataSnapshot { Title = "Shadowplay", Artist = "Joy Division" }
        };

        var cand1 = new IdentificationCandidate
        {
            RecordingId = "rec-1",
            ReleaseId = "rel-1",
            Title = "Shadowplay",
            Artist = "Joy Division",
            Album = "Unknown Pleasures",
            Year = 1979,
            DurationSeconds = 234,
            AcoustIdScore = 0.96,
            SupportingFingerprintMatches = 8
        };

        var cand2 = new IdentificationCandidate
        {
            RecordingId = "rec-2",
            ReleaseId = "rel-2",
            Title = "Shadowplay",
            Artist = "The Killers",
            Album = "Sawdust",
            Year = 2007,
            DurationSeconds = 246,
            AcoustIdScore = 0.94,
            SupportingFingerprintMatches = 6
        };

        var conf = _confidence.Evaluate(track, [cand1, cand2], cand1);
        var mis = _mismatch.Analyze(track, cand1, [cand1, cand2]);

        Assert.NotEqual(ConfidenceLevel.VeryHigh, conf.Level);
        Assert.True(conf.RequiresUserReview);
        Assert.True(mis.Flags.HasFlag(MismatchFlags.MultipleCompetingRecordings));
    }

    [Fact]
    public void FilenameAndMetadataConflicts_AreAccuratelyDetected()
    {
        var track = new TrackRecord
        {
            FileName = "Coldplay - Yellow.mp3",
            DurationSeconds = 240,
            OriginalMetadata = new AudioMetadataSnapshot
            {
                Title = "Yellow",
                Artist = "Coldplay",
                Album = "Parachutes"
            }
        };

        var candidate = new IdentificationCandidate
        {
            RecordingId = "rec-clocks",
            ReleaseId = "rel-rush",
            Title = "Fix You (Live)",
            Artist = "Snow Patrol",
            Album = "A Rush of Blood",
            Year = 2005,
            DurationSeconds = 241,
            AcoustIdScore = 0.89,
            SupportingFingerprintMatches = 3
        };

        var mis = _mismatch.Analyze(track, candidate, [candidate]);

        Assert.True(mis.HasFilenameMismatch);
        Assert.True(mis.HasMetadataMismatch);
        Assert.True(mis.Flags.HasFlag(MismatchFlags.FilenameDifferentArtist));
        Assert.True(mis.Flags.HasFlag(MismatchFlags.FilenameDifferentTitle));
        Assert.True(mis.Flags.HasFlag(MismatchFlags.MetadataArtistConflict));
        Assert.True(mis.Flags.HasFlag(MismatchFlags.MetadataTitleConflict));
        Assert.True(mis.Flags.HasFlag(MismatchFlags.PossibleLiveVsStudio));
    }

    [Fact]
    public void UnidentifiedTrack_ReturnsUnidentifiedLevelZeroPercent()
    {
        var track = new TrackRecord { FileName = "VoiceNote_07.wav" };
        var conf = _confidence.Evaluate(track, [], null);

        Assert.Equal(ConfidenceLevel.Unidentified, conf.Level);
        Assert.Equal(0, conf.OverallPercentage);
        Assert.True(conf.RequiresUserReview);
    }

    [Theory]
    [InlineData("Audio 1.mp3", true)]
    [InlineData("Track 01.flac", true)]
    [InlineData("01.wav", true)]
    [InlineData("Untitled.opus", true)]
    [InlineData("Ed Sheeran - Perfect.mp3", false)]
    public void GenericFilenameDetection_DistinguishesGenericFromNamed(string fileName, bool expected)
    {
        Assert.Equal(expected, MismatchDetector.IsGenericFilename(fileName));
    }
}
