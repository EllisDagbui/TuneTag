using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TuneTag.Core.Interfaces;
using TuneTag.Core.Models;
using TuneTag.Core.Services;

namespace TuneTag.Infrastructure.Services;

/// <summary>
/// Asynchronous pause/resume helper for background scans and batch identification queues.
/// </summary>
public sealed class PauseTokenSource
{
    private volatile TaskCompletionSource<bool>? _paused;

    public bool IsPaused => _paused is not null;

    public void Pause()
    {
        Interlocked.CompareExchange(
            ref _paused,
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously),
            null);
    }

    public void Resume()
    {
        var tcs = Interlocked.Exchange(ref _paused, null);
        tcs?.TrySetResult(true);
    }

    public Task WaitWhilePausedAsync(CancellationToken ct)
    {
        var tcs = _paused;
        return tcs is null ? Task.CompletedTask : tcs.Task.WaitAsync(ct);
    }
}

/// <summary>
/// Scans individual music files and recursive folders without re-reading unchanged files,
/// supporting pause, resume, cancellation, and background progress reporting.
/// </summary>
public sealed class LibraryScannerService
{
    private readonly ITagService _tagService;
    private readonly ILibraryRepository _repository;

    public LibraryScannerService(ITagService tagService, ILibraryRepository repository)
    {
        _tagService = tagService;
        _repository = repository;
    }

    public async Task<IReadOnlyList<TrackRecord>> ScanPathsAsync(
        IEnumerable<string> paths,
        bool recursive,
        PauseTokenSource? pauseSource = null,
        IProgress<BatchProgressReport>? progress = null,
        CancellationToken ct = default)
    {
        var discoveredFiles = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string rawPath in paths)
        {
            ct.ThrowIfCancellationRequested();
            if (File.Exists(rawPath))
            {
                if (FormatSupportRegistry.IsSupportedExtension(Path.GetExtension(rawPath)) && seen.Add(rawPath))
                {
                    discoveredFiles.Add(rawPath);
                }
            }
            else if (Directory.Exists(rawPath))
            {
                var options = new EnumerationOptions
                {
                    RecurseSubdirectories = recursive,
                    IgnoreInaccessible = true,
                    ReturnSpecialDirectories = false
                };

                foreach (string file in Directory.EnumerateFiles(rawPath, "*.*", options))
                {
                    ct.ThrowIfCancellationRequested();
                    if (FormatSupportRegistry.IsSupportedExtension(Path.GetExtension(file)) && seen.Add(file))
                    {
                        discoveredFiles.Add(file);
                    }
                }
            }
        }

        var existingByPath = new Dictionary<string, TrackRecord>(StringComparer.OrdinalIgnoreCase);
        foreach (var existing in await _repository.GetAllTracksAsync(ct).ConfigureAwait(false))
        {
            existingByPath[existing.FilePath] = existing;
        }

        var results = new List<TrackRecord>(discoveredFiles.Count);
        var dirtyBatch = new List<TrackRecord>(64);
        int completed = 0, succeeded = 0, failed = 0;

        foreach (string file in discoveredFiles)
        {
            ct.ThrowIfCancellationRequested();
            if (pauseSource is not null)
            {
                await pauseSource.WaitWhilePausedAsync(ct).ConfigureAwait(false);
            }

            var info = new FileInfo(file);
            if (existingByPath.TryGetValue(info.FullName, out var cached) &&
                cached.FileSizeBytes == info.Length &&
                Math.Abs((cached.LastModifiedUtc - new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero)).TotalSeconds) < 1.0)
            {
                // Skip redundant disk/tag parsing for unchanged files
                results.Add(cached);
                completed++;
                succeeded++;
                continue;
            }

            try
            {
                var track = await _tagService.ReadTrackAsync(info.FullName, ct).ConfigureAwait(false);
                results.Add(track);
                dirtyBatch.Add(track);
                if (track.Status == TrackEditStatus.Error) failed++;
                else succeeded++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++;
            }

            completed++;
            if (dirtyBatch.Count >= 50)
            {
                await _repository.UpsertTracksBulkAsync(dirtyBatch, ct).ConfigureAwait(false);
                dirtyBatch.Clear();
            }

            progress?.Report(new BatchProgressReport(
                completed,
                discoveredFiles.Count,
                succeeded,
                0,
                failed,
                info.Name,
                "Scanning audio metadata...",
                pauseSource?.IsPaused ?? false));
        }

        if (dirtyBatch.Count > 0)
        {
            await _repository.UpsertTracksBulkAsync(dirtyBatch, ct).ConfigureAwait(false);
        }

        return results;
    }
}

/// <summary>
/// Controlled-concurrency batch identification queue using Chromaprint, AcoustID, MusicBrainz,
/// SQLite offline caching, confidence scoring, and mismatch detection.
/// </summary>
public sealed class IdentificationPipelineService
{
    private readonly IFingerprintService _fingerprinter;
    private readonly IAcoustIdClient _acoustId;
    private readonly IMusicBrainzClient _musicBrainz;
    private readonly ILibraryRepository _repository;
    private readonly ConfidenceScoringEngine _confidenceEngine;
    private readonly MismatchDetector _mismatchDetector;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public IdentificationPipelineService(
        IFingerprintService fingerprinter,
        IAcoustIdClient acoustId,
        IMusicBrainzClient musicBrainz,
        ILibraryRepository repository,
        ConfidenceScoringEngine confidenceEngine,
        MismatchDetector mismatchDetector)
    {
        _fingerprinter = fingerprinter;
        _acoustId = acoustId;
        _musicBrainz = musicBrainz;
        _repository = repository;
        _confidenceEngine = confidenceEngine;
        _mismatchDetector = mismatchDetector;
    }

    public async Task ProcessBatchAsync(
        IReadOnlyList<TrackRecord> tracks,
        AppSettings settings,
        PauseTokenSource? pauseSource = null,
        IProgress<BatchProgressReport>? progress = null,
        CancellationToken ct = default)
    {
        int completed = 0, succeeded = 0, needsReview = 0, failed = 0;

        foreach (var track in tracks)
        {
            ct.ThrowIfCancellationRequested();
            if (pauseSource is not null)
            {
                await pauseSource.WaitWhilePausedAsync(ct).ConfigureAwait(false);
            }

            track.Status = TrackEditStatus.Identifying;
            track.LastError = null;

            progress?.Report(new BatchProgressReport(
                completed, tracks.Count, succeeded, needsReview, failed,
                track.FileName, "Generating Chromaprint fingerprint...", pauseSource?.IsPaused ?? false));

            try
            {
                if (string.IsNullOrWhiteSpace(track.AudioFingerprint))
                {
                    var fpRes = await _fingerprinter.GenerateFingerprintAsync(track.FilePath, ct).ConfigureAwait(false);
                    if (!fpRes.Success || string.IsNullOrWhiteSpace(fpRes.Fingerprint))
                    {
                        track.Status = TrackEditStatus.Error;
                        track.LastError = fpRes.ErrorMessage ?? "Audio fingerprinting failed.";
                        track.Confidence = _confidenceEngine.Evaluate(track, [], null, settings.Thresholds);
                        track.Mismatch = _mismatchDetector.Analyze(track, null, []);
                        failed++;
                        completed++;
                        await _repository.UpsertTrackAsync(track, ct).ConfigureAwait(false);
                        progress?.Report(new BatchProgressReport(
                            completed, tracks.Count, succeeded, needsReview, failed,
                            track.FileName, track.LastError, pauseSource?.IsPaused ?? false));
                        continue;
                    }

                    track.AudioFingerprint = fpRes.Fingerprint;
                    track.FingerprintHash = Convert.ToHexString(
                        SHA256.HashData(Encoding.UTF8.GetBytes(fpRes.Fingerprint)))[..24];
                    if (fpRes.DurationSeconds > 0 && track.DurationSeconds <= 0)
                    {
                        track.DurationSeconds = fpRes.DurationSeconds;
                    }
                }

                // Check local SQLite fingerprint cache first (works fully offline!)
                IReadOnlyList<IdentificationCandidate>? candidates = null;
                if (!string.IsNullOrWhiteSpace(track.FingerprintHash))
                {
                    string? cachedJson = await _repository.GetFingerprintCacheAsync(track.FingerprintHash, ct).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(cachedJson))
                    {
                        candidates = JsonSerializer.Deserialize<List<IdentificationCandidate>>(cachedJson, JsonOptions);
                    }
                }

                if (candidates is null)
                {
                    if (settings.OfflineMode)
                    {
                        track.Status = TrackEditStatus.ReadyForReview;
                        track.LastError = "Internet connection required for new online identifications (no cached fingerprint match found).";
                        track.Confidence = _confidenceEngine.Evaluate(track, [], null, settings.Thresholds);
                        track.Mismatch = _mismatchDetector.Analyze(track, null, []);
                        failed++;
                        completed++;
                        await _repository.UpsertTrackAsync(track, ct).ConfigureAwait(false);
                        progress?.Report(new BatchProgressReport(
                            completed, tracks.Count, succeeded, needsReview, failed,
                            track.FileName, "Offline — skipped uncached track", pauseSource?.IsPaused ?? false));
                        continue;
                    }

                    progress?.Report(new BatchProgressReport(
                        completed, tracks.Count, succeeded, needsReview, failed,
                        track.FileName, "Querying AcoustID & MusicBrainz...", pauseSource?.IsPaused ?? false));

                    var rawCandidates = await _acoustId.LookupAsync(
                        track.AudioFingerprint!,
                        (int)Math.Round(track.DurationSeconds),
                        settings.AcoustIdApiKey,
                        ct).ConfigureAwait(false);

                    // Enrich top 3 candidates with MusicBrainz release/genre/disc details.
                    // If MusicBrainz is rate-limited or unreachable, preserve the AcoustID match.
                    var enriched = new List<IdentificationCandidate>(rawCandidates.Count);
                    for (int i = 0; i < rawCandidates.Count; i++)
                    {
                        if (i < 3)
                        {
                            try
                            {
                                var full = await _musicBrainz.EnrichRecordingAsync(rawCandidates[i], ct).ConfigureAwait(false);
                                enriched.Add(full ?? rawCandidates[i]);
                            }
                            catch (Exception) when (!ct.IsCancellationRequested)
                            {
                                enriched.Add(rawCandidates[i]);
                            }
                        }
                        else
                        {
                            enriched.Add(rawCandidates[i]);
                        }
                    }

                    candidates = enriched;
                    if (!string.IsNullOrWhiteSpace(track.FingerprintHash) && candidates.Count > 0)
                    {
                        await _repository.SaveFingerprintCacheAsync(
                            track.FingerprintHash,
                            JsonSerializer.Serialize(candidates, JsonOptions),
                            ct).ConfigureAwait(false);
                    }
                }

                ApplyCandidateSelection(track, candidates.ToList(), 0, settings.Thresholds);
                track.LastIdentifiedUtc = DateTimeOffset.UtcNow;

                if (track.Confidence.Level == ConfidenceLevel.Unidentified || track.Confidence.RequiresUserReview)
                {
                    track.Status = TrackEditStatus.ReadyForReview;
                    needsReview++;
                }
                else
                {
                    track.Status = TrackEditStatus.ReadyForReview;
                    succeeded++;
                }
            }
            catch (OperationCanceledException)
            {
                track.Status = TrackEditStatus.Scanned;
                throw;
            }
            catch (Exception ex)
            {
                track.Status = TrackEditStatus.Error;
                track.LastError = ex.Message;
                failed++;
            }

            completed++;
            await _repository.UpsertTrackAsync(track, ct).ConfigureAwait(false);

            string stageOutcome = !string.IsNullOrWhiteSpace(track.LastError)
                ? track.LastError
                : track.Confidence.Level == ConfidenceLevel.Unidentified
                    ? "No AcoustID match found"
                    : $"Matched {track.Confidence.OverallPercentage}% ({track.Confidence.Level})";

            progress?.Report(new BatchProgressReport(
                completed, tracks.Count, succeeded, needsReview, failed,
                track.FileName, stageOutcome, pauseSource?.IsPaused ?? false));
        }
    }

    public void ApplyCandidateSelection(
        TrackRecord track,
        List<IdentificationCandidate> candidates,
        int selectedIndex,
        ConfidenceThresholds? thresholds = null)
    {
        track.Candidates = candidates;
        if (candidates.Count == 0)
        {
            track.SelectedCandidateIndex = -1;
            track.ProposedMetadata = null;
            track.Confidence = _confidenceEngine.Evaluate(track, [], null, thresholds);
            track.Mismatch = _mismatchDetector.Analyze(track, null, []);
            return;
        }

        int safeIdx = Math.Clamp(selectedIndex, 0, candidates.Count - 1);
        track.SelectedCandidateIndex = safeIdx;
        var chosen = candidates[safeIdx];

        track.ProposedMetadata = new AudioMetadataSnapshot
        {
            Title = chosen.Title,
            Artist = chosen.Artist,
            Album = chosen.Album,
            AlbumArtist = string.IsNullOrWhiteSpace(chosen.AlbumArtist) ? chosen.Artist : chosen.AlbumArtist,
            Year = chosen.Year,
            Genre = chosen.Genre,
            TrackNumber = chosen.TrackNumber,
            DiscNumber = chosen.DiscNumber,
            HasArtwork = !string.IsNullOrWhiteSpace(chosen.ArtworkUrl),
            MusicBrainzRecordingId = chosen.RecordingId,
            MusicBrainzReleaseId = chosen.ReleaseId
        };

        track.Confidence = _confidenceEngine.Evaluate(track, candidates, chosen, thresholds);
        track.Mismatch = _mismatchDetector.Analyze(track, chosen, candidates);
    }
}

/// <summary>
/// Preserves original metadata and file location before every tag write or file rename,
/// enabling reliable undo restoration and complete change history auditing.
/// </summary>
public sealed class BackupAndRestoreService : IBackupService
{
    private readonly ITagService _tagService;
    private readonly ILibraryRepository _repository;

    public BackupAndRestoreService(ITagService tagService, ILibraryRepository repository)
    {
        _tagService = tagService;
        _repository = repository;
    }

    public async Task<ChangeBackupRecord> ApplyMetadataWithBackupAsync(
        TrackRecord track,
        AudioMetadataSnapshot proposed,
        byte[]? artworkBytes = null,
        string? artworkMimeType = null,
        CancellationToken ct = default)
    {
        // Always record pre-change snapshot before modifying the file on disk
        var backup = new ChangeBackupRecord
        {
            TrackId = track.Id,
            OperationType = artworkBytes is { Length: > 0 } ? "Tag & Artwork Update" : "Metadata Update",
            OriginalFilePath = track.FilePath,
            NewFilePath = track.FilePath,
            OriginalMetadata = track.OriginalMetadata,
            AppliedMetadata = proposed
        };

        var result = await _tagService.WriteMetadataAsync(
            track.FilePath, proposed, artworkBytes, artworkMimeType, ct).ConfigureAwait(false);

        if (!result.Success)
        {
            track.LastError = result.WarningOrError;
            throw new IOException(result.WarningOrError ?? "Metadata write failed.");
        }

        await _repository.SaveBackupRecordAsync(backup, ct).ConfigureAwait(false);
        track.OriginalMetadata = proposed with
        {
            HasArtwork = artworkBytes is { Length: > 0 } || track.OriginalMetadata.HasArtwork
        };
        track.Status = TrackEditStatus.Applied;
        track.LastError = result.WarningOrError; // Preserves WAV caveat warning if any
        await _repository.UpsertTrackAsync(track, ct).ConfigureAwait(false);

        return backup;
    }

    public async Task<ChangeBackupRecord> RenameOrMoveWithBackupAsync(
        TrackRecord track,
        string destinationPath,
        CancellationToken ct = default)
    {
        if (!File.Exists(track.FilePath))
        {
            throw new FileNotFoundException("Original audio file no longer exists on disk.", track.FilePath);
        }

        if (File.Exists(destinationPath) &&
            !string.Equals(track.FilePath, destinationPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException($"Destination file already exists: {destinationPath}");
        }

        string? destDir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(destDir))
        {
            Directory.CreateDirectory(destDir);
        }

        var backup = new ChangeBackupRecord
        {
            TrackId = track.Id,
            OperationType = "File Rename / Organise",
            OriginalFilePath = track.FilePath,
            NewFilePath = destinationPath,
            OriginalMetadata = track.OriginalMetadata,
            AppliedMetadata = track.OriginalMetadata
        };

        File.Move(track.FilePath, destinationPath);
        await _repository.SaveBackupRecordAsync(backup, ct).ConfigureAwait(false);

        track.FilePath = destinationPath;
        track.FileName = Path.GetFileName(destinationPath);
        await _repository.UpsertTrackAsync(track, ct).ConfigureAwait(false);
        return backup;
    }

    public async Task<MetadataWriteResult> UndoBackupAsync(
        ChangeBackupRecord backup,
        CancellationToken ct = default)
    {
        if (backup.IsRestored)
        {
            return new MetadataWriteResult(false, "This change has already been restored.");
        }

        // 1. Restore file location/filename if it was moved or renamed
        if (!string.Equals(backup.OriginalFilePath, backup.NewFilePath, StringComparison.OrdinalIgnoreCase))
        {
            if (!File.Exists(backup.NewFilePath))
            {
                return new MetadataWriteResult(false, $"Cannot restore filename because '{backup.NewFilePath}' was moved or deleted.");
            }
            if (File.Exists(backup.OriginalFilePath))
            {
                return new MetadataWriteResult(false, $"Cannot restore to '{backup.OriginalFilePath}' because another file exists there.");
            }

            string? origDir = Path.GetDirectoryName(backup.OriginalFilePath);
            if (!string.IsNullOrWhiteSpace(origDir)) Directory.CreateDirectory(origDir);
            File.Move(backup.NewFilePath, backup.OriginalFilePath);
        }

        // 2. Restore original metadata tags if tags were modified
        if (backup.OperationType.Contains("Metadata", StringComparison.OrdinalIgnoreCase) ||
            backup.OperationType.Contains("Tag", StringComparison.OrdinalIgnoreCase))
        {
            var writeRes = await _tagService.WriteMetadataAsync(
                backup.OriginalFilePath,
                backup.OriginalMetadata,
                ct: ct).ConfigureAwait(false);
            if (!writeRes.Success)
            {
                return writeRes;
            }
        }

        await _repository.MarkBackupRestoredAsync(backup.BackupId, ct).ConfigureAwait(false);
        return new MetadataWriteResult(true, null);
    }
}
