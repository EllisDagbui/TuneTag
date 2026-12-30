using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using TuneTag.Core.Interfaces;
using TuneTag.Core.Models;
using TuneTag.Core.Services;
using TuneTag.Infrastructure.Persistence;
using TuneTag.Infrastructure.Services;

namespace TuneTag.App.ViewModels;

public sealed partial class TrackRowViewModel : ObservableObject
{
    public TrackRecord Record { get; }

    [ObservableProperty] private bool _isSelected;

    public TrackRowViewModel(TrackRecord record) => Record = record;

    public string FileName => Record.FileName;
    public string FormatLabel => Record.Format.ToString().ToUpperInvariant();
    public string DurationFormatted => TimeSpan.FromSeconds(Record.DurationSeconds).ToString(@"mm\:ss");
    public string FileSizeFormatted => $"{Record.FileSizeBytes / (1024.0 * 1024.0):F2} MB";
    public string DisplayTitle => string.IsNullOrWhiteSpace(Record.ProposedMetadata?.Title) ? Record.OriginalMetadata.Title : Record.ProposedMetadata.Title;
    public string DisplayArtist => string.IsNullOrWhiteSpace(Record.ProposedMetadata?.Artist) ? Record.OriginalMetadata.Artist : Record.ProposedMetadata.Artist;
    public string DisplayAlbum => string.IsNullOrWhiteSpace(Record.ProposedMetadata?.Album) ? Record.OriginalMetadata.Album : Record.ProposedMetadata.Album;
    public string ConfidenceDisplay => Record.Confidence.Level == ConfidenceLevel.Unidentified
        ? "Unidentified"
        : $"{Record.Confidence.OverallPercentage}% · {Record.Confidence.Level}";
    public string ConfidenceTooltip => $"{Record.Confidence.Explanation}\n\n" +
        $"Fingerprint Confidence: {Record.Confidence.FingerprintConfidenceScore}%\n" +
        $"Metadata Completeness: {Record.Confidence.MetadataCompletenessScore}%\n" +
        $"Existing Tag Agreement: {Record.Confidence.ExistingTagAgreementScore}%";
    public string MatchStatusDisplay => Record.Mismatch.FilenameStatus;
    public string EditStatusDisplay => Record.Status.ToString();
    public string ArtworkStatusDisplay => Record.OriginalMetadata.HasArtwork ? "Embedded" : "Missing";

    public void NotifyModelChanged()
    {
        OnPropertyChanged(string.Empty);
    }
}

public sealed partial class MainViewModel : ObservableObject
{
    private readonly ISettingsStore _settingsStore;
    private readonly ILibraryRepository _repository;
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
    [ObservableProperty] private string _statusBannerMessage = string.Empty;

    // Dashboard metrics
    [ObservableProperty] private int _totalTracksCount;
    [ObservableProperty] private int _identifiedTracksCount;
    [ObservableProperty] private int _veryHighConfidenceCount;
    [ObservableProperty] private int _mediumLowConfidenceCount;
    [ObservableProperty] private int _unidentifiedCount;
    [ObservableProperty] private int _metadataProblemsCount;
    [ObservableProperty] private int _missingArtworkCount;

    // Settings
    public AppSettings Settings { get; }
    public IReadOnlyCollection<FormatCapability> SupportedFormats => FormatSupportRegistry.All;
    public ObservableCollection<TrackRowViewModel> FilteredTracks { get; } = [];
    public ObservableCollection<DuplicateGroup> DuplicateGroups { get; } = [];
    public ObservableCollection<ChangeBackupRecord> BackupHistory { get; } = [];
    public ObservableCollection<RenamePreviewItem> RenamePreviews { get; } = [];

    public MainViewModel(
        ISettingsStore settingsStore,
        AppSettings settings,
        ILibraryRepository repository,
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
        _scanner = scanner;
        _pipeline = pipeline;
        _backupService = backupService;
        _coverArtClient = coverArtClient;
        _organizer = organizer;
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        var tracks = await _repository.GetAllTracksAsync();
        _allRows.Clear();
        _allRows.AddRange(tracks.Select(t => new TrackRowViewModel(t)));
        await RefreshBackupHistoryAsync();
        RefreshFilteredView();
        RefreshDashboardStats();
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
                await Task.Delay(180, token);
                Application.Current.Dispatcher.Invoke(RefreshFilteredView);
            }
            catch (TaskCanceledException)
            {
                // Debounced
            }
        }, token);
    }

    partial void OnSelectedFilterChanged(LibraryFilterKind value) => RefreshFilteredView();

    [RelayCommand]
    private void Navigate(string section)
    {
        ActiveSection = section;
        if (section == "NeedsReview") SelectedFilter = LibraryFilterKind.NeedsReview;
        else if (section == "MusicLibrary" && SelectedFilter == LibraryFilterKind.NeedsReview) SelectedFilter = LibraryFilterKind.All;
        else if (section == "Duplicates") RefreshDuplicates();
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
            });

            var scanned = await _scanner.ScanPathsAsync(
                paths, recursive, _pauseSource, progress, _activeOperationCts.Token);

            var existingByPath = _allRows.ToDictionary(r => r.Record.FilePath, StringComparer.OrdinalIgnoreCase);
            foreach (var track in scanned)
            {
                if (!existingByPath.ContainsKey(track.FilePath))
                {
                    _allRows.Add(new TrackRowViewModel(track));
                }
            }

            RefreshFilteredView();
            RefreshDashboardStats();
            ProgressSummary = $"Scanned {scanned.Count} music file(s).";
        }
        catch (OperationCanceledException)
        {
            ProgressSummary = "Scan cancelled.";
        }
        catch (Exception ex)
        {
            _logger.Error("Library scan failed", ex);
            StatusBannerMessage = $"Scan error: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
            IsPaused = false;
            _activeOperationCts?.Dispose();
            _activeOperationCts = null;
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
            StatusBannerMessage = "Select one or more songs to identify.";
            return;
        }

        if (Settings.OfflineMode)
        {
            StatusBannerMessage = "Offline mode is enabled. Previously cached fingerprints will be used; online AcoustID lookups require an internet connection.";
        }

        IsBusy = true;
        IsPaused = false;
        _activeOperationCts = new CancellationTokenSource();
        _pauseSource = new PauseTokenSource();

        try
        {
            var progress = new Progress<BatchProgressReport>(report =>
            {
                ProgressPercent = report.Total > 0 ? (report.Completed * 100.0 / report.Total) : 0;
                ProgressSummary = $"{report.StageMessage} ({report.Completed}/{report.Total}) — {report.CurrentFile}";
            });

            await _pipeline.ProcessBatchAsync(
                targets, Settings, _pauseSource, progress, _activeOperationCts.Token);

            foreach (var row in _allRows) row.NotifyModelChanged();
            RefreshFilteredView();
            RefreshDashboardStats();
            ProgressSummary = $"Identification finished for {targets.Count} track(s).";
        }
        catch (OperationCanceledException)
        {
            ProgressSummary = "Identification cancelled. Completed progress was saved to SQLite.";
        }
        catch (Exception ex)
        {
            _logger.Error("Batch identification error", ex);
            StatusBannerMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
            IsPaused = false;
            _activeOperationCts?.Dispose();
            _activeOperationCts = null;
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
        }
        else
        {
            _pauseSource.Pause();
            IsPaused = true;
        }
    }

    [RelayCommand]
    private void CancelActiveOperation()
    {
        _activeOperationCts?.Cancel();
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

        int applied = 0, skipped = 0;
        foreach (var row in targets)
        {
            try
            {
                byte[]? artBytes = null;
                string? artMime = null;
                if (!string.IsNullOrWhiteSpace(row.Record.ProposedMetadata?.MusicBrainzReleaseId) &&
                    !Settings.OfflineMode &&
                    row.Record.Confidence.Level is ConfidenceLevel.VeryHigh or ConfidenceLevel.High)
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
                row.NotifyModelChanged();
                applied++;
            }
            catch (Exception ex)
            {
                _logger.Warn($"Skipped applying tags to {row.FileName}: {ex.Message}");
                skipped++;
            }
        }

        await RefreshBackupHistoryAsync();
        RefreshDashboardStats();
        StatusBannerMessage = $"Applied metadata with backups to {applied} track(s)." +
                              (skipped > 0 ? $" {skipped} track(s) preserved unchanged due to format or file errors." : string.Empty);
    }

    [RelayCommand]
    private async Task UndoBackupAsync(ChangeBackupRecord? backup)
    {
        if (backup is null) return;
        var res = await _backupService.UndoBackupAsync(backup);
        StatusBannerMessage = res.Success
            ? $"Restored original state for {Path.GetFileName(backup.OriginalFilePath)}."
            : res.WarningOrError ?? "Restore failed.";
        await RefreshBackupHistoryAsync();
        await InitializeAsync();
    }

    [RelayCommand]
    private void PreviewRename()
    {
        var targets = _allRows.Where(r => r.IsSelected).Select(r => r.Record).ToList();
        if (targets.Count == 0) targets = _allRows.Select(r => r.Record).ToList();

        RenamePreviews.Clear();
        foreach (var item in _organizer.BuildRenamePreview(
            targets,
            Settings.FileNameTemplate,
            organizeIntoFolders: false))
        {
            RenamePreviews.Add(item);
        }
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        await _settingsStore.SaveAsync(Settings);
        StatusBannerMessage = "Settings saved locally.";
    }

    [RelayCommand]
    private async Task ClearCacheAsync()
    {
        await _repository.ClearCacheAsync();
        StatusBannerMessage = "Local fingerprint metadata cache cleared.";
    }

    public void SelectAlternativeCandidate(int candidateIndex)
    {
        if (SelectedTrack is null) return;
        _pipeline.ApplyCandidateSelection(
            SelectedTrack.Record,
            SelectedTrack.Record.Candidates,
            candidateIndex,
            Settings.Thresholds);
        SelectedTrack.NotifyModelChanged();
        RefreshDashboardStats();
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
    }

    private void RefreshDuplicates()
    {
        DuplicateGroups.Clear();
        foreach (var g in _organizer.DetectDuplicates(_allRows.Select(r => r.Record)))
        {
            DuplicateGroups.Add(g);
        }
    }

    private async Task RefreshBackupHistoryAsync()
    {
        BackupHistory.Clear();
        foreach (var rec in await _repository.GetBackupHistoryAsync())
        {
            BackupHistory.Add(rec);
        }
    }

    private void RefreshDashboardStats()
    {
        TotalTracksCount = _allRows.Count;
        IdentifiedTracksCount = _allRows.Count(r => r.Record.Confidence.Level != ConfidenceLevel.Unidentified);
        VeryHighConfidenceCount = _allRows.Count(r => r.Record.Confidence.Level == ConfidenceLevel.VeryHigh);
        MediumLowConfidenceCount = _allRows.Count(r => r.Record.Confidence.Level is ConfidenceLevel.Medium or ConfidenceLevel.Low);
        UnidentifiedCount = _allRows.Count(r => r.Record.Confidence.Level == ConfidenceLevel.Unidentified);
        MetadataProblemsCount = _allRows.Count(r => r.Record.Mismatch.HasFilenameMismatch || r.Record.Mismatch.HasMetadataMismatch);
        MissingArtworkCount = _allRows.Count(r => !r.Record.OriginalMetadata.HasArtwork);
    }
}
