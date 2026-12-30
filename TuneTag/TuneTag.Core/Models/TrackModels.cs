namespace TuneTag.Core.Models;

public enum AudioFormat
{
    Unknown,
    Mp3,
    Flac,
    Wav,
    M4a,
    Aac,
    Ogg,
    Wma,
    Opus
}

public enum WriteSupportLevel
{
    Full,
    Limited,
    ReadOnly
}

public sealed record FormatCapability(
    AudioFormat Format,
    string Extension,
    string TagStandard,
    bool CanReadMetadata,
    WriteSupportLevel WriteSupport,
    bool SupportsEmbeddedArtwork,
    string Notes);

public enum ConfidenceLevel
{
    Unidentified,
    Low,
    Medium,
    High,
    VeryHigh
}

[Flags]
public enum MismatchFlags
{
    None = 0,
    GenericFilename = 1 << 0,
    FilenameDifferentArtist = 1 << 1,
    FilenameDifferentTitle = 1 << 2,
    MetadataArtistConflict = 1 << 3,
    MetadataTitleConflict = 1 << 4,
    MetadataAlbumConflict = 1 << 5,
    MultipleCompetingRecordings = 1 << 6,
    PossibleLiveVsStudio = 1 << 7,
    PossibleRemixOrAlternate = 1 << 8,
    PossibleCleanVsExplicit = 1 << 9
}

public enum TrackEditStatus
{
    Unprocessed,
    Scanned,
    Identifying,
    ReadyForReview,
    Approved,
    Applied,
    Skipped,
    Error
}

public enum LibraryFilterKind
{
    All,
    MatchingInformation,
    FilenameMismatch,
    MetadataMismatch,
    GenericFilename,
    MultipleMatches,
    NeedsReview,
    Unidentified,
    MissingArtwork,
    MissingMetadata
}

public sealed record AudioMetadataSnapshot
{
    public string Title { get; init; } = string.Empty;
    public string Artist { get; init; } = string.Empty;
    public string Album { get; init; } = string.Empty;
    public string AlbumArtist { get; init; } = string.Empty;
    public int? Year { get; init; }
    public string Genre { get; init; } = string.Empty;
    public int? TrackNumber { get; init; }
    public int? DiscNumber { get; init; }
    public bool HasArtwork { get; init; }
    public string? ArtworkHash { get; init; }
    public string? ArtworkMimeType { get; init; }
    public string? MusicBrainzRecordingId { get; init; }
    public string? MusicBrainzReleaseId { get; init; }
}

public sealed record IdentificationCandidate
{
    public required string RecordingId { get; init; }
    public string? ReleaseId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Artist { get; init; } = string.Empty;
    public string Album { get; init; } = string.Empty;
    public string AlbumArtist { get; init; } = string.Empty;
    public int? Year { get; init; }
    public string Genre { get; init; } = string.Empty;
    public int? TrackNumber { get; init; }
    public int? DiscNumber { get; init; }
    public int? DurationSeconds { get; init; }
    public double AcoustIdScore { get; init; }
    public int SupportingFingerprintMatches { get; init; }
    public string? Disambiguation { get; init; }
    public string? ReleaseCountry { get; init; }
    public string? ArtworkUrl { get; init; }
}

public sealed record ConfidenceAssessment
{
    public int OverallPercentage { get; init; }
    public ConfidenceLevel Level { get; init; }
    public int FingerprintConfidenceScore { get; init; }
    public int MetadataCompletenessScore { get; init; }
    public int ExistingTagAgreementScore { get; init; }
    public bool RequiresUserReview { get; init; }
    public string SummaryLabel { get; init; } = "Unidentified";
    public string Explanation { get; init; } = string.Empty;
    public IReadOnlyList<string> EvidenceFactors { get; init; } = [];
}

public sealed record MismatchAnalysis
{
    public MismatchFlags Flags { get; init; }
    public string FilenameStatus { get; init; } = "Not evaluated";
    public string MetadataStatus { get; init; } = "Not evaluated";
    public string PrimaryNotice { get; init; } = string.Empty;
    public IReadOnlyList<string> Details { get; init; } = [];

    public bool HasFilenameMismatch =>
        Flags.HasFlag(MismatchFlags.FilenameDifferentArtist) ||
        Flags.HasFlag(MismatchFlags.FilenameDifferentTitle);

    public bool HasMetadataMismatch =>
        Flags.HasFlag(MismatchFlags.MetadataArtistConflict) ||
        Flags.HasFlag(MismatchFlags.MetadataTitleConflict) ||
        Flags.HasFlag(MismatchFlags.MetadataAlbumConflict);

    public bool IsGenericFilename => Flags.HasFlag(MismatchFlags.GenericFilename);

    public bool HasVersionWarning =>
        Flags.HasFlag(MismatchFlags.PossibleLiveVsStudio) ||
        Flags.HasFlag(MismatchFlags.PossibleRemixOrAlternate) ||
        Flags.HasFlag(MismatchFlags.PossibleCleanVsExplicit);
}

public sealed class TrackRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public AudioFormat Format { get; set; }
    public long FileSizeBytes { get; set; }
    public DateTimeOffset LastModifiedUtc { get; set; }
    public double DurationSeconds { get; set; }
    public int BitrateKbps { get; set; }
    public int SampleRateHz { get; set; }
    public string? AudioFingerprint { get; set; }
    public string? FingerprintHash { get; set; }

    public AudioMetadataSnapshot OriginalMetadata { get; set; } = new();
    public AudioMetadataSnapshot? ProposedMetadata { get; set; }
    public List<IdentificationCandidate> Candidates { get; set; } = [];
    public int SelectedCandidateIndex { get; set; }
    public ConfidenceAssessment Confidence { get; set; } = new();
    public MismatchAnalysis Mismatch { get; set; } = new();
    public TrackEditStatus Status { get; set; } = TrackEditStatus.Scanned;
    public string? LastError { get; set; }
    public string? CachedArtworkPath { get; set; }
    public DateTimeOffset? LastIdentifiedUtc { get; set; }
}

public sealed record DuplicateGroup(
    string GroupKey,
    string MatchReason,
    IReadOnlyList<TrackRecord> Tracks);

public sealed record RenamePreviewItem(
    string TrackId,
    string OriginalPath,
    string ProposedPath,
    bool HasConflict,
    string? Warning);

public sealed record ChangeBackupRecord
{
    public string BackupId { get; init; } = Guid.NewGuid().ToString("N");
    public string TrackId { get; init; } = string.Empty;
    public DateTimeOffset TimestampUtc { get; init; } = DateTimeOffset.UtcNow;
    public string OperationType { get; init; } = string.Empty;
    public string OriginalFilePath { get; init; } = string.Empty;
    public string NewFilePath { get; init; } = string.Empty;
    public AudioMetadataSnapshot OriginalMetadata { get; init; } = new();
    public AudioMetadataSnapshot AppliedMetadata { get; init; } = new();
    public bool IsRestored { get; init; }
}

public sealed record ConfidenceThresholds
{
    public int VeryHighMinimum { get; init; } = 95;
    public int HighMinimum { get; init; } = 85;
    public int MediumMinimum { get; init; } = 65;
}

public sealed class AppSettings
{
    public string AcoustIdApiKey { get; set; } = string.Empty;
    public string FpcalcExecutablePath { get; set; } = "fpcalc.exe";
    public bool OfflineMode { get; set; }
    public ConfidenceThresholds Thresholds { get; set; } = new();
    public List<string> LibraryFolders { get; set; } = [];
    public string FileNameTemplate { get; set; } = "{Artist} - {Title}";
    public string FolderStructureTemplate { get; set; } = "{Artist}/{Album}/{Track:00} - {Title}";
    public bool CreateBackupBeforeWrite { get; set; } = true;
    public bool EmbedArtworkAutomaticallyOnlyForVeryHigh { get; set; } = false;
    public int ArtworkMaxDimensionPx { get; set; } = 1000;
    public int MaxConcurrentFingerprints { get; set; } = 4;
    public string Theme { get; set; } = "DarkCharcoal";
    public string DatabasePath { get; set; } = string.Empty;
    public string BackupDirectory { get; set; } = string.Empty;
}

public sealed record BatchProgressReport(
    int Completed,
    int Total,
    int Succeeded,
    int NeedsReview,
    int Failed,
    string CurrentFile,
    string StageMessage,
    bool IsPaused);
