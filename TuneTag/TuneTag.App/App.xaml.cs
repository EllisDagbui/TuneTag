using System.Net.Http;
using System.Windows;
using TuneTag.App.ViewModels;
using TuneTag.Core.Services;
using TuneTag.Infrastructure.Api;
using TuneTag.Infrastructure.Audio;
using TuneTag.Infrastructure.Metadata;
using TuneTag.Infrastructure.Persistence;
using TuneTag.Infrastructure.Services;

namespace TuneTag.App;

public partial class App : Application
{
    private readonly LocalDiagnosticLogger _logger = new();
    private HttpClient? _httpClient;
    private AcoustIdClient? _acoustIdClient;
    private MusicBrainzClient? _musicBrainzClient;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            _logger.Error("Unhandled UI exception", args.Exception);
            MessageBox.Show(
                $"An unexpected error occurred: {args.Exception.Message}\n\nDetails were written to the local diagnostic log.",
                "TuneTag",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            args.Handled = true;
        };

        var settingsStore = new JsonSettingsStore();
        var settings = await settingsStore.LoadAsync();

        var repository = new SqliteLibraryRepository(settings.DatabasePath);
        await repository.InitializeAsync();

        var tagService = new TagLibMetadataService();
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        _acoustIdClient = new AcoustIdClient(_httpClient);
        _musicBrainzClient = new MusicBrainzClient(_httpClient);
        var coverArtClient = new CoverArtArchiveClient(_httpClient);

        var confidenceEngine = new ConfidenceScoringEngine();
        var mismatchDetector = new MismatchDetector();
        var organizerEngine = new LibraryOrganizerEngine();
        var fingerprinter = new ChromaprintFingerprintService(() => settings.FpcalcExecutablePath);

        var scanner = new LibraryScannerService(tagService, repository);
        var pipeline = new IdentificationPipelineService(
            fingerprinter, _acoustIdClient, _musicBrainzClient, repository, confidenceEngine, mismatchDetector);
        var backupService = new BackupAndRestoreService(tagService, repository);

        var mainVm = new MainViewModel(
            settingsStore,
            settings,
            repository,
            tagService,
            scanner,
            pipeline,
            backupService,
            coverArtClient,
            organizerEngine,
            _logger);

        await mainVm.InitializeAsync();

        var window = new MainWindow { DataContext = mainVm };
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _acoustIdClient?.Dispose();
        _musicBrainzClient?.Dispose();
        _httpClient?.Dispose();
        base.OnExit(e);
    }
}
