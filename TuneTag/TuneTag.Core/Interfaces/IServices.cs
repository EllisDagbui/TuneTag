using TuneTag.Core.Models;

namespace TuneTag.Core.Interfaces;

public sealed record MetadataWriteResult(bool Success, string? WarningOrError);

public sealed record FingerprintResult(bool Success, string? Fingerprint, double DurationSeconds, string? ErrorMessage);

public sealed record ArtworkDownloadResult(bool Success, byte[]? ImageBytes, string? MimeType, string? ErrorMessage);

public interface ITagService
{
    Task<TrackRecord> ReadTrackAsync(string filePath, CancellationToken ct = default);
    Task<MetadataWriteResult> WriteMetadataAsync(
        string filePath,
        AudioMetadataSnapshot metadata,
        byte[]? artworkBytes = null,
        string? artworkMimeType = null,
        CancellationToken ct = default);
    Task<byte[]?> ExtractArtworkAsync(string filePath, CancellationToken ct = default);
}

public interface IFingerprintService
{
    Task<FingerprintResult> GenerateFingerprintAsync(string filePath, CancellationToken ct = default);
}

public interface IAcoustIdClient
{
    Task<IReadOnlyList<IdentificationCandidate>> LookupAsync(
        string fingerprint,
        int durationSeconds,
        string apiKey,
        CancellationToken ct = default);
}

public interface IMusicBrainzClient
{
    Task<IdentificationCandidate?> EnrichRecordingAsync(
        IdentificationCandidate candidate,
        CancellationToken ct = default);
}

public interface ICoverArtClient
{
    Task<ArtworkDownloadResult> DownloadFrontCoverAsync(
        string releaseMbid,
        int maxDimensionPx = 500,
        CancellationToken ct = default);
}

public interface ILibraryRepository
{
    Task InitializeAsync(CancellationToken ct = default);
    Task UpsertTrackAsync(TrackRecord track, CancellationToken ct = default);
    Task UpsertTracksBulkAsync(IEnumerable<TrackRecord> tracks, CancellationToken ct = default);
    Task<IReadOnlyList<TrackRecord>> GetAllTracksAsync(CancellationToken ct = default);
    Task<TrackRecord?> GetByFilePathAsync(string filePath, CancellationToken ct = default);
    Task DeleteTrackAsync(string id, CancellationToken ct = default);
    Task SaveBackupRecordAsync(ChangeBackupRecord record, CancellationToken ct = default);
    Task<IReadOnlyList<ChangeBackupRecord>> GetBackupHistoryAsync(int limit = 200, CancellationToken ct = default);
    Task MarkBackupRestoredAsync(string backupId, CancellationToken ct = default);
    Task SaveFingerprintCacheAsync(string fingerprintHash, string candidatesJson, CancellationToken ct = default);
    Task<string?> GetFingerprintCacheAsync(string fingerprintHash, CancellationToken ct = default);
    Task ClearCacheAsync(CancellationToken ct = default);
}

public interface ISettingsStore
{
    Task<AppSettings> LoadAsync(CancellationToken ct = default);
    Task SaveAsync(AppSettings settings, CancellationToken ct = default);
}

public interface IBackupService
{
    Task<ChangeBackupRecord> ApplyMetadataWithBackupAsync(
        TrackRecord track,
        AudioMetadataSnapshot proposed,
        byte[]? artworkBytes = null,
        string? artworkMimeType = null,
        CancellationToken ct = default);

    Task<ChangeBackupRecord> RenameOrMoveWithBackupAsync(
        TrackRecord track,
        string destinationPath,
        CancellationToken ct = default);

    Task<MetadataWriteResult> UndoBackupAsync(
        ChangeBackupRecord backup,
        CancellationToken ct = default);
}
