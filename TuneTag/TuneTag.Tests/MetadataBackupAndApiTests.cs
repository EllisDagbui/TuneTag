using System.Net;
using System.Text;
using TuneTag.Core.Interfaces;
using TuneTag.Core.Models;
using TuneTag.Core.Services;
using TuneTag.Infrastructure.Api;
using TuneTag.Infrastructure.Metadata;
using TuneTag.Infrastructure.Persistence;
using TuneTag.Infrastructure.Services;
using Xunit;

namespace TuneTag.Tests;

public sealed class MetadataBackupAndApiTests
{
    [Fact]
    public void FormatSupportRegistry_AccuratelyReportsAllEightFormatsAndLimitations()
    {
        Assert.Equal(WriteSupportLevel.Full, FormatSupportRegistry.GetCapability(AudioFormat.Mp3).WriteSupport);
        Assert.Equal(WriteSupportLevel.Full, FormatSupportRegistry.GetCapability(AudioFormat.Flac).WriteSupport);
        Assert.Equal(WriteSupportLevel.Full, FormatSupportRegistry.GetCapability(AudioFormat.M4a).WriteSupport);
        Assert.Equal(WriteSupportLevel.Full, FormatSupportRegistry.GetCapability(AudioFormat.Ogg).WriteSupport);
        Assert.Equal(WriteSupportLevel.Full, FormatSupportRegistry.GetCapability(AudioFormat.Wma).WriteSupport);
        Assert.Equal(WriteSupportLevel.Full, FormatSupportRegistry.GetCapability(AudioFormat.Opus).WriteSupport);
        Assert.Equal(WriteSupportLevel.Limited, FormatSupportRegistry.GetCapability(AudioFormat.Wav).WriteSupport);
        Assert.Equal(WriteSupportLevel.ReadOnly, FormatSupportRegistry.GetCapability(AudioFormat.Aac).WriteSupport);
    }

    [Fact]
    public async Task RawAacWrite_IsBlockedWithClearLimitationMessage()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"tunetag_{Guid.NewGuid():N}.aac");
        await File.WriteAllBytesAsync(tempFile, [0xFF, 0xF1, 0x50, 0x80, 0x00, 0x1F, 0xFC]);
        try
        {
            var tagService = new TagLibMetadataService();
            var res = await tagService.WriteMetadataAsync(tempFile, new AudioMetadataSnapshot { Title = "Test" });
            Assert.False(res.Success);
            Assert.Contains("m4a", res.WarningOrError, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task WavMetadataWriteAndUndoRestoration_RoundTripsCleanlyWithBackup()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tunetag_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string wavPath = Path.Combine(tempDir, "Audio 1.wav");
        string dbPath = Path.Combine(tempDir, "test.db");

        SqliteLibraryRepository? repo = null;
        try
        {
            WriteMinimalValidWav(wavPath);
            repo = new SqliteLibraryRepository(dbPath);
            await repo.InitializeAsync();
            var tagService = new TagLibMetadataService();
            var backupService = new BackupAndRestoreService(tagService, repo);

            var track = await tagService.ReadTrackAsync(wavPath);
            Assert.Equal(AudioFormat.Wav, track.Format);

            var proposed = new AudioMetadataSnapshot
            {
                Title = "Restorable Song",
                Artist = "Test Artist",
                Album = "Test Album",
                Year = 2024
            };

            var backup = await backupService.ApplyMetadataWithBackupAsync(track, proposed);
            var reread = await tagService.ReadTrackAsync(wavPath);
            Assert.Equal("Restorable Song", reread.OriginalMetadata.Title);

            var undoRes = await backupService.UndoBackupAsync(backup);
            Assert.True(undoRes.Success);

            var afterUndo = await tagService.ReadTrackAsync(wavPath);
            Assert.Equal(string.Empty, afterUndo.OriginalMetadata.Title);
        }
        finally
        {
            repo?.ReleaseConnectionPool();
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AcoustIdResponseParsing_ExtractsCandidatesAndSupportCounts()
    {
        const string sampleJson = """
        {
          "status": "ok",
          "results": [
            {
              "score": 0.985,
              "recordings": [
                {
                  "id": "rec-abc-123",
                  "title": "Perfect",
                  "duration": 263,
                  "artists": [{ "name": "Ed Sheeran" }],
                  "releasegroups": [
                    {
                      "title": "Divide",
                      "releases": [
                        {
                          "id": "rel-xyz-789",
                          "country": "GB",
                          "date": { "year": 2017 },
                          "mediums": [{ "position": 1, "tracks": [{ "position": 5 }] }]
                        }
                      ]
                    }
                  ]
                }
              ]
            }
          ]
        }
        """;

        var list = AcoustIdClient.ParseAcoustIdResponse(sampleJson);
        Assert.Single(list);
        Assert.Equal("Perfect", list[0].Title);
        Assert.Equal("Ed Sheeran", list[0].Artist);
        Assert.Equal("Divide", list[0].Album);
        Assert.Equal(2017, list[0].Year);
        Assert.Equal(5, list[0].TrackNumber);
        Assert.Equal("rel-xyz-789", list[0].ReleaseId);
    }

    [Fact]
    public async Task OfflineBatchIdentification_ReportsInternetRequiredWithoutInventingMatch()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tunetag_off_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        SqliteLibraryRepository? repo = null;
        try
        {
            repo = new SqliteLibraryRepository(Path.Combine(tempDir, "off.db"));
            await repo.InitializeAsync();

            var pipeline = new IdentificationPipelineService(
                new StubFingerprinter("AQAA-FAKE-FP", 200),
                new StubAcoustIdClient(),
                new StubMusicBrainzClient(),
                repo,
                new ConfidenceScoringEngine(),
                new MismatchDetector());

            var track = new TrackRecord { FileName = "Audio 1.mp3", FilePath = @"C:\Audio 1.mp3", DurationSeconds = 200 };
            var settings = new AppSettings { OfflineMode = true };

            await pipeline.ProcessBatchAsync([track], settings);

            Assert.Equal(ConfidenceLevel.Unidentified, track.Confidence.Level);
            Assert.Null(track.ProposedMetadata);
            Assert.Contains("Internet connection required", track.LastError ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            repo?.ReleaseConnectionPool();
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void DuplicateDetection_GroupsMatchingFingerprintsAndOrdersBestQualityFirst()
    {
        var engine = new LibraryOrganizerEngine();
        var t1 = new TrackRecord { Id = "1", FileName = "song_128.mp3", BitrateKbps = 128, FingerprintHash = "HASH_A" };
        var t2 = new TrackRecord { Id = "2", FileName = "song.flac", BitrateKbps = 960, FingerprintHash = "HASH_A" };
        var t3 = new TrackRecord { Id = "3", FileName = "other.mp3", BitrateKbps = 320, FingerprintHash = "HASH_B" };

        var groups = engine.DetectDuplicates([t1, t2, t3]);
        Assert.Single(groups);
        Assert.Equal("2", groups[0].Tracks[0].Id);
        Assert.Equal("1", groups[0].Tracks[1].Id);
    }

    [Fact]
    public void RenamePreview_SanitizesIllegalWindowsCharactersAndDetectsCollisions()
    {
        var engine = new LibraryOrganizerEngine();
        var t1 = new TrackRecord
        {
            Id = "a",
            FilePath = @"C:\Music\track1.mp3",
            FileName = "track1.mp3",
            ProposedMetadata = new AudioMetadataSnapshot { Artist = "AC/DC", Title = "Back:In*Black?" }
        };
        var t2 = new TrackRecord
        {
            Id = "b",
            FilePath = @"C:\Music\track2.mp3",
            FileName = "track2.mp3",
            ProposedMetadata = new AudioMetadataSnapshot { Artist = "AC/DC", Title = "Back:In*Black?" }
        };

        var preview = engine.BuildRenamePreview([t1, t2], "{Artist} - {Title}", organizeIntoFolders: false);
        Assert.Equal(2, preview.Count);
        Assert.DoesNotContain("*", Path.GetFileName(preview[0].ProposedPath));
        Assert.DoesNotContain("?", Path.GetFileName(preview[0].ProposedPath));
        Assert.True(preview[1].HasConflict);
    }

    private static void WriteMinimalValidWav(string path)
    {
        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs, Encoding.ASCII);
        int dataSize = 1600;
        bw.Write("RIFF".ToCharArray());
        bw.Write(36 + dataSize);
        bw.Write("WAVE".ToCharArray());
        bw.Write("fmt ".ToCharArray());
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // Mono
        bw.Write(8000);     // Sample rate
        bw.Write(8000);     // Byte rate
        bw.Write((short)1); // Block align
        bw.Write((short)8); // Bits per sample
        bw.Write("data".ToCharArray());
        bw.Write(dataSize);
        bw.Write(new byte[dataSize]);
    }

    private sealed class StubFingerprinter(string fp, double dur) : IFingerprintService
    {
        public Task<FingerprintResult> GenerateFingerprintAsync(string filePath, CancellationToken ct = default) =>
            Task.FromResult(new FingerprintResult(true, fp, dur, null));
    }

    private sealed class StubAcoustIdClient : IAcoustIdClient
    {
        public Task<IReadOnlyList<IdentificationCandidate>> LookupAsync(string fingerprint, int durationSeconds, string apiKey, CancellationToken ct = default) =>
            throw new HttpRequestException("Should not call network in offline mode", null, HttpStatusCode.ServiceUnavailable);
    }

    private sealed class StubMusicBrainzClient : IMusicBrainzClient
    {
        public Task<IdentificationCandidate?> EnrichRecordingAsync(IdentificationCandidate candidate, CancellationToken ct = default) =>
            Task.FromResult<IdentificationCandidate?>(candidate);
    }
}
