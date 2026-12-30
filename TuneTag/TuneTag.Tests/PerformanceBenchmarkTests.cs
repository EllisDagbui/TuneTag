using System.Diagnostics;
using TuneTag.Core.Models;
using TuneTag.Core.Services;
using TuneTag.Infrastructure.Persistence;
using Xunit;
using Xunit.Abstractions;

namespace TuneTag.Tests;

public sealed class PerformanceBenchmarkTests
{
    private readonly ITestOutputHelper _output;

    public PerformanceBenchmarkTests(ITestOutputHelper output) => _output = output;

    [Theory]
    [InlineData(100)]
    [InlineData(1000)]
    [InlineData(5000)]
    public async Task LargeLibraryBenchmark_SqliteScoringAndDuplicateDetection_MeetsResponsivenessTargets(int trackCount)
    {
        string tempDb = Path.Combine(Path.GetTempPath(), $"tunetag_perf_{trackCount}_{Guid.NewGuid():N}.db");
        SqliteLibraryRepository? repo = null;
        try
        {
            repo = new SqliteLibraryRepository(tempDb);
            await repo.InitializeAsync();
            var confidence = new ConfidenceScoringEngine();
            var mismatch = new MismatchDetector();
            var organizer = new LibraryOrganizerEngine();

            var tracks = GenerateSyntheticLibrary(trackCount);

            long memBefore = GC.GetTotalMemory(forceFullCollection: true);
            var swScore = Stopwatch.StartNew();
            foreach (var t in tracks)
            {
                var cand = t.Candidates[0];
                t.Confidence = confidence.Evaluate(t, t.Candidates, cand);
                t.Mismatch = mismatch.Analyze(t, cand, t.Candidates);
            }
            swScore.Stop();

            var swWrite = Stopwatch.StartNew();
            await repo.UpsertTracksBulkAsync(tracks);
            swWrite.Stop();

            var swRead = Stopwatch.StartNew();
            var loaded = await repo.GetAllTracksAsync();
            swRead.Stop();

            var swDup = Stopwatch.StartNew();
            var dups = organizer.DetectDuplicates(loaded);
            swDup.Stop();

            long memAfter = GC.GetTotalMemory(forceFullCollection: false);
            double memDeltaMb = Math.Max(0, (memAfter - memBefore) / (1024.0 * 1024.0));

            _output.WriteLine(
                $"[{trackCount} tracks] Score+Mismatch: {swScore.ElapsedMilliseconds}ms | " +
                $"SQLite Bulk Upsert: {swWrite.ElapsedMilliseconds}ms | " +
                $"SQLite Load: {swRead.ElapsedMilliseconds}ms | " +
                $"Duplicate Scan ({dups.Count} groups): {swDup.ElapsedMilliseconds}ms | " +
                $"Managed Mem Delta: {memDeltaMb:F1} MB");

            Assert.Equal(trackCount, loaded.Count);
            Assert.True(swScore.ElapsedMilliseconds < 4000, $"Scoring {trackCount} tracks exceeded budget.");
            Assert.True(swRead.ElapsedMilliseconds < 5000, $"Loading {trackCount} tracks from SQLite exceeded budget.");
        }
        finally
        {
            repo?.ReleaseConnectionPool();
            foreach (string path in (string[])[tempDb, $"{tempDb}-wal", $"{tempDb}-shm"])
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }

    private static List<TrackRecord> GenerateSyntheticLibrary(int count)
    {
        var list = new List<TrackRecord>(count);
        for (int i = 0; i < count; i++)
        {
            string artist = $"Artist {i % 120}";
            string title = $"Track Title {i}";
            string album = $"Album {i % 250}";
            string fpHash = i % 50 == 0 && i > 0 ? $"FP_HASH_{i - 50}" : $"FP_HASH_{i}";

            var cand = new IdentificationCandidate
            {
                RecordingId = $"mb-rec-{i}",
                ReleaseId = $"mb-rel-{i % 250}",
                Title = title,
                Artist = artist,
                Album = album,
                Year = 2000 + (i % 26),
                TrackNumber = (i % 12) + 1,
                DurationSeconds = 210 + (i % 90),
                AcoustIdScore = 0.80 + (i % 20) * 0.01,
                SupportingFingerprintMatches = (i % 12) + 1
            };

            list.Add(new TrackRecord
            {
                FilePath = $@"C:\Music\{artist}\{album}\{(i % 20 == 0 ? $"Audio {i}.mp3" : $"{artist} - {title}.mp3")}",
                FileName = i % 20 == 0 ? $"Audio {i}.mp3" : $"{artist} - {title}.mp3",
                Format = AudioFormat.Mp3,
                FileSizeBytes = 4_500_000 + (i * 1024),
                DurationSeconds = cand.DurationSeconds ?? 210,
                BitrateKbps = i % 2 == 0 ? 320 : 192,
                FingerprintHash = fpHash,
                OriginalMetadata = new AudioMetadataSnapshot { Title = title, Artist = artist, Album = album },
                Candidates = [cand]
            });
        }
        return list;
    }
}
