using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using TuneTag.Core.Interfaces;
using TuneTag.Core.Models;
using TuneTag.Core.Services;
using TuneTag.Infrastructure.Audio;
using TuneTag.Infrastructure.Persistence;
using TuneTag.Infrastructure.Services;

namespace TuneTag.App.ViewModels;

public sealed record BatchLogEntry(string TimeLabel, string FileName, string Outcome, string Detail, string Tone);

public sealed partial class CandidateOptionViewModel : ObservableObject
{
    public int Index { get; }
    public IdentificationCandidate Candidate { get; }
    public bool IsActive { get; }

    public CandidateOptionViewModel(int index, IdentificationCandidate candidate, bool isActive)
    {
        Index = index;
        Candidate = candidate;
        IsActive = isActive;
    }

    public string Title => string.IsNullOrWhiteSpace(Candidate.Title) ? "Untitled" : Candidate.Title;
    public string ScoreLabel => $"{Candidate.AcoustIdScore * 100:0}% FP";
    public string Subtitle
    {
        get
        {
            string yearPart = Candidate.Year.HasValue ? $" ({Candidate.Year.Value})" : string.Empty;
            string disamb = !string.IsNullOrWhiteSpace(Candidate.Disambiguation) ? $" · {Candidate.Disambiguation}" : string.Empty;
            return $"{Candidate.Artist} · {Candidate.Album}{yearPart}{disamb}";
        }
    }
}

public sealed partial class MetadataDiffRowViewModel : ObservableObject
{
    public string Field { get; }
    public string Original { get; }
    public string Proposed { get; }
    public bool IsChanged { get; }

    public MetadataDiffRowViewModel(string field, string original, string proposed)
    {
        Field = field;
        Original = string.IsNullOrWhiteSpace(original) ? "—" : original;
        Proposed = string.IsNullOrWhiteSpace(proposed) ? "—" : proposed;
        IsChanged = !string.IsNullOrWhiteSpace(proposed) && !string.Equals(original ?? string.Empty, proposed, StringComparison.Ordinal);
    }
}

public sealed partial class DuplicateTrackItemViewModel : ObservableObject
{
    public TrackRecord Track { get; }
    public bool IsBestQuality { get; }

    [ObservableProperty] private bool _isSelected;

    public DuplicateTrackItemViewModel(TrackRecord track, bool isBestQuality)
    {
        Track = track;
        IsBestQuality = isBestQuality;
    }

    public string FileName => Track.FileName;
    public string FilePath => Track.FilePath;
    public string QualityLine =>
        $"{Track.Format.ToString().ToUpperInvariant()} · {Track.BitrateKbps} kbps · {Track.SampleRateHz / 1000.0:0.0} kHz · {Track.FileSizeBytes / (1024.0 * 1024.0):0.0} MB";
    public string BadgeText => IsBestQuality ? "Keep (Best)" : "Duplicate";
    public string BadgeTone => IsBestQuality ? "Green" : "Amber";
}

public sealed partial class DuplicateGroupViewModel : ObservableObject
{
    public string GroupKey { get; }
    public string MatchReason { get; }
    public ObservableCollection<DuplicateTrackItemViewModel> Items { get; } = [];

    public DuplicateGroupViewModel(DuplicateGroup group)
    {
        GroupKey = group.GroupKey;
        MatchReason = group.MatchReason;
        for (int i = 0; i < group.Tracks.Count; i++)
        {
            Items.Add(new DuplicateTrackItemViewModel(group.Tracks[i], isBestQuality: i == 0));
        }
    }

    public string GroupTitle => Items.Count > 0 ? $"{Items[0].Track.ProposedMetadata?.Title ?? Items[0].Track.OriginalMetadata.Title} ({Items.Count} copies)" : "Duplicate Group";
}

public sealed partial class TrackRowViewModel : ObservableObject
{
    public TrackRecord Record { get; }

    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private bool _isArtworkSelected;
    [ObservableProperty] private BitmapImage? _thumbnail;

    public TrackRowViewModel(TrackRecord record) => Record = record;

    public string FileName => Record.FileName;
    public string FilePath => Record.FilePath;
    public string FormatLabel => Record.Format.ToString().ToUpperInvariant();
    public string DurationFormatted => TimeSpan.FromSeconds(Math.Max(0, Record.DurationSeconds)).ToString(@"mm\:ss");
    public string FileSizeFormatted => $"{Record.FileSizeBytes / (1024.0 * 1024.0):0.0} MB";
    public string FormatSubline => $"{FormatLabel} · {DurationFormatted} · {FileSizeFormatted}";
    public string DisplayTitle
    {
        get
        {
            string val = !string.IsNullOrWhiteSpace(Record.ProposedMetadata?.Title)
                ? Record.ProposedMetadata.Title
                : Record.OriginalMetadata.Title;
            return string.IsNullOrWhiteSpace(val) ? "—" : val;
        }
    }
    public string DisplayArtist
    {
        get
        {
            string val = !string.IsNullOrWhiteSpace(Record.ProposedMetadata?.Artist)
                ? Record.ProposedMetadata.Artist
                : Record.OriginalMetadata.Artist;
            return string.IsNullOrWhiteSpace(val) ? "—" : val;
        }
    }
    public string DisplayAlbum
    {
        get
        {
            string val = !string.IsNullOrWhiteSpace(Record.ProposedMetadata?.Album)
                ? Record.ProposedMetadata.Album
                : Record.OriginalMetadata.Album;
            return string.IsNullOrWhiteSpace(val) ? "—" : val;
        }
    }
    public string ConfidenceDisplay => Record.Confidence.Level switch
    {
        ConfidenceLevel.VeryHigh => $"{Record.Confidence.OverallPercentage}% · Very High",
        ConfidenceLevel.High => $"{Record.Confidence.OverallPercentage}% · High",
        ConfidenceLevel.Medium => $"{Record.Confidence.OverallPercentage}% · Medium",
        ConfidenceLevel.Low => $"{Record.Confidence.OverallPercentage}% · Low",
        _ => "Unidentified"
    };
    public string ConfidenceTone => Record.Confidence.Level switch
    {
        ConfidenceLevel.VeryHigh => "Green",
        ConfidenceLevel.High => "Green",
        ConfidenceLevel.Medium => "Amber",
        ConfidenceLevel.Low => "Red",
        _ => "Muted"
    };
    public string ConfidenceTooltip => $"{Record.Confidence.Explanation}\n\n" +
        $"Fingerprint Confidence: {Record.Confidence.FingerprintConfidenceScore}%\n" +
        $"Metadata Completeness: {Record.Confidence.MetadataCompletenessScore}%\n" +
        $"Existing Tag Agreement: {Record.Confidence.ExistingTagAgreementScore}%";
    public string MatchStatusDisplay => string.IsNullOrWhiteSpace(Record.Mismatch.FilenameStatus) ? "Not evaluated" : Record.Mismatch.FilenameStatus;
    public string MatchTone
    {
        get
        {
            if (Record.Mismatch.HasFilenameMismatch || Record.Mismatch.HasMetadataMismatch) return "Red";
            if (Record.Mismatch.IsGenericFilename || Record.Mismatch.HasVersionWarning || Record.Candidates.Count > 1) return "Amber";
            if (Record.Confidence.Level == ConfidenceLevel.Unidentified) return "Muted";
            return "Green";
        }
    }
    public string EditStatusDisplay => Record.Status switch
    {
        TrackEditStatus.ReadyForReview => "Review",
        TrackEditStatus.Identifying => "Working",
        TrackEditStatus.Error => "Error",
        _ => Record.Status.ToString()
    };
    public string StatusTone => Record.Status switch
    {
        TrackEditStatus.Applied => "Green",
        TrackEditStatus.Error => "Red",
        TrackEditStatus.Identifying => "Blue",
        TrackEditStatus.ReadyForReview => "Amber",
        _ => "Muted"
    };
    public string ArtworkStatusDisplay => Record.OriginalMetadata.HasArtwork ? "Embedded" : "Missing";
    public bool HasEmbeddedArtwork => Record.OriginalMetadata.HasArtwork;
    public bool CanFetchCoverArt => !string.IsNullOrWhiteSpace(Record.ProposedMetadata?.MusicBrainzReleaseId);
    public string InspectorSubtitle =>
        $"{FormatLabel} · {Record.BitrateKbps} kbps · {Record.SampleRateHz / 1000.0:0.0} kHz · {Record.FileSizeBytes / (1024.0 * 1024.0):0.00} MB";

    public void NotifyModelChanged()
    {
        OnPropertyChanged(string.Empty);
    }
}

public sealed partial class MainViewModel : ObservableObject
{
    private readonly ISettingsStore _settingsStore;
    private readonly ILibraryRepository _repository;
    private readonly ITagService _tagService;
    private readonly LibraryScannerService _scanner;
    private readonly IdentificationPipelineService _pipeline;
    private readonly IBackupService _backupService;
    private readonly ICoverArtClient _coverArtClient;
    private readonly LibraryOrganizerEngine _organizer;
    private readonly LocalDiagnosticLogger _logger;

    private readonly List<TrackRowViewModel> _allRows = [];
    private CancellationTokenSource? _activeOperationCts;
    private PauseTokenSource? _pauseSource;
    private CancellationTokenSource? _searchDebounceCts;

    [ObservableProperty] private string _activeSection = "MusicLibrary";
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private LibraryFilterKind _selectedFilter = LibraryFilterKind.All;
    [ObservableProperty] private TrackRowViewModel? _selectedTrack;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isPaused;
    [ObservableProperty] private double _progressPercent;
    [ObservableProperty] private string _progressSummary = "Ready";
    [ObservableProperty] private string _statusBannerMessage = "Ready · Drop audio files or click Add Files / Scan Folder to load music.";
    [ObservableProperty] private string _statusBannerTone = "Info";

    // Readiness diagnostics
    [ObservableProperty] private bool _fpcalcDetected;
    [ObservableProperty] private string _fpcalcStatusText = "Checking Chromaprint...";
    [ObservableProperty] private bool _hasAcoustIdKey;
    [ObservableProperty] private string _acoustIdStatusText = "AcoustID API key not configured";
    [ObservableProperty] private int _selectedTracksCount;
    [ObservableProperty] private string _identifyButtonLabel = "Identify";
    [ObservableProperty] private string _activeBatchStage = "Idle";
    [ObservableProperty] private int _batchCompletedCount;
    [ObservableProperty] private int _batchTotalCount;
    [ObservableProperty] private int _batchSucceededCount;
    [ObservableProperty] private int _batchNeedsReviewCount;
    [ObservableProperty] private int _batchFailedCount;

    // Dashboard metrics
    [ObservableProperty] private int _totalTracksCount;
    [ObservableProperty] private int _identifiedTracksCount;
    [ObservableProperty] private int _veryHighConfidenceCount;
    [ObservableProperty] private int _mediumLowConfidenceCount;
    [ObservableProperty] private int _unidentifiedCount;
    [ObservableProperty] private int _needsReviewCount;
    [ObservableProperty] private int _metadataProblemsCount;
    [ObservableProperty] private int _missingArtworkCount;
    [ObservableProperty] private int _duplicateGroupsCount;
    [ObservableProperty] private int _backupHistoryCount;

    // Duplicate & Artwork batch selection state
    [ObservableProperty] private int _selectedDuplicatesCount;
    [ObservableProperty] private bool _hasSelectedDuplicates;
    [ObservableProperty] private string _recycleDuplicatesButtonLabel = "Move to Recycle Bin";
    [ObservableProperty] private string _removeDuplicatesButtonLabel = "Remove from Library";
    [ObservableProperty] private int _selectedArtworkCount;
    [ObservableProperty] private bool _hasSelectedArtwork;
    [ObservableProperty] private string _fetchArtworkBatchLabel = "Fetch Cover Art";
    [ObservableProperty] private string _embedArtworkBatchLabel = "Apply Local Image";

    // Inspector state
    [ObservableProperty] private bool _isEditingManual;
    [ObservableProperty] private bool _showEvidenceDetails;
    [ObservableProperty] private bool _hasSelectedFormatWarning;
    [ObservableProperty] private string _selectedFormatWarningTitle = string.Empty;
    [ObservableProperty] private string _selectedFormatWarningNotes = string.Empty;
    [ObservableProperty] private bool _canWriteSelectedTags;
    [ObservableProperty] private string _selectedMismatchTone = "Muted";
    [ObservableProperty] private bool _hasMultipleCandidates;

    // Manual edit draft fields
    [ObservableProperty] private string _draftTitle = string.Empty;
    [ObservableProperty] private string _draftArtist = string.Empty;
    [ObservableProperty] private string _draftAlbum = string.Empty;
    [ObservableProperty] private string _draftAlbumArtist = string.Empty;
    [ObservableProperty] private string _draftGenre = string.Empty;
    [ObservableProperty] private string _draftYear = string.Empty;
    [ObservableProperty] private string _draftTrackNumber = string.Empty;
    [ObservableProperty] private string _draftDiscNumber = string.Empty;

    // Modal state
    [ObservableProperty] private bool _isOrganizerOpen;
    [ObservableProperty] private bool _organizeIntoFolders;
    [ObservableProperty] private bool _isHistoryOpen;
    [ObservableProperty] private string _organizerFileTemplate = "{Artist} - {Title}";
    [ObservableProperty] private string _organizerFolderTemplate = "{Artist}/{Album}/{Track:00} - {Title}";

    // Settings
    public AppSettings Settings { get; }
    public IReadOnlyCollection<FormatCapability> SupportedFormats => FormatSupportRegistry.All;
    public ObservableCollection<TrackRowViewModel> FilteredTracks { get; } = [];
    public ObservableCollection<TrackRowViewModel> MissingArtworkTracks { get; } = [];
    public ObservableCollection<TrackRowViewModel> EmbeddedArtworkTracks { get; } = [];
    public ObservableCollection<DuplicateGroupViewModel> DuplicateGroups { get; } = [];
    public ObservableCollection<ChangeBackupRecord> BackupHistory { get; } = [];
    public ObservableCollection<RenamePreviewItem> RenamePreviews { get; } = [];
    public ObservableCollection<BatchLogEntry> IdentificationLog { get; } = [];
    public ObservableCollection<CandidateOptionViewModel> SelectedCandidates { get; } = [];
    public ObservableCollection<MetadataDiffRowViewModel> SelectedMetadataDiffs { get; } = [];

    public MainViewModel(
        ISettingsStore settingsStore,
        AppSettings settings,
        ILibraryRepository repository,
        ITagService tagService,
        LibraryScannerService scanner,
        IdentificationPipelineService pipeline,
        IBackupService backupService,
        ICoverArtClient coverArtClient,
        LibraryOrganizerEngine organizer,
        LocalDiagnosticLogger logger)
    {
        _settingsStore = settingsStore;
        Settings = settings;
        _repository = repository;
        _tagService = tagService;
        _scanner = scanner;
        _pipeline = pipeline;
        _backupService = backupService;
        _coverArtClient = coverArtClient;
        _organizer = organizer;
        _logger = logger;

        OrganizerFileTemplate = Settings.FileNameTemplate;
        OrganizerFolderTemplate = Settings.FolderStructureTemplate;
    }

    public async Task InitializeAsync()
    {
        RefreshDiagnostics();
        var tracks = await _repository.GetAllTracksAsync();
        _allRows.Clear();
        foreach (var track in tracks)
        {
            var row = CreateTrackRow(track);
            _allRows.Add(row);
        }

        await RefreshBackupHistoryAsync();
        RefreshFilteredView();
        RefreshDashboardStats();
        RefreshDuplicates();
        RefreshArtworkLists();

        if (SelectedTrack is null && FilteredTracks.Count > 0)
        {
            SelectedTrack = FilteredTracks[0];
        }

        _ = LoadThumbnailsInBackgroundAsync(_allRows.Take(80).ToList());
    }

    private TrackRowViewModel CreateTrackRow(TrackRecord track)
    {
        var row = new TrackRowViewModel(track);
        row.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(TrackRowViewModel.IsSelected))
            {
                UpdateSelectionCounters();
            }
            else if (args.PropertyName == nameof(TrackRowViewModel.IsArtworkSelected))
            {
                UpdateArtworkSelectionCounters();
            }
        };
        return row;
    }

    private async Task LoadThumbnailsInBackgroundAsync(IEnumerable<TrackRowViewModel> rows)
    {
        foreach (var row in rows)
        {
            if (!row.Record.OriginalMetadata.HasArtwork || row.Thumbnail is not null) continue;
            await LoadTrackThumbnailAsync(row);
        }
    }

    private async Task LoadTrackThumbnailAsync(TrackRowViewModel row)
    {
        try
        {
            byte[]? bytes = await _tagService.ExtractArtworkAsync(row.FilePath);
            if (bytes is not { Length: > 0 }) return;

            var bmp = DecodeBitmap(bytes, decodeWidth: 160);
            if (bmp is not null)
            {
                Application.Current?.Dispatcher.Invoke(() => row.Thumbnail = bmp);
            }
        }
        catch
        {
            // Ignore unreadable embedded images
        }
    }

    private static BitmapImage? DecodeBitmap(byte[] bytes, int decodeWidth)
    {
        try
        {
            using var ms = new MemoryStream(bytes);
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.DecodePixelWidth = decodeWidth;
            img.StreamSource = ms;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch
        {
            return null;
        }
    }

    partial void OnSearchQueryChanged(string value)
    {
        _searchDebounceCts?.Cancel();
        _searchDebounceCts = new CancellationTokenSource();
        var token = _searchDebounceCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(160, token);
                Application.Current?.Dispatcher.Invoke(RefreshFilteredView);
            }
            catch (TaskCanceledException)
            {
                // Debounced
            }
        }, token);
    }

    partial void OnSelectedFilterChanged(LibraryFilterKind value) => RefreshFilteredView();

    partial void OnSelectedTrackChanged(TrackRowViewModel? value)
    {
        IsEditingManual = false;
        ShowEvidenceDetails = false;
        RebuildInspectorState(value);
        UpdateSelectionCounters();

        if (value is not null && value.Record.OriginalMetadata.HasArtwork && value.Thumbnail is null)
        {
            _ = LoadTrackThumbnailAsync(value);
        }
    }

    private void RebuildInspectorState(TrackRowViewModel? row)
    {
        SelectedCandidates.Clear();
        SelectedMetadataDiffs.Clear();

        if (row is null)
        {
            HasSelectedFormatWarning = false;
            CanWriteSelectedTags = false;
            HasMultipleCandidates = false;
            SelectedMismatchTone = "Muted";
            return;
        }

        var record = row.Record;
        var cap = FormatSupportRegistry.GetCapability(record.Format);
        HasSelectedFormatWarning = cap.WriteSupport != WriteSupportLevel.Full;
        SelectedFormatWarningTitle = cap.WriteSupport == WriteSupportLevel.ReadOnly
            ? $"Write not supported ({row.FormatLabel}):"
            : $"Limited write support ({row.FormatLabel}):";
        SelectedFormatWarningNotes = cap.Notes;
        CanWriteSelectedTags = cap.WriteSupport != WriteSupportLevel.ReadOnly;

        SelectedMismatchTone = record.Mismatch.HasFilenameMismatch || record.Mismatch.HasMetadataMismatch
            ? "Red"
            : record.Mismatch.IsGenericFilename || record.Mismatch.HasVersionWarning || record.Candidates.Count > 1
                ? "Amber"
                : "Muted";

        for (int i = 0; i < record.Candidates.Count; i++)
        {
            SelectedCandidates.Add(new CandidateOptionViewModel(i, record.Candidates[i], i == record.SelectedCandidateIndex));
        }
        HasMultipleCandidates = record.Candidates.Count > 1;

        var orig = record.OriginalMetadata;
        var prop = record.ProposedMetadata;
        SelectedMetadataDiffs.Add(new MetadataDiffRowViewModel("Title", orig.Title, prop?.Title ?? string.Empty));
        SelectedMetadataDiffs.Add(new MetadataDiffRowViewModel("Artist", orig.Artist, prop?.Artist ?? string.Empty));
        SelectedMetadataDiffs.Add(new MetadataDiffRowViewModel("Album", orig.Album, prop?.Album ?? string.Empty));
        SelectedMetadataDiffs.Add(new MetadataDiffRowViewModel("Album Artist", orig.AlbumArtist, prop?.AlbumArtist ?? string.Empty));
        SelectedMetadataDiffs.Add(new MetadataDiffRowViewModel("Year", orig.Year?.ToString() ?? string.Empty, prop?.Year?.ToString() ?? string.Empty));
        SelectedMetadataDiffs.Add(new MetadataDiffRowViewModel("Genre", orig.Genre, prop?.Genre ?? string.Empty));
        SelectedMetadataDiffs.Add(new MetadataDiffRowViewModel(
            "Track / Disc",
            orig.TrackNumber.HasValue ? $"{orig.TrackNumber}/{orig.DiscNumber ?? 1}" : string.Empty,
            prop?.TrackNumber.HasValue == true ? $"{prop.TrackNumber}/{prop.DiscNumber ?? 1}" : string.Empty));
        SelectedMetadataDiffs.Add(new MetadataDiffRowViewModel(
            "Artwork",
            orig.HasArtwork ? "Embedded" : "Missing",
            prop?.HasArtwork == true ? "Cover Art Archive" : string.Empty));

        var seed = prop ?? orig;
        DraftTitle = seed.Title;
        DraftArtist = seed.Artist;
        DraftAlbum = seed.Album;
        DraftAlbumArtist = seed.AlbumArtist;
        DraftGenre = seed.Genre;
        DraftYear = seed.Year?.ToString() ?? string.Empty;
        DraftTrackNumber = seed.TrackNumber?.ToString() ?? string.Empty;
        DraftDiscNumber = seed.DiscNumber?.ToString() ?? string.Empty;
    }

    public void RefreshDiagnostics()
    {
        string resolved = ChromaprintFingerprintService.ResolveFpcalcPath(Settings.FpcalcExecutablePath);
        FpcalcDetected = !string.IsNullOrWhiteSpace(resolved);
        FpcalcStatusText = FpcalcDetected
            ? $"Detected: {resolved}"
            : "fpcalc.exe not found. Reinstall latest TuneTag or browse to fpcalc.exe below.";

        HasAcoustIdKey = !string.IsNullOrWhiteSpace(Settings.AcoustIdApiKey);
        AcoustIdStatusText = HasAcoustIdKey
            ? "API key configured for AcoustID v2 lookups."
            : "No AcoustID API key configured. Free key required for online song identification.";
    }

    private void SetStatus(string message, string tone = "Info")
    {
        StatusBannerMessage = message;
        StatusBannerTone = tone;
    }

    [RelayCommand]
    private void Navigate(string section)
    {
        ActiveSection = section;
        if (section == "NeedsReview")
        {
            SelectedFilter = LibraryFilterKind.NeedsReview;
        }
        else if (section == "MusicLibrary" && SelectedFilter == LibraryFilterKind.NeedsReview)
        {
            SelectedFilter = LibraryFilterKind.All;
        }
        else if (section == "Duplicates")
        {
            RefreshDuplicates();
        }
        else if (section == "Artwork")
        {
            RefreshArtworkLists();
        }
        else if (section is "IdentifyMusic" or "Settings")
        {
            RefreshDiagnostics();
        }
    }

    [RelayCommand]
    private void NavigateWithFilter(string arg)
    {
        if (string.IsNullOrWhiteSpace(arg)) return;
        string[] parts = arg.Split('|', StringSplitOptions.RemoveEmptyEntries);
        string section = parts[0];
        if (parts.Length > 1 && Enum.TryParse<LibraryFilterKind>(parts[1], ignoreCase: true, out var filter))
        {
            SelectedFilter = filter;
        }
        ActiveSection = section;
        if (section == "Duplicates") RefreshDuplicates();
        if (section == "Artwork") RefreshArtworkLists();
    }

    [RelayCommand]
    private void SetFilter(string filterName)
    {
        if (Enum.TryParse<LibraryFilterKind>(filterName, ignoreCase: true, out var kind))
        {
            SelectedFilter = kind;
        }
    }

    [RelayCommand]
    private async Task ScanFilesAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Music Files",
            Multiselect = true,
            Filter = "Audio Files|*.mp3;*.flac;*.wav;*.m4a;*.aac;*.ogg;*.wma;*.opus|All Files|*.*"
        };
        if (dialog.ShowDialog() == true)
        {
            await ImportPathsAsync(dialog.FileNames, recursive: false);
        }
    }

    [RelayCommand]
    private async Task ScanFolderAsync()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select Music Library Folder"
        };
        if (dialog.ShowDialog() == true)
        {
            if (!Settings.LibraryFolders.Contains(dialog.FolderName, StringComparer.OrdinalIgnoreCase))
            {
                Settings.LibraryFolders.Add(dialog.FolderName);
                await _settingsStore.SaveAsync(Settings);
            }
            await ImportPathsAsync([dialog.FolderName], recursive: true);
        }
    }

    public async Task ImportPathsAsync(IEnumerable<string> paths, bool recursive)
    {
        if (IsBusy) return;
        IsBusy = true;
        IsPaused = false;
        _activeOperationCts = new CancellationTokenSource();
        _pauseSource = new PauseTokenSource();

        try
        {
            var progress = new Progress<BatchProgressReport>(report =>
            {
                ProgressPercent = report.Total > 0 ? (report.Completed * 100.0 / report.Total) : 0;
                ProgressSummary = $"Scanning {report.Completed}/{report.Total}: {report.CurrentFile}";
                ActiveBatchStage = "Scanning audio files...";
            });

            var scanned = await _scanner.ScanPathsAsync(
                paths, recursive, _pauseSource, progress, _activeOperationCts.Token);

            var existingByPath = new Dictionary<string, TrackRowViewModel>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in _allRows) existingByPath[r.Record.FilePath] = r;

            var addedRows = new List<TrackRowViewModel>();
            foreach (var track in scanned)
            {
                if (!existingByPath.ContainsKey(track.FilePath))
                {
                    var row = CreateTrackRow(track);
                    _allRows.Add(row);
                    addedRows.Add(row);
                }
            }

            RefreshFilteredView();
            RefreshDashboardStats();
            RefreshDuplicates();
            RefreshArtworkLists();

            if (addedRows.Count > 0)
            {
                SelectedTrack = addedRows[0];
                _ = LoadThumbnailsInBackgroundAsync(addedRows.Take(80).ToList());
            }
            else if (SelectedTrack is null && FilteredTracks.Count > 0)
            {
                SelectedTrack = FilteredTracks[0];
            }

            if (ActiveSection is not ("MusicLibrary" or "NeedsReview"))
            {
                ActiveSection = "MusicLibrary";
            }

            int unreadable = scanned.Count(t => t.Status == TrackEditStatus.Error);
            ProgressSummary = $"Loaded {scanned.Count} track(s).";
            SetStatus(
                scanned.Count == 0
                    ? "No supported audio files found (MP3, FLAC, WAV, M4A, AAC, OGG, WMA, OPUS)."
                    : $"Scanned {scanned.Count} audio file(s) ({addedRows.Count} new)." +
                      (unreadable > 0 ? $" {unreadable} file(s) had read errors — select them to view details." : " Click Identify to run Chromaprint fingerprinting."),
                unreadable > 0 ? "Warn" : "Success");
        }
        catch (OperationCanceledException)
        {
            ProgressSummary = "Scan cancelled.";
            SetStatus("Library scan cancelled.", "Warn");
        }
        catch (Exception ex)
        {
            _logger.Error("Library scan failed", ex);
            SetStatus($"Scan error: {ex.Message}", "Error");
        }
        finally
        {
            IsBusy = false;
            IsPaused = false;
            ActiveBatchStage = "Idle";
            _activeOperationCts?.Dispose();
            _activeOperationCts = null;
            UpdateSelectionCounters();
        }
    }

    [RelayCommand]
    private async Task IdentifySelectedAsync()
    {
        var targets = _allRows.Where(r => r.IsSelected).Select(r => r.Record).ToList();
        if (targets.Count == 0 && SelectedTrack is not null)
        {
            targets.Add(SelectedTrack.Record);
        }
        if (targets.Count == 0)
        {
            targets = _allRows.Select(r => r.Record).ToList();
        }
        await RunIdentificationBatchAsync(targets);
    }

    [RelayCommand]
    private async Task IdentifyAllTracksAsync()
    {
        await RunIdentificationBatchAsync(_allRows.Select(r => r.Record).ToList());
    }

    [RelayCommand]
    private async Task IdentifySingleTrackAsync()
    {
        if (SelectedTrack is null) return;
        await RunIdentificationBatchAsync([SelectedTrack.Record]);
    }

    private async Task RunIdentificationBatchAsync(List<TrackRecord> targets)
    {
        if (IsBusy) return;
        if (targets.Count == 0)
        {
            SetStatus("Load music files first using Add Files or Scan Folder.", "Warn");
            return;
        }

        RefreshDiagnostics();

        if (!FpcalcDetected)
        {
            string msg = "Chromaprint (fpcalc.exe) was not found. Open Settings to check its path or install the latest TuneTag release.";
            SetStatus(msg, "Error");
            IdentificationLog.Insert(0, new BatchLogEntry(DateTime.Now.ToString("HH:mm:ss"), "Preflight check", "Missing fpcalc.exe", msg, "Red"));
            ActiveSection = "Settings";
            return;
        }

        if (!Settings.OfflineMode && !HasAcoustIdKey)
        {
            string msg = "Add your free AcoustID API key in Settings before running online song identification (or enable Offline Mode for cached & manual editing).";
            SetStatus(msg, "Warn");
            IdentificationLog.Insert(0, new BatchLogEntry(DateTime.Now.ToString("HH:mm:ss"), "Preflight check", "API key required", msg, "Amber"));
            ActiveSection = "Settings";
            return;
        }

        IsBusy = true;
        IsPaused = false;
        BatchCompletedCount = 0;
        BatchTotalCount = targets.Count;
        BatchSucceededCount = 0;
        BatchNeedsReviewCount = 0;
        BatchFailedCount = 0;
        ProgressPercent = 0;
        _activeOperationCts = new CancellationTokenSource();
        _pauseSource = new PauseTokenSource();

        try
        {
            var lastSeenCompleted = -1;
            var progress = new Progress<BatchProgressReport>(report =>
            {
                BatchCompletedCount = report.Completed;
                BatchTotalCount = report.Total;
                BatchSucceededCount = report.Succeeded;
                BatchNeedsReviewCount = report.NeedsReview;
                BatchFailedCount = report.Failed;
                ActiveBatchStage = report.StageMessage;
                ProgressPercent = report.Total > 0 ? (report.Completed * 100.0 / report.Total) : 0;
                ProgressSummary = $"{report.Completed}/{report.Total} · {report.CurrentFile}";

                if (report.Completed > lastSeenCompleted && report.Completed > 0)
                {
                    lastSeenCompleted = report.Completed;
                    string tone = report.StageMessage.StartsWith("Matched", StringComparison.OrdinalIgnoreCase)
                        ? "Green"
                        : report.StageMessage.Contains("No AcoustID", StringComparison.OrdinalIgnoreCase) || report.StageMessage.Contains("Offline", StringComparison.OrdinalIgnoreCase)
                            ? "Amber"
                            : "Red";
                    IdentificationLog.Insert(0, new BatchLogEntry(
                        DateTime.Now.ToString("HH:mm:ss"),
                        report.CurrentFile,
                        report.StageMessage.StartsWith("Matched", StringComparison.OrdinalIgnoreCase) ? "Matched" : "Notice",
                        report.StageMessage,
                        tone));
                    if (IdentificationLog.Count > 250) IdentificationLog.RemoveAt(IdentificationLog.Count - 1);
                }
            });

            await _pipeline.ProcessBatchAsync(
                targets, Settings, _pauseSource, progress, _activeOperationCts.Token);

            foreach (var row in _allRows) row.NotifyModelChanged();
            RebuildInspectorState(SelectedTrack);
            RefreshFilteredView();
            RefreshDashboardStats();
            RefreshDuplicates();
            RefreshArtworkLists();

            string? firstError = targets.FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.LastError))?.LastError;
            if (BatchFailedCount > 0 && BatchSucceededCount == 0 && BatchNeedsReviewCount == 0)
            {
                SetStatus($"Identification failed for {BatchFailedCount} track(s): {firstError ?? "Check Settings and Identify Music log."}", "Error");
            }
            else if (BatchFailedCount > 0)
            {
                SetStatus($"Done: {BatchSucceededCount} matched, {BatchNeedsReviewCount} needs review, {BatchFailedCount} failed/unmatched. {firstError}", "Warn");
            }
            else
            {
                SetStatus($"Identification complete: {BatchSucceededCount} matched, {BatchNeedsReviewCount} ready for review.", "Success");
            }

            ProgressSummary = $"Finished ({BatchSucceededCount} matched, {BatchNeedsReviewCount} review, {BatchFailedCount} failed).";
        }
        catch (OperationCanceledException)
        {
            ProgressSummary = "Identification cancelled.";
            SetStatus("Identification cancelled. Completed progress was saved to SQLite.", "Warn");
        }
        catch (Exception ex)
        {
            _logger.Error("Batch identification error", ex);
            SetStatus($"Identification error: {ex.Message}", "Error");
        }
        finally
        {
            IsBusy = false;
            IsPaused = false;
            ActiveBatchStage = "Idle";
            _activeOperationCts?.Dispose();
            _activeOperationCts = null;
            UpdateSelectionCounters();
        }
    }

    [RelayCommand]
    private void TogglePause()
    {
        if (!IsBusy || _pauseSource is null) return;
        if (_pauseSource.IsPaused)
        {
            _pauseSource.Resume();
            IsPaused = false;
            ActiveBatchStage = "Resumed";
        }
        else
        {
            _pauseSource.Pause();
            IsPaused = true;
            ActiveBatchStage = "Paused";
        }
    }

    [RelayCommand]
    private void CancelActiveOperation()
    {
        _activeOperationCts?.Cancel();
    }

    [RelayCommand]
    private void ToggleSelectAllVisible()
    {
        bool allSelected = FilteredTracks.Count > 0 && FilteredTracks.All(r => r.IsSelected);
        foreach (var row in FilteredTracks)
        {
            row.IsSelected = !allSelected;
        }
        UpdateSelectionCounters();
    }

    [RelayCommand]
    private void SelectByRule(string rule)
    {
        foreach (var row in _allRows)
        {
            row.IsSelected = rule switch
            {
                "All" => true,
                "None" => false,
                "VeryHigh" => row.Record.Confidence.Level == ConfidenceLevel.VeryHigh,
                "High" => row.Record.Confidence.Level == ConfidenceLevel.High,
                "Mismatches" => row.Record.Mismatch.HasFilenameMismatch || row.Record.Mismatch.HasMetadataMismatch,
                "Unidentified" => row.Record.Confidence.Level == ConfidenceLevel.Unidentified,
                _ => false
            };
        }
        UpdateSelectionCounters();
        SetStatus($"Selected {SelectedTracksCount} track(s) matching \"{rule}\".", "Info");
    }

    [RelayCommand]
    private async Task ApplyApprovedSelectedAsync()
    {
        var targets = _allRows
            .Where(r => r.IsSelected && r.Record.ProposedMetadata is not null)
            .ToList();

        if (targets.Count == 0 && SelectedTrack?.Record.ProposedMetadata is not null)
        {
            targets.Add(SelectedTrack);
        }

        if (targets.Count == 0)
        {
            SetStatus("No identified songs selected with proposed tags to apply.", "Warn");
            return;
        }

        await ApplyTagsToRowsAsync(targets);
    }

    [RelayCommand]
    private async Task ApplyProposedForSelectedAsync()
    {
        if (SelectedTrack?.Record.ProposedMetadata is null)
        {
            SetStatus("Run Identify first or use Edit Manually to save tags offline.", "Warn");
            return;
        }
        await ApplyTagsToRowsAsync([SelectedTrack]);
    }

    private async Task ApplyTagsToRowsAsync(List<TrackRowViewModel> targets)
    {
        int applied = 0, skipped = 0;
        string? lastError = null;
        foreach (var row in targets)
        {
            try
            {
                byte[]? artBytes = null;
                string? artMime = null;
                var cap = FormatSupportRegistry.GetCapability(row.Record.Format);
                if (cap.SupportsEmbeddedArtwork &&
                    !string.IsNullOrWhiteSpace(row.Record.ProposedMetadata?.MusicBrainzReleaseId) &&
                    !Settings.OfflineMode &&
                    (row.Record.Confidence.Level is ConfidenceLevel.VeryHigh or ConfidenceLevel.High || targets.Count == 1))
                {
                    var art = await _coverArtClient.DownloadFrontCoverAsync(
                        row.Record.ProposedMetadata.MusicBrainzReleaseId,
                        Settings.ArtworkMaxDimensionPx);
                    if (art.Success)
                    {
                        artBytes = art.ImageBytes;
                        artMime = art.MimeType;
                    }
                }

                await _backupService.ApplyMetadataWithBackupAsync(
                    row.Record,
                    row.Record.ProposedMetadata!,
                    artBytes,
                    artMime);

                if (artBytes is { Length: > 0 })
                {
                    row.Thumbnail = DecodeBitmap(artBytes, 160);
                }
                row.NotifyModelChanged();
                applied++;
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                _logger.Warn($"Skipped applying tags to {row.FileName}: {ex.Message}");
                skipped++;
            }
        }

        RebuildInspectorState(SelectedTrack);
        await RefreshBackupHistoryAsync();
        RefreshDashboardStats();
        RefreshArtworkLists();
        SetStatus(
            $"Applied metadata with backups to {applied} track(s)." +
            (skipped > 0 ? $" {skipped} skipped: {lastError}" : string.Empty),
            skipped > 0 ? "Warn" : "Success");
    }

    [RelayCommand]
    private void ToggleManualEdit() => IsEditingManual = !IsEditingManual;

    [RelayCommand]
    private void ToggleEvidence() => ShowEvidenceDetails = !ShowEvidenceDetails;

    [RelayCommand]
    private async Task SaveManualMetadataAsync()
    {
        if (SelectedTrack is null) return;
        int? parsedYear = int.TryParse(DraftYear.Trim(), out int y) && y > 0 ? y : null;
        int? parsedTrack = int.TryParse(DraftTrackNumber.Trim(), out int t) && t > 0 ? t : null;
        int? parsedDisc = int.TryParse(DraftDiscNumber.Trim(), out int d) && d > 0 ? d : null;

        var edited = new AudioMetadataSnapshot
        {
            Title = DraftTitle.Trim(),
            Artist = DraftArtist.Trim(),
            Album = DraftAlbum.Trim(),
            AlbumArtist = DraftAlbumArtist.Trim(),
            Genre = DraftGenre.Trim(),
            Year = parsedYear,
            TrackNumber = parsedTrack,
            DiscNumber = parsedDisc,
            HasArtwork = SelectedTrack.Record.OriginalMetadata.HasArtwork,
            ArtworkHash = SelectedTrack.Record.OriginalMetadata.ArtworkHash,
            ArtworkMimeType = SelectedTrack.Record.OriginalMetadata.ArtworkMimeType,
            MusicBrainzRecordingId = SelectedTrack.Record.OriginalMetadata.MusicBrainzRecordingId,
            MusicBrainzReleaseId = SelectedTrack.Record.OriginalMetadata.MusicBrainzReleaseId
        };

        try
        {
            await _backupService.ApplyMetadataWithBackupAsync(SelectedTrack.Record, edited);
            SelectedTrack.NotifyModelChanged();
            IsEditingManual = false;
            RebuildInspectorState(SelectedTrack);
            await RefreshBackupHistoryAsync();
            RefreshDashboardStats();
            SetStatus($"Saved manual tags to {SelectedTrack.FileName} (backup recorded).", "Success");
        }
        catch (Exception ex)
        {
            SetStatus($"Could not save tags: {ex.Message}", "Error");
        }
    }

    [RelayCommand]
    private async Task EmbedLocalArtworkAsync(TrackRowViewModel? target)
    {
        var row = target ?? SelectedTrack;
        if (row is null) return;

        var cap = FormatSupportRegistry.GetCapability(row.Record.Format);
        if (!cap.SupportsEmbeddedArtwork)
        {
            SetStatus($"Embedded artwork is not supported for {row.FormatLabel}: {cap.Notes}", "Warn");
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = "Choose Cover Image",
            Filter = "Images|*.jpg;*.jpeg;*.png;*.webp|All Files|*.*"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            byte[] bytes = await File.ReadAllBytesAsync(dialog.FileName);
            string ext = Path.GetExtension(dialog.FileName).ToLowerInvariant();
            string mime = ext switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "image/jpeg"
            };

            await _backupService.ApplyMetadataWithBackupAsync(row.Record, row.Record.OriginalMetadata, bytes, mime);
            row.Thumbnail = DecodeBitmap(bytes, 160);
            row.NotifyModelChanged();
            RebuildInspectorState(SelectedTrack);
            await RefreshBackupHistoryAsync();
            RefreshDashboardStats();
            RefreshArtworkLists();
            SetStatus($"Embedded cover art into {row.FileName}.", "Success");
        }
        catch (Exception ex)
        {
            SetStatus($"Failed to embed cover art: {ex.Message}", "Error");
        }
    }

    [RelayCommand]
    private async Task FetchCoverArtForTrackAsync(TrackRowViewModel? target)
    {
        var row = target ?? SelectedTrack;
        if (row is null) return;
        if (Settings.OfflineMode)
        {
            SetStatus("Disable Offline Mode in Settings to fetch cover art from Cover Art Archive.", "Warn");
            return;
        }

        string? releaseId = row.Record.ProposedMetadata?.MusicBrainzReleaseId ?? row.Record.OriginalMetadata.MusicBrainzReleaseId;
        if (string.IsNullOrWhiteSpace(releaseId))
        {
            SetStatus("Identify this track first so TuneTag has a MusicBrainz release ID.", "Warn");
            return;
        }

        var art = await _coverArtClient.DownloadFrontCoverAsync(releaseId, Settings.ArtworkMaxDimensionPx);
        if (!art.Success || art.ImageBytes is null)
        {
            SetStatus(art.ErrorMessage ?? "Cover art not found for this release.", "Warn");
            return;
        }

        try
        {
            await _backupService.ApplyMetadataWithBackupAsync(row.Record, row.Record.OriginalMetadata, art.ImageBytes, art.MimeType);
            row.Thumbnail = DecodeBitmap(art.ImageBytes, 160);
            row.NotifyModelChanged();
            RebuildInspectorState(SelectedTrack);
            await RefreshBackupHistoryAsync();
            RefreshDashboardStats();
            RefreshArtworkLists();
            SetStatus($"Downloaded and embedded cover art for {row.FileName}.", "Success");
        }
        catch (Exception ex)
        {
            SetStatus($"Could not embed cover art: {ex.Message}", "Error");
        }
    }

    [RelayCommand]
    private void SkipSelectedTrack()
    {
        if (SelectedTrack is null) return;
        SelectedTrack.Record.Status = TrackEditStatus.Skipped;
        SelectedTrack.NotifyModelChanged();
        _ = _repository.UpsertTrackAsync(SelectedTrack.Record);
        SetStatus($"Marked {SelectedTrack.FileName} as skipped.", "Info");
    }

    [RelayCommand]
    private void SelectCandidate(int candidateIndex)
    {
        if (SelectedTrack is null) return;
        _pipeline.ApplyCandidateSelection(
            SelectedTrack.Record,
            SelectedTrack.Record.Candidates,
            candidateIndex,
            Settings.Thresholds);
        SelectedTrack.NotifyModelChanged();
        RebuildInspectorState(SelectedTrack);
        RefreshDashboardStats();
        SetStatus("Switched to alternative MusicBrainz recording and recalculated scores.", "Info");
    }

    [RelayCommand]
    private async Task UndoBackupAsync(ChangeBackupRecord? backup)
    {
        if (backup is null) return;
        var res = await _backupService.UndoBackupAsync(backup);
        SetStatus(
            res.Success
                ? $"Restored original state for {Path.GetFileName(backup.OriginalFilePath)}."
                : res.WarningOrError ?? "Restore failed.",
            res.Success ? "Success" : "Error");
        await InitializeAsync();
    }

    [RelayCommand]
    private void OpenOrganizer()
    {
        RefreshRenamePreview();
        IsOrganizerOpen = true;
    }

    [RelayCommand]
    private void CloseOrganizer() => IsOrganizerOpen = false;

    [RelayCommand]
    private void RefreshRenamePreview()
    {
        var targets = _allRows.Where(r => r.IsSelected).Select(r => r.Record).ToList();
        if (targets.Count == 0) targets = FilteredTracks.Select(r => r.Record).ToList();

        RenamePreviews.Clear();
        foreach (var item in _organizer.BuildRenamePreview(
            targets,
            OrganizerFileTemplate,
            OrganizeIntoFolders,
            folderTemplate: OrganizerFolderTemplate))
        {
            RenamePreviews.Add(item);
        }
    }

    [RelayCommand]
    private async Task ApplyRenamesAsync()
    {
        Settings.FileNameTemplate = OrganizerFileTemplate;
        Settings.FolderStructureTemplate = OrganizerFolderTemplate;
        await _settingsStore.SaveAsync(Settings);

        var rowsById = _allRows.ToDictionary(r => r.Record.Id);
        int renamed = 0, skipped = 0;
        foreach (var item in RenamePreviews)
        {
            if (item.HasConflict || string.Equals(item.OriginalPath, item.ProposedPath, StringComparison.OrdinalIgnoreCase))
            {
                skipped++;
                continue;
            }
            if (!rowsById.TryGetValue(item.TrackId, out var row)) continue;
            try
            {
                await _backupService.RenameOrMoveWithBackupAsync(row.Record, item.ProposedPath);
                row.NotifyModelChanged();
                renamed++;
            }
            catch (Exception ex)
            {
                _logger.Warn($"Failed to rename {row.FileName}: {ex.Message}");
                skipped++;
            }
        }

        IsOrganizerOpen = false;
        await RefreshBackupHistoryAsync();
        RefreshFilteredView();
        RebuildInspectorState(SelectedTrack);
        SetStatus($"Renamed/organised {renamed} file(s) with reversible path backups." + (skipped > 0 ? $" {skipped} skipped." : string.Empty), renamed > 0 ? "Success" : "Warn");
    }

    [RelayCommand]
    private void OpenHistory() => IsHistoryOpen = true;

    [RelayCommand]
    private void CloseHistory() => IsHistoryOpen = false;

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        await _settingsStore.SaveAsync(Settings);
        RefreshDiagnostics();
        SetStatus("Settings saved to local configuration.", "Success");
    }

    [RelayCommand]
    private async Task ClearCacheAsync()
    {
        await _repository.ClearCacheAsync();
        SetStatus("Local SQLite fingerprint cache cleared.", "Info");
    }

    [RelayCommand]
    private void BrowseFpcalc()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Locate Chromaprint fpcalc.exe",
            Filter = "Executable|fpcalc.exe;*.exe|All Files|*.*"
        };
        if (dialog.ShowDialog() == true)
        {
            Settings.FpcalcExecutablePath = dialog.FileName;
            OnPropertyChanged(nameof(Settings));
            RefreshDiagnostics();
            SetStatus($"Selected fpcalc.exe: {dialog.FileName}", "Info");
        }
    }

    [RelayCommand]
    private void OpenAcoustIdKeyPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://acoustid.org/new-application") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            SetStatus($"Open https://acoustid.org/new-application in your browser ({ex.Message}).", "Info");
        }
    }

    [RelayCommand]
    private void OpenLogsFolder()
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TuneTag",
                "logs");
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            SetStatus($"Could not open logs folder: {ex.Message}", "Warn");
        }
    }

    [RelayCommand]
    private void OpenFileLocation(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return;
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            SetStatus($"Could not reveal file: {ex.Message}", "Warn");
        }
    }

    private void UpdateSelectionCounters()
    {
        SelectedTracksCount = _allRows.Count(r => r.IsSelected);
        if (SelectedTracksCount > 0)
        {
            IdentifyButtonLabel = $"Identify ({SelectedTracksCount})";
        }
        else if (SelectedTrack is not null)
        {
            IdentifyButtonLabel = "Identify";
        }
        else if (_allRows.Count > 0)
        {
            IdentifyButtonLabel = $"Identify All ({_allRows.Count})";
        }
        else
        {
            IdentifyButtonLabel = "Identify";
        }
    }

    private void RefreshFilteredView()
    {
        FilteredTracks.Clear();
        string q = SearchQuery.Trim();

        foreach (var row in _allRows)
        {
            if (!MismatchDetector.MatchesFilter(row.Record, SelectedFilter)) continue;

            if (!string.IsNullOrEmpty(q))
            {
                bool hit = row.FileName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                           row.DisplayTitle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                           row.DisplayArtist.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                           row.DisplayAlbum.Contains(q, StringComparison.OrdinalIgnoreCase);
                if (!hit) continue;
            }

            FilteredTracks.Add(row);
        }

        UpdateSelectionCounters();
    }

    [RelayCommand]
    private void SelectLowerQualityDuplicates()
    {
        foreach (var group in DuplicateGroups)
        {
            foreach (var item in group.Items)
            {
                item.IsSelected = !item.IsBestQuality;
            }
        }
        UpdateDuplicateSelectionCounters();
        SetStatus($"Selected {SelectedDuplicatesCount} lower-quality duplicate file(s).", "Info");
    }

    [RelayCommand]
    private void SelectGroupLowerQuality(DuplicateGroupViewModel? group)
    {
        if (group is null) return;
        foreach (var item in group.Items)
        {
            item.IsSelected = !item.IsBestQuality;
        }
        UpdateDuplicateSelectionCounters();
    }

    [RelayCommand]
    private void SelectAllDuplicates()
    {
        foreach (var group in DuplicateGroups)
        {
            foreach (var item in group.Items)
            {
                item.IsSelected = true;
            }
        }
        UpdateDuplicateSelectionCounters();
    }

    [RelayCommand]
    private void ClearDuplicateSelection()
    {
        foreach (var group in DuplicateGroups)
        {
            foreach (var item in group.Items)
            {
                item.IsSelected = false;
            }
        }
        UpdateDuplicateSelectionCounters();
    }

    [RelayCommand]
    private async Task RemoveSelectedDuplicatesFromLibraryAsync()
    {
        var selectedIds = DuplicateGroups
            .SelectMany(g => g.Items)
            .Where(i => i.IsSelected)
            .Select(i => i.Track.Id)
            .Distinct()
            .ToHashSet(StringComparer.Ordinal);

        if (selectedIds.Count == 0)
        {
            SetStatus("Select one or more duplicate tracks first.", "Warn");
            return;
        }

        foreach (string id in selectedIds)
        {
            await _repository.DeleteTrackAsync(id);
        }

        _allRows.RemoveAll(r => selectedIds.Contains(r.Record.Id));
        if (SelectedTrack is not null && selectedIds.Contains(SelectedTrack.Record.Id))
        {
            SelectedTrack = _allRows.FirstOrDefault();
        }

        RefreshFilteredView();
        RefreshDuplicates();
        RefreshArtworkLists();
        RefreshDashboardStats();
        SetStatus($"Removed {selectedIds.Count} duplicate(s) from TuneTag library (files on disk untouched).", "Success");
    }

    [RelayCommand]
    private async Task RecycleSelectedDuplicatesAsync()
    {
        var selectedItems = DuplicateGroups
            .SelectMany(g => g.Items)
            .Where(i => i.IsSelected)
            .GroupBy(i => i.Track.Id, StringComparer.Ordinal)
            .Select(g => g.First())
            .ToList();

        if (selectedItems.Count == 0)
        {
            SetStatus("Select one or more duplicate tracks to move to the Recycle Bin.", "Warn");
            return;
        }

        bool removesWholeGroup = DuplicateGroups.Any(g => g.Items.Count > 0 && g.Items.All(i => i.IsSelected));
        string warning = removesWholeGroup
            ? $"\n\nWarning: Every copy is selected in at least one group. You may be deleting the last copy of a song."
            : string.Empty;

        var confirm = MessageBox.Show(
            $"Move {selectedItems.Count} selected duplicate file(s) to the Windows Recycle Bin and remove them from TuneTag?{warning}",
            "Confirm Duplicate Cleanup",
            MessageBoxButton.YesNo,
            removesWholeGroup ? MessageBoxImage.Warning : MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        int recycled = 0, failed = 0;
        string? lastError = null;
        var removedIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var item in selectedItems)
        {
            try
            {
                if (File.Exists(item.FilePath))
                {
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                        item.FilePath,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                }

                await _repository.DeleteTrackAsync(item.Track.Id);
                removedIds.Add(item.Track.Id);
                recycled++;
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                _logger.Warn($"Failed to recycle duplicate {item.FileName}: {ex.Message}");
                failed++;
            }
        }

        if (removedIds.Count > 0)
        {
            _allRows.RemoveAll(r => removedIds.Contains(r.Record.Id));
            if (SelectedTrack is not null && removedIds.Contains(SelectedTrack.Record.Id))
            {
                SelectedTrack = _allRows.FirstOrDefault();
            }
        }

        RefreshFilteredView();
        RefreshDuplicates();
        RefreshArtworkLists();
        RefreshDashboardStats();
        SetStatus(
            $"Moved {recycled} duplicate file(s) to Recycle Bin." +
            (failed > 0 ? $" {failed} failed: {lastError}" : string.Empty),
            failed > 0 ? "Warn" : "Success");
    }

    [RelayCommand]
    private void SelectMissingArtwork()
    {
        foreach (var row in MissingArtworkTracks) row.IsArtworkSelected = true;
        UpdateArtworkSelectionCounters();
        SetStatus($"Selected {SelectedArtworkCount} track(s) missing artwork.", "Info");
    }

    [RelayCommand]
    private void SelectEmbeddedArtwork()
    {
        foreach (var row in EmbeddedArtworkTracks) row.IsArtworkSelected = true;
        UpdateArtworkSelectionCounters();
        SetStatus($"Selected {SelectedArtworkCount} track(s) with embedded artwork.", "Info");
    }

    [RelayCommand]
    private void SelectAllArtwork()
    {
        foreach (var row in _allRows) row.IsArtworkSelected = true;
        UpdateArtworkSelectionCounters();
        SetStatus($"Selected {SelectedArtworkCount} track(s) for artwork actions.", "Info");
    }

    [RelayCommand]
    private void ClearArtworkSelection()
    {
        foreach (var row in _allRows) row.IsArtworkSelected = false;
        UpdateArtworkSelectionCounters();
    }

    [RelayCommand]
    private async Task FetchCoverArtSelectedAsync()
    {
        if (IsBusy) return;
        var targets = _allRows.Where(r => r.IsArtworkSelected).ToList();
        if (targets.Count == 0)
        {
            SetStatus("Check one or more tracks in Artwork first (or click Select Missing).", "Warn");
            return;
        }
        if (Settings.OfflineMode)
        {
            SetStatus("Disable Offline Mode in Settings to fetch cover art from Cover Art Archive.", "Warn");
            return;
        }

        IsBusy = true;
        ProgressPercent = 0;
        int updated = 0, skipped = 0;
        string? lastReason = null;

        try
        {
            for (int i = 0; i < targets.Count; i++)
            {
                var row = targets[i];
                ProgressPercent = ((i + 1) * 100.0) / targets.Count;
                ProgressSummary = $"Artwork {i + 1}/{targets.Count}: {row.FileName}";

                var cap = FormatSupportRegistry.GetCapability(row.Record.Format);
                if (!cap.SupportsEmbeddedArtwork)
                {
                    skipped++;
                    lastReason = $"{row.FormatLabel} does not support embedded artwork.";
                    continue;
                }

                string? releaseId = row.Record.ProposedMetadata?.MusicBrainzReleaseId ?? row.Record.OriginalMetadata.MusicBrainzReleaseId;
                if (string.IsNullOrWhiteSpace(releaseId))
                {
                    skipped++;
                    lastReason = "Track needs to be identified first for a MusicBrainz release ID.";
                    continue;
                }

                var art = await _coverArtClient.DownloadFrontCoverAsync(releaseId, Settings.ArtworkMaxDimensionPx);
                if (!art.Success || art.ImageBytes is null)
                {
                    skipped++;
                    lastReason = art.ErrorMessage ?? "Cover art not found.";
                    continue;
                }

                try
                {
                    await _backupService.ApplyMetadataWithBackupAsync(row.Record, row.Record.OriginalMetadata, art.ImageBytes, art.MimeType);
                    row.Thumbnail = DecodeBitmap(art.ImageBytes, 160);
                    row.IsArtworkSelected = false;
                    row.NotifyModelChanged();
                    updated++;
                }
                catch (Exception ex)
                {
                    skipped++;
                    lastReason = ex.Message;
                }
            }

            RebuildInspectorState(SelectedTrack);
            await RefreshBackupHistoryAsync();
            RefreshDashboardStats();
            RefreshArtworkLists();
            UpdateArtworkSelectionCounters();
            ProgressSummary = $"Artwork batch finished ({updated} embedded, {skipped} skipped).";
            SetStatus(
                $"Embedded cover art into {updated} track(s)." +
                (skipped > 0 ? $" {skipped} skipped ({lastReason})." : string.Empty),
                updated > 0 ? (skipped > 0 ? "Warn" : "Success") : "Warn");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task EmbedLocalArtworkSelectedAsync()
    {
        if (IsBusy) return;
        var targets = _allRows.Where(r => r.IsArtworkSelected).ToList();
        if (targets.Count == 0)
        {
            SetStatus("Check one or more tracks in Artwork first.", "Warn");
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = $"Choose Cover Image for {targets.Count} Track(s)",
            Filter = "Images|*.jpg;*.jpeg;*.png;*.webp|All Files|*.*"
        };
        if (dialog.ShowDialog() != true) return;

        IsBusy = true;
        ProgressPercent = 0;
        int updated = 0, skipped = 0;
        string? lastReason = null;

        try
        {
            byte[] bytes = await File.ReadAllBytesAsync(dialog.FileName);
            string ext = Path.GetExtension(dialog.FileName).ToLowerInvariant();
            string mime = ext switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "image/jpeg"
            };
            var decoded = DecodeBitmap(bytes, 160);

            for (int i = 0; i < targets.Count; i++)
            {
                var row = targets[i];
                ProgressPercent = ((i + 1) * 100.0) / targets.Count;
                ProgressSummary = $"Embedding art {i + 1}/{targets.Count}: {row.FileName}";

                var cap = FormatSupportRegistry.GetCapability(row.Record.Format);
                if (!cap.SupportsEmbeddedArtwork)
                {
                    skipped++;
                    lastReason = $"{row.FormatLabel} does not support embedded artwork.";
                    continue;
                }

                try
                {
                    await _backupService.ApplyMetadataWithBackupAsync(row.Record, row.Record.OriginalMetadata, bytes, mime);
                    row.Thumbnail = decoded;
                    row.IsArtworkSelected = false;
                    row.NotifyModelChanged();
                    updated++;
                }
                catch (Exception ex)
                {
                    skipped++;
                    lastReason = ex.Message;
                }
            }

            RebuildInspectorState(SelectedTrack);
            await RefreshBackupHistoryAsync();
            RefreshDashboardStats();
            RefreshArtworkLists();
            UpdateArtworkSelectionCounters();
            ProgressSummary = $"Embedded cover art into {updated} track(s).";
            SetStatus(
                $"Embedded local cover art into {updated} track(s)." +
                (skipped > 0 ? $" {skipped} skipped ({lastReason})." : string.Empty),
                updated > 0 ? (skipped > 0 ? "Warn" : "Success") : "Warn");
        }
        catch (Exception ex)
        {
            SetStatus($"Failed to read cover image: {ex.Message}", "Error");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void UpdateDuplicateSelectionCounters()
    {
        SelectedDuplicatesCount = DuplicateGroups
            .SelectMany(g => g.Items)
            .Where(i => i.IsSelected)
            .Select(i => i.Track.Id)
            .Distinct()
            .Count();
        HasSelectedDuplicates = SelectedDuplicatesCount > 0;
        RecycleDuplicatesButtonLabel = SelectedDuplicatesCount > 0
            ? $"Move to Recycle Bin ({SelectedDuplicatesCount})"
            : "Move to Recycle Bin";
        RemoveDuplicatesButtonLabel = SelectedDuplicatesCount > 0
            ? $"Remove from Library ({SelectedDuplicatesCount})"
            : "Remove from Library";
    }

    private void UpdateArtworkSelectionCounters()
    {
        SelectedArtworkCount = _allRows.Count(r => r.IsArtworkSelected);
        HasSelectedArtwork = SelectedArtworkCount > 0;
        FetchArtworkBatchLabel = SelectedArtworkCount > 0
            ? $"Fetch Cover Art ({SelectedArtworkCount})"
            : "Fetch Cover Art";
        EmbedArtworkBatchLabel = SelectedArtworkCount > 0
            ? $"Apply Local Image ({SelectedArtworkCount})"
            : "Apply Local Image";
    }

    private void RefreshDuplicates()
    {
        DuplicateGroups.Clear();
        foreach (var g in _organizer.DetectDuplicates(_allRows.Select(r => r.Record)))
        {
            var groupVm = new DuplicateGroupViewModel(g);
            foreach (var item in groupVm.Items)
            {
                item.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(DuplicateTrackItemViewModel.IsSelected))
                    {
                        UpdateDuplicateSelectionCounters();
                    }
                };
            }
            DuplicateGroups.Add(groupVm);
        }
        DuplicateGroupsCount = DuplicateGroups.Count;
        UpdateDuplicateSelectionCounters();
    }

    private void RefreshArtworkLists()
    {
        MissingArtworkTracks.Clear();
        EmbeddedArtworkTracks.Clear();
        foreach (var row in _allRows)
        {
            if (row.Record.OriginalMetadata.HasArtwork)
            {
                EmbeddedArtworkTracks.Add(row);
            }
            else
            {
                MissingArtworkTracks.Add(row);
            }
        }
        UpdateArtworkSelectionCounters();
    }

    private async Task RefreshBackupHistoryAsync()
    {
        BackupHistory.Clear();
        foreach (var rec in await _repository.GetBackupHistoryAsync())
        {
            BackupHistory.Add(rec);
        }
        BackupHistoryCount = BackupHistory.Count;
    }

    private void RefreshDashboardStats()
    {
        TotalTracksCount = _allRows.Count;
        IdentifiedTracksCount = _allRows.Count(r => r.Record.Confidence.Level != ConfidenceLevel.Unidentified);
        VeryHighConfidenceCount = _allRows.Count(r => r.Record.Confidence.Level == ConfidenceLevel.VeryHigh);
        MediumLowConfidenceCount = _allRows.Count(r => r.Record.Confidence.Level is ConfidenceLevel.Medium or ConfidenceLevel.Low);
        UnidentifiedCount = _allRows.Count(r => r.Record.Confidence.Level == ConfidenceLevel.Unidentified);
        NeedsReviewCount = _allRows.Count(r => MismatchDetector.MatchesFilter(r.Record, LibraryFilterKind.NeedsReview));
        MetadataProblemsCount = _allRows.Count(r => r.Record.Mismatch.HasFilenameMismatch || r.Record.Mismatch.HasMetadataMismatch);
        MissingArtworkCount = _allRows.Count(r => !r.Record.OriginalMetadata.HasArtwork);
        UpdateSelectionCounters();
    }
}
