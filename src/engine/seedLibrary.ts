import { evaluateConfidence } from './confidence';
import { formatFromFilename } from './formats';
import { analyzeMismatch } from './mismatch';
import type {
  AppSettings,
  ChangeBackupRecord,
  IdentificationCandidate,
  TrackRecord,
} from './types';

export const ALBUM_ART = {
  divide: '/src/assets/images/album_divide_acoustic_1798639299707.jpg',
  midnight: '/src/assets/images/album_midnight_synth_1798639300762.jpg',
  jazz: '/src/assets/images/album_velvet_jazz_1798639301563.jpg',
  nordic: '/src/assets/images/album_northern_strings_1798639303835.jpg',
  rock: '/src/assets/images/album_analog_rock_1798639302840.jpg',
  soul: '/src/assets/images/album_solar_soul_1798639303367.jpg',
} as const;

export const DEFAULT_SETTINGS: AppSettings = {
  acoustIdApiKey: '',
  fpcalcPath: 'C:\\Program Files\\TuneTag\\fpcalc.exe',
  offlineMode: false,
  thresholds: {
    veryHighMinimum: 95,
    highMinimum: 85,
    mediumMinimum: 65,
  },
  libraryFolders: ['C:\\Users\\Ellis\\Music\\Library', 'D:\\Audio\\Archive'],
  fileNameTemplate: '{Artist} - {Title}',
  folderStructureTemplate: '{Artist}/{Album}/{Track:00} - {Title}',
  createBackupBeforeWrite: true,
  embedArtworkOnlyHighConfidence: true,
  artworkMaxDimensionPx: 500,
  theme: 'dark',
  databasePath: '%LocalAppData%\\TuneTag\\tunetag.db',
};

function hydrateTrack(
  partial: Omit<
    TrackRecord,
    'format' | 'proposedMetadata' | 'confidence' | 'mismatch'
  >,
): TrackRecord {
  const format = formatFromFilename(partial.fileName);
  const chosen: IdentificationCandidate | null =
    partial.candidates.length > 0 && partial.selectedCandidateIndex >= 0
      ? partial.candidates[partial.selectedCandidateIndex] ?? null
      : null;

  const proposedMetadata = chosen
    ? {
        title: chosen.title,
        artist: chosen.artist,
        album: chosen.album,
        albumArtist: chosen.albumArtist || chosen.artist,
        year: chosen.year,
        genre: chosen.genre,
        trackNumber: chosen.trackNumber,
        discNumber: chosen.discNumber,
        hasArtwork: Boolean(chosen.artworkUrl),
        artworkUrl: chosen.artworkUrl ?? null,
        musicBrainzRecordingId: chosen.recordingId,
        musicBrainzReleaseId: chosen.releaseId,
      }
    : null;

  const confidence = evaluateConfidence(
    { durationSeconds: partial.durationSeconds, originalMetadata: partial.originalMetadata },
    partial.candidates,
    chosen,
  );
  const mismatch = analyzeMismatch(
    { fileName: partial.fileName, originalMetadata: partial.originalMetadata },
    chosen,
    partial.candidates,
  );

  return {
    ...partial,
    format,
    proposedMetadata,
    confidence,
    mismatch,
  };
}

export function createSeedLibrary(): TrackRecord[] {
  return [
    // 1. Canonical user-prompt case: Audio 1.mp3 with empty/Unknown metadata -> Perfect by Ed Sheeran
    hydrateTrack({
      id: 'trk-001',
      filePath: 'C:\\Users\\Ellis\\Music\\Unsorted\\Audio 1.mp3',
      fileName: 'Audio 1.mp3',
      fileSizeBytes: 6_428_110,
      durationSeconds: 263,
      bitrateKbps: 320,
      sampleRateHz: 44100,
      fingerprintHash: 'FP-A94D281E0F31C72B',
      cachedInSqlite: true,
      originalMetadata: {
        title: 'Unknown',
        artist: 'Unknown',
        album: '',
        albumArtist: '',
        year: null,
        genre: '',
        trackNumber: null,
        discNumber: null,
        hasArtwork: false,
      },
      candidates: [
        {
          recordingId: '3f1c7a58-82b1-4b4e-951e-1d09405966a1',
          releaseId: 'c4598be0-9b34-4a57-b3a8-7d660c534789',
          title: 'Perfect',
          artist: 'Ed Sheeran',
          album: 'Divide',
          albumArtist: 'Ed Sheeran',
          year: 2017,
          genre: 'Pop',
          trackNumber: 5,
          discNumber: 1,
          durationSeconds: 263,
          acoustIdScore: 0.992,
          supportingFingerprintMatches: 18,
          releaseCountry: 'GB',
          artworkUrl: ALBUM_ART.divide,
        },
      ],
      selectedCandidateIndex: 0,
      status: 'ReadyForReview',
      lastError: null,
    }),

    // 2. Clean matching lossless FLAC (Very High)
    hydrateTrack({
      id: 'trk-002',
      filePath: 'C:\\Users\\Ellis\\Music\\Library\\Ed Sheeran\\Divide\\02 - Castle on the Hill.flac',
      fileName: '02 - Castle on the Hill.flac',
      fileSizeBytes: 31_420_900,
      durationSeconds: 261,
      bitrateKbps: 962,
      sampleRateHz: 44100,
      fingerprintHash: 'FP-77B14E09C2A8D114',
      cachedInSqlite: true,
      originalMetadata: {
        title: 'Castle on the Hill',
        artist: 'Ed Sheeran',
        album: 'Divide',
        albumArtist: 'Ed Sheeran',
        year: 2017,
        genre: 'Pop Rock',
        trackNumber: 2,
        discNumber: 1,
        hasArtwork: true,
        artworkUrl: ALBUM_ART.divide,
      },
      candidates: [
        {
          recordingId: 'a2d670f1-3e21-4f87-9f2a-43c1928311b0',
          releaseId: 'c4598be0-9b34-4a57-b3a8-7d660c534789',
          title: 'Castle on the Hill',
          artist: 'Ed Sheeran',
          album: 'Divide',
          albumArtist: 'Ed Sheeran',
          year: 2017,
          genre: 'Pop Rock',
          trackNumber: 2,
          discNumber: 1,
          durationSeconds: 261,
          acoustIdScore: 0.994,
          supportingFingerprintMatches: 22,
          releaseCountry: 'GB',
          artworkUrl: ALBUM_ART.divide,
        },
      ],
      selectedCandidateIndex: 0,
      status: 'Applied',
      lastError: null,
    }),

    // 3. Filename artist & song mismatch + Metadata conflict
    hydrateTrack({
      id: 'trk-003',
      filePath: 'C:\\Users\\Ellis\\Music\\Unsorted\\Coldplay - Yellow.mp3',
      fileName: 'Coldplay - Yellow.mp3',
      fileSizeBytes: 5_812_400,
      durationSeconds: 242,
      bitrateKbps: 256,
      sampleRateHz: 44100,
      fingerprintHash: 'FP-52E91C4A710B883D',
      cachedInSqlite: true,
      originalMetadata: {
        title: 'Yellow',
        artist: 'Coldplay',
        album: 'Parachutes',
        albumArtist: 'Coldplay',
        year: 2000,
        genre: 'Alternative',
        trackNumber: 5,
        discNumber: 1,
        hasArtwork: false,
      },
      candidates: [
        {
          recordingId: '7b99210c-8d1e-441b-a132-89c6a43e1120',
          releaseId: 'f91a20e8-3c88-4c11-94da-9a21f42c0e31',
          title: 'Midnight Harbour',
          artist: 'Kiasmos',
          album: 'Blurred Horizons',
          albumArtist: 'Kiasmos',
          year: 2019,
          genre: 'Electronic',
          trackNumber: 3,
          discNumber: 1,
          durationSeconds: 243,
          acoustIdScore: 0.955,
          supportingFingerprintMatches: 11,
          releaseCountry: 'IS',
          artworkUrl: ALBUM_ART.midnight,
        },
      ],
      selectedCandidateIndex: 0,
      status: 'ReadyForReview',
      lastError: null,
    }),

    // 4. Multiple competing recordings (Studio vs Live + Cover) -> Needs Review
    hydrateTrack({
      id: 'trk-004',
      filePath: 'C:\\Users\\Ellis\\Music\\Library\\Velvet Quartet\\Blue Note Sessions.flac',
      fileName: 'Blue Note Sessions.flac',
      fileSizeBytes: 28_910_040,
      durationSeconds: 318,
      bitrateKbps: 912,
      sampleRateHz: 48000,
      fingerprintHash: 'FP-91CC3E2B14F7A200',
      cachedInSqlite: true,
      originalMetadata: {
        title: 'Midnight Brass',
        artist: 'Velvet Quartet',
        album: 'After Hours',
        albumArtist: 'Velvet Quartet',
        year: 2018,
        genre: 'Jazz',
        trackNumber: 4,
        discNumber: 1,
        hasArtwork: true,
        artworkUrl: ALBUM_ART.jazz,
      },
      candidates: [
        {
          recordingId: 'e14b92c0-7a10-4b23-8d40-90a214b8e701',
          releaseId: '882a10f4-119b-41ef-a299-11bc09e7724a',
          title: 'Midnight Brass (Live at Ronnie Scott’s)',
          artist: 'Velvet Quartet',
          album: 'Live in Soho',
          albumArtist: 'Velvet Quartet',
          year: 2021,
          genre: 'Jazz',
          trackNumber: 1,
          discNumber: 1,
          durationSeconds: 320,
          acoustIdScore: 0.924,
          supportingFingerprintMatches: 6,
          disambiguation: 'live recording',
          releaseCountry: 'GB',
          artworkUrl: ALBUM_ART.jazz,
        },
        {
          recordingId: 'e14b92c0-7a10-4b23-8d40-90a214b8e702',
          releaseId: '882a10f4-119b-41ef-a299-11bc09e7724b',
          title: 'Midnight Brass',
          artist: 'Velvet Quartet',
          album: 'After Hours',
          albumArtist: 'Velvet Quartet',
          year: 2018,
          genre: 'Jazz',
          trackNumber: 4,
          discNumber: 1,
          durationSeconds: 318,
          acoustIdScore: 0.902,
          supportingFingerprintMatches: 9,
          disambiguation: 'studio album version',
          releaseCountry: 'US',
          artworkUrl: ALBUM_ART.jazz,
        },
        {
          recordingId: 'e14b92c0-7a10-4b23-8d40-90a214b8e703',
          releaseId: '882a10f4-119b-41ef-a299-11bc09e7724c',
          title: 'Midnight Brass (Acoustic Remix)',
          artist: 'Velvet Quartet feat. Miles Vance',
          album: 'After Hours Reworked',
          albumArtist: 'Velvet Quartet',
          year: 2022,
          genre: 'Nu-Jazz',
          trackNumber: 7,
          discNumber: 1,
          durationSeconds: 309,
          acoustIdScore: 0.871,
          supportingFingerprintMatches: 3,
          disambiguation: 'remix',
          releaseCountry: 'DE',
          artworkUrl: ALBUM_ART.jazz,
        },
      ],
      selectedCandidateIndex: 0,
      status: 'ReadyForReview',
      lastError: null,
    }),

    // 5. WAV file with Limited write support & Generic filename (Track 01.wav)
    hydrateTrack({
      id: 'trk-005',
      filePath: 'D:\\Audio\\Archive\\Masters\\Track 01.wav',
      fileName: 'Track 01.wav',
      fileSizeBytes: 44_120_880,
      durationSeconds: 249,
      bitrateKbps: 1411,
      sampleRateHz: 44100,
      fingerprintHash: 'FP-33F9B82C0E11A49F',
      cachedInSqlite: true,
      originalMetadata: {
        title: '',
        artist: '',
        album: '',
        albumArtist: '',
        year: null,
        genre: '',
        trackNumber: null,
        discNumber: null,
        hasArtwork: false,
      },
      candidates: [
        {
          recordingId: '490a3b2e-c722-4f90-a9b0-7761c34822ef',
          releaseId: '2c11d9e0-49f1-4661-bc02-01c78e4110ad',
          title: 'Basalt Tide',
          artist: 'Ólafur Arnalds',
          album: 'Northern Strings',
          albumArtist: 'Ólafur Arnalds',
          year: 2020,
          genre: 'Modern Classical',
          trackNumber: 1,
          discNumber: 1,
          durationSeconds: 249,
          acoustIdScore: 0.968,
          supportingFingerprintMatches: 8,
          releaseCountry: 'IS',
          artworkUrl: ALBUM_ART.nordic,
        },
      ],
      selectedCandidateIndex: 0,
      status: 'ReadyForReview',
      lastError: null,
    }),

    // 6. Duplicate of trk-002 (lower bitrate 128kbps MP3) + inconsistent artist casing
    hydrateTrack({
      id: 'trk-006',
      filePath: 'C:\\Users\\Ellis\\Music\\OldPhone\\ed sheeran - castle on the hill (rip).mp3',
      fileName: 'ed sheeran - castle on the hill (rip).mp3',
      fileSizeBytes: 4_190_200,
      durationSeconds: 261,
      bitrateKbps: 128,
      sampleRateHz: 44100,
      fingerprintHash: 'FP-77B14E09C2A8D114',
      cachedInSqlite: true,
      originalMetadata: {
        title: 'Castle on the Hill',
        artist: 'ed sheeran',
        album: 'divide',
        albumArtist: 'ed sheeran',
        year: 2017,
        genre: 'Pop',
        trackNumber: 2,
        discNumber: 1,
        hasArtwork: false,
      },
      candidates: [
        {
          recordingId: 'a2d670f1-3e21-4f87-9f2a-43c1928311b0',
          releaseId: 'c4598be0-9b34-4a57-b3a8-7d660c534789',
          title: 'Castle on the Hill',
          artist: 'Ed Sheeran',
          album: 'Divide',
          albumArtist: 'Ed Sheeran',
          year: 2017,
          genre: 'Pop Rock',
          trackNumber: 2,
          discNumber: 1,
          durationSeconds: 261,
          acoustIdScore: 0.981,
          supportingFingerprintMatches: 22,
          releaseCountry: 'GB',
          artworkUrl: ALBUM_ART.divide,
        },
      ],
      selectedCandidateIndex: 0,
      status: 'ReadyForReview',
      lastError: null,
    }),

    // 7. M4A with Clean vs Explicit edition discrepancy
    hydrateTrack({
      id: 'trk-007',
      filePath: 'C:\\Users\\Ellis\\Music\\Library\\Tape Deck\\06 - Oxide Signal (Clean).m4a',
      fileName: '06 - Oxide Signal (Clean).m4a',
      fileSizeBytes: 8_240_120,
      durationSeconds: 228,
      bitrateKbps: 256,
      sampleRateHz: 44100,
      fingerprintHash: 'FP-D418A29C7F510B22',
      cachedInSqlite: true,
      originalMetadata: {
        title: 'Oxide Signal (Clean)',
        artist: 'The Analog Reels',
        album: 'Magnetic Bias',
        albumArtist: 'The Analog Reels',
        year: 2023,
        genre: 'Indie Rock',
        trackNumber: 6,
        discNumber: 1,
        hasArtwork: true,
        artworkUrl: ALBUM_ART.rock,
      },
      candidates: [
        {
          recordingId: '92bc1810-4f7c-4910-b122-4a8e9102f811',
          releaseId: '50da1290-9f44-4c09-a210-112b940e719c',
          title: 'Oxide Signal (Explicit)',
          artist: 'The Analog Reels',
          album: 'Magnetic Bias',
          albumArtist: 'The Analog Reels',
          year: 2023,
          genre: 'Indie Rock',
          trackNumber: 6,
          discNumber: 1,
          durationSeconds: 228,
          acoustIdScore: 0.912,
          supportingFingerprintMatches: 5,
          disambiguation: 'explicit album release',
          releaseCountry: 'US',
          artworkUrl: ALBUM_ART.rock,
        },
        {
          recordingId: '92bc1810-4f7c-4910-b122-4a8e9102f812',
          releaseId: '50da1290-9f44-4c09-a210-112b940e719d',
          title: 'Oxide Signal (Radio Edit)',
          artist: 'The Analog Reels',
          album: 'Magnetic Bias (Clean Edition)',
          albumArtist: 'The Analog Reels',
          year: 2023,
          genre: 'Indie Rock',
          trackNumber: 6,
          discNumber: 1,
          durationSeconds: 226,
          acoustIdScore: 0.889,
          supportingFingerprintMatches: 4,
          disambiguation: 'clean radio edit',
          releaseCountry: 'US',
          artworkUrl: ALBUM_ART.rock,
        },
      ],
      selectedCandidateIndex: 0,
      status: 'ReadyForReview',
      lastError: null,
    }),

    // 8. Raw AAC file (Read-Only write support limitation demonstrated honestly)
    hydrateTrack({
      id: 'trk-008',
      filePath: 'D:\\Audio\\Archive\\Broadcast\\Solar Clay - Warm Afternoon.aac',
      fileName: 'Solar Clay - Warm Afternoon.aac',
      fileSizeBytes: 3_920_500,
      durationSeconds: 194,
      bitrateKbps: 160,
      sampleRateHz: 44100,
      fingerprintHash: 'FP-8A10E4B27D33C901',
      cachedInSqlite: true,
      originalMetadata: {
        title: 'Warm Afternoon',
        artist: 'Solar Clay',
        album: 'Terracotta',
        albumArtist: 'Solar Clay',
        year: 2022,
        genre: 'Neo-Soul',
        trackNumber: 3,
        discNumber: 1,
        hasArtwork: false,
      },
      candidates: [
        {
          recordingId: '18a9f230-31d2-4d88-b240-6c10a77122aa',
          releaseId: '77c210e4-60f2-4a21-810e-55d19b88a120',
          title: 'Warm Afternoon',
          artist: 'Solar Clay',
          album: 'Terracotta',
          albumArtist: 'Solar Clay',
          year: 2022,
          genre: 'Neo-Soul',
          trackNumber: 3,
          discNumber: 1,
          durationSeconds: 194,
          acoustIdScore: 0.975,
          supportingFingerprintMatches: 12,
          releaseCountry: 'GB',
          artworkUrl: ALBUM_ART.soul,
        },
      ],
      selectedCandidateIndex: 0,
      status: 'ReadyForReview',
      lastError: null,
    }),

    // 9. OGG Vorbis with Low confidence match (duration mismatch + weak fingerprint)
    hydrateTrack({
      id: 'trk-009',
      filePath: 'C:\\Users\\Ellis\\Music\\Library\\Indie\\Rehearsal_Clip.ogg',
      fileName: 'Rehearsal_Clip.ogg',
      fileSizeBytes: 4_850_300,
      durationSeconds: 295,
      bitrateKbps: 192,
      sampleRateHz: 44100,
      fingerprintHash: 'FP-0C92F11D42A1B667',
      cachedInSqlite: true,
      originalMetadata: {
        title: 'Rehearsal Clip',
        artist: 'The Analog Reels',
        album: '',
        albumArtist: '',
        year: null,
        genre: '',
        trackNumber: null,
        discNumber: null,
        hasArtwork: false,
      },
      candidates: [
        {
          recordingId: '61d22a00-8812-4099-9a01-cc210f442108',
          releaseId: '50da1290-9f44-4c09-a210-112b940e719c',
          title: 'Tape Drift (Demo)',
          artist: 'The Analog Reels',
          album: 'Magnetic Bias',
          albumArtist: 'The Analog Reels',
          year: 2023,
          genre: 'Indie Rock',
          trackNumber: 9,
          discNumber: 1,
          durationSeconds: 258,
          acoustIdScore: 0.69,
          supportingFingerprintMatches: 1,
          disambiguation: 'demo',
          releaseCountry: 'US',
          artworkUrl: ALBUM_ART.rock,
        },
      ],
      selectedCandidateIndex: 0,
      status: 'ReadyForReview',
      lastError: null,
    }),

    // 10. OPUS file ready for identification (Unidentified, not cached yet)
    hydrateTrack({
      id: 'trk-010',
      filePath: 'C:\\Users\\Ellis\\Music\\Unsorted\\Recording 04.opus',
      fileName: 'Recording 04.opus',
      fileSizeBytes: 3_115_040,
      durationSeconds: 208,
      bitrateKbps: 128,
      sampleRateHz: 48000,
      fingerprintHash: null,
      cachedInSqlite: false,
      originalMetadata: {
        title: '',
        artist: '',
        album: '',
        albumArtist: '',
        year: null,
        genre: '',
        trackNumber: null,
        discNumber: null,
        hasArtwork: false,
      },
      candidates: [],
      selectedCandidateIndex: -1,
      status: 'Scanned',
      lastError: null,
    }),

    // 11. WMA file with high confidence & missing artwork
    hydrateTrack({
      id: 'trk-011',
      filePath: 'D:\\Audio\\Archive\\Legacy\\04 - Concrete Pier.wma',
      fileName: '04 - Concrete Pier.wma',
      fileSizeBytes: 5_210_900,
      durationSeconds: 274,
      bitrateKbps: 192,
      sampleRateHz: 44100,
      fingerprintHash: 'FP-66E3A01F884B2C90',
      cachedInSqlite: true,
      originalMetadata: {
        title: 'Concrete Pier',
        artist: 'Kiasmos',
        album: 'Blurred Horizons (Bonus)',
        albumArtist: 'Kiasmos',
        year: 2019,
        genre: 'Electronic',
        trackNumber: 4,
        discNumber: 1,
        hasArtwork: false,
      },
      candidates: [
        {
          recordingId: '7b99210c-8d1e-441b-a132-89c6a43e1129',
          releaseId: 'f91a20e8-3c88-4c11-94da-9a21f42c0e31',
          title: 'Concrete Pier',
          artist: 'Kiasmos',
          album: 'Blurred Horizons',
          albumArtist: 'Kiasmos',
          year: 2019,
          genre: 'Electronic',
          trackNumber: 4,
          discNumber: 1,
          durationSeconds: 274,
          acoustIdScore: 0.961,
          supportingFingerprintMatches: 9,
          releaseCountry: 'IS',
          artworkUrl: ALBUM_ART.midnight,
        },
      ],
      selectedCandidateIndex: 0,
      status: 'ReadyForReview',
      lastError: null,
    }),

    // 12. Duplicate of trk-005 (metadata + fingerprint duplicate in MP3 format)
    hydrateTrack({
      id: 'trk-012',
      filePath: 'C:\\Users\\Ellis\\Music\\Library\\Olafur Arnalds\\Basalt Tide.mp3',
      fileName: 'Basalt Tide.mp3',
      fileSizeBytes: 7_980_200,
      durationSeconds: 249,
      bitrateKbps: 256,
      sampleRateHz: 44100,
      fingerprintHash: 'FP-33F9B82C0E11A49F',
      cachedInSqlite: true,
      originalMetadata: {
        title: 'Basalt Tide',
        artist: 'Olafur Arnalds',
        album: 'Northern Strings',
        albumArtist: 'Olafur Arnalds',
        year: 2020,
        genre: 'Ambient',
        trackNumber: 1,
        discNumber: 1,
        hasArtwork: true,
        artworkUrl: ALBUM_ART.nordic,
      },
      candidates: [
        {
          recordingId: '490a3b2e-c722-4f90-a9b0-7761c34822ef',
          releaseId: '2c11d9e0-49f1-4661-bc02-01c78e4110ad',
          title: 'Basalt Tide',
          artist: 'Ólafur Arnalds',
          album: 'Northern Strings',
          albumArtist: 'Ólafur Arnalds',
          year: 2020,
          genre: 'Modern Classical',
          trackNumber: 1,
          discNumber: 1,
          durationSeconds: 249,
          acoustIdScore: 0.968,
          supportingFingerprintMatches: 8,
          releaseCountry: 'IS',
          artworkUrl: ALBUM_ART.nordic,
        },
      ],
      selectedCandidateIndex: 0,
      status: 'ReadyForReview',
      lastError: null,
    }),

    // 13. Unidentified private field recording (no reliable match)
    hydrateTrack({
      id: 'trk-013',
      filePath: 'C:\\Users\\Ellis\\Music\\Unsorted\\FieldRecording_Rain_2025.flac',
      fileName: 'FieldRecording_Rain_2025.flac',
      fileSizeBytes: 18_420_000,
      durationSeconds: 182,
      bitrateKbps: 820,
      sampleRateHz: 48000,
      fingerprintHash: 'FP-NONE-0001829A',
      cachedInSqlite: true,
      originalMetadata: {
        title: '',
        artist: '',
        album: '',
        albumArtist: '',
        year: 2025,
        genre: 'Field Recording',
        trackNumber: null,
        discNumber: null,
        hasArtwork: false,
      },
      candidates: [],
      selectedCandidateIndex: -1,
      status: 'ReadyForReview',
      lastError: 'AcoustID returned no matching recordings for this audio fingerprint.',
    }),
  ];
}

export function createInitialBackups(): ChangeBackupRecord[] {
  return [
    {
      backupId: 'bkp-seed-001',
      trackId: 'trk-002',
      timestampIso: '2026-12-30T05:18:00.000Z',
      operationType: 'Tag & Artwork Update',
      originalFilePath:
        'C:\\Users\\Ellis\\Music\\Library\\Ed Sheeran\\Divide\\02 - Castle on the Hill.flac',
      newFilePath:
        'C:\\Users\\Ellis\\Music\\Library\\Ed Sheeran\\Divide\\02 - Castle on the Hill.flac',
      originalMetadata: {
        title: 'Track 02',
        artist: 'Ed Sheeran',
        album: '',
        albumArtist: '',
        year: null,
        genre: '',
        trackNumber: 2,
        discNumber: 1,
        hasArtwork: false,
      },
      appliedMetadata: {
        title: 'Castle on the Hill',
        artist: 'Ed Sheeran',
        album: 'Divide',
        albumArtist: 'Ed Sheeran',
        year: 2017,
        genre: 'Pop Rock',
        trackNumber: 2,
        discNumber: 1,
        hasArtwork: true,
        artworkUrl: ALBUM_ART.divide,
      },
      isRestored: false,
    },
  ];
}

/**
 * Generates deterministic large-scale synthetic libraries (100 / 1,000 / 5,000 files)
 * to benchmark virtualized table performance, filtering, and duplicate detection.
 */
export function generateSyntheticLibrary(count: number): TrackRecord[] {
  const seed = createSeedLibrary();
  if (count <= seed.length) return seed.slice(0, count);

  const artists = [
    'Ed Sheeran',
    'Kiasmos',
    'Velvet Quartet',
    'Ólafur Arnalds',
    'The Analog Reels',
    'Solar Clay',
    'Nils Frahm',
    'Four Tet',
    'Bonobo',
    'Portishead',
  ];
  const albums = [
    'Divide',
    'Blurred Horizons',
    'After Hours',
    'Northern Strings',
    'Magnetic Bias',
    'Terracotta',
    'All Melody',
    'There Is Love in You',
    'Migration',
    'Dummy',
  ];
  const artPool = [
    ALBUM_ART.divide,
    ALBUM_ART.midnight,
    ALBUM_ART.jazz,
    ALBUM_ART.nordic,
    ALBUM_ART.rock,
    ALBUM_ART.soul,
  ];
  const extensions = ['.mp3', '.flac', '.m4a', '.ogg', '.opus', '.wma', '.wav', '.aac'];

  const out: TrackRecord[] = [...seed];
  for (let i = seed.length; i < count; i++) {
    const artist = artists[i % artists.length];
    const album = albums[i % albums.length];
    const ext = extensions[i % extensions.length];
    const title = `Movement ${String((i % 24) + 1).padStart(2, '0')} (${Math.floor(i / 24) + 1})`;
    const isGeneric = i % 11 === 0;
    const isMismatch = i % 17 === 0;
    const isUnidentified = i % 29 === 0;
    const fileName = isGeneric
      ? `Audio ${i}${ext}`
      : isMismatch
        ? `Wrong Artist - Misnamed Track ${i}${ext}`
        : `${String((i % 12) + 1).padStart(2, '0')} - ${title}${ext}`;

    const durationSeconds = 180 + (i % 160);
    const art = artPool[i % artPool.length];
    const fpHash = i % 60 === 0 ? `FP-SYNTH-${i - 60}` : `FP-SYNTH-${i}`;

    const candidates: IdentificationCandidate[] = isUnidentified
      ? []
      : [
          {
            recordingId: `mb-rec-synth-${i}`,
            releaseId: `mb-rel-synth-${i % 120}`,
            title,
            artist,
            album,
            albumArtist: artist,
            year: 2012 + (i % 14),
            genre: i % 2 === 0 ? 'Electronic' : 'Alternative',
            trackNumber: (i % 12) + 1,
            discNumber: 1,
            durationSeconds,
            acoustIdScore: isMismatch ? 0.91 : 0.94 + (i % 6) * 0.01,
            supportingFingerprintMatches: 2 + (i % 12),
            releaseCountry: 'GB',
            artworkUrl: art,
          },
        ];

    out.push(
      hydrateTrack({
        id: `trk-synth-${i}`,
        filePath: `C:\\Users\\Ellis\\Music\\Library\\${artist}\\${album}\\${fileName}`,
        fileName,
        fileSizeBytes: ext === '.flac' || ext === '.wav' ? 28_500_000 : 5_400_000,
        durationSeconds,
        bitrateKbps: ext === '.flac' ? 920 : ext === '.wav' ? 1411 : 320,
        sampleRateHz: 44100,
        fingerprintHash: fpHash,
        cachedInSqlite: true,
        originalMetadata: {
          title: isGeneric ? '' : title,
          artist: isGeneric ? '' : artist,
          album: isGeneric ? '' : album,
          albumArtist: isGeneric ? '' : artist,
          year: isGeneric ? null : 2012 + (i % 14),
          genre: isGeneric ? '' : 'Electronic',
          trackNumber: (i % 12) + 1,
          discNumber: 1,
          hasArtwork: i % 3 !== 0,
          artworkUrl: i % 3 !== 0 ? art : null,
        },
        candidates,
        selectedCandidateIndex: candidates.length > 0 ? 0 : -1,
        status: isUnidentified ? 'Scanned' : i % 4 === 0 ? 'Applied' : 'ReadyForReview',
        lastError: null,
      }),
    );
  }

  return out;
}
