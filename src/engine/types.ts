export type AudioFormat =
  | 'MP3'
  | 'FLAC'
  | 'WAV'
  | 'M4A'
  | 'AAC'
  | 'OGG'
  | 'WMA'
  | 'OPUS'
  | 'UNKNOWN';

export type WriteSupportLevel = 'Full' | 'Limited' | 'ReadOnly';

export interface FormatCapability {
  format: AudioFormat;
  extension: string;
  tagStandard: string;
  canReadMetadata: boolean;
  writeSupport: WriteSupportLevel;
  supportsEmbeddedArtwork: boolean;
  notes: string;
}

export type ConfidenceLevel =
  | 'VeryHigh'
  | 'High'
  | 'Medium'
  | 'Low'
  | 'Unidentified';

export type MismatchFlag =
  | 'GenericFilename'
  | 'FilenameDifferentArtist'
  | 'FilenameDifferentTitle'
  | 'MetadataArtistConflict'
  | 'MetadataTitleConflict'
  | 'MetadataAlbumConflict'
  | 'MultipleCompetingRecordings'
  | 'PossibleLiveVsStudio'
  | 'PossibleRemixOrAlternate'
  | 'PossibleCleanVsExplicit';

export type TrackEditStatus =
  | 'Scanned'
  | 'Identifying'
  | 'ReadyForReview'
  | 'Applied'
  | 'Skipped'
  | 'Error';

export type LibraryFilterKind =
  | 'All'
  | 'MatchingInformation'
  | 'FilenameMismatch'
  | 'MetadataMismatch'
  | 'GenericFilename'
  | 'MultipleMatches'
  | 'NeedsReview'
  | 'Unidentified'
  | 'MissingArtwork'
  | 'MissingMetadata';

export interface AudioMetadataSnapshot {
  title: string;
  artist: string;
  album: string;
  albumArtist: string;
  year: number | null;
  genre: string;
  trackNumber: number | null;
  discNumber: number | null;
  hasArtwork: boolean;
  artworkUrl?: string | null;
  musicBrainzRecordingId?: string | null;
  musicBrainzReleaseId?: string | null;
}

export interface IdentificationCandidate {
  recordingId: string;
  releaseId: string | null;
  title: string;
  artist: string;
  album: string;
  albumArtist: string;
  year: number | null;
  genre: string;
  trackNumber: number | null;
  discNumber: number | null;
  durationSeconds: number | null;
  acoustIdScore: number;
  supportingFingerprintMatches: number;
  disambiguation?: string;
  releaseCountry?: string;
  artworkUrl?: string | null;
}

export interface ConfidenceAssessment {
  overallPercentage: number;
  level: ConfidenceLevel;
  fingerprintConfidenceScore: number;
  metadataCompletenessScore: number;
  existingTagAgreementScore: number;
  requiresUserReview: boolean;
  summaryLabel: string;
  explanation: string;
  evidenceFactors: string[];
}

export interface MismatchAnalysis {
  flags: MismatchFlag[];
  filenameStatus: string;
  metadataStatus: string;
  primaryNotice: string;
  details: string[];
  hasFilenameMismatch: boolean;
  hasMetadataMismatch: boolean;
  isGenericFilename: boolean;
  hasVersionWarning: boolean;
}

export interface TrackRecord {
  id: string;
  filePath: string;
  fileName: string;
  format: AudioFormat;
  fileSizeBytes: number;
  durationSeconds: number;
  bitrateKbps: number;
  sampleRateHz: number;
  fingerprintHash: string | null;
  cachedInSqlite: boolean;
  originalMetadata: AudioMetadataSnapshot;
  proposedMetadata: AudioMetadataSnapshot | null;
  candidates: IdentificationCandidate[];
  selectedCandidateIndex: number;
  confidence: ConfidenceAssessment;
  mismatch: MismatchAnalysis;
  status: TrackEditStatus;
  lastError: string | null;
  markedDuplicateRemoval?: boolean;
}

export interface ConfidenceThresholds {
  veryHighMinimum: number;
  highMinimum: number;
  mediumMinimum: number;
}

export interface AppSettings {
  acoustIdApiKey: string;
  fpcalcPath: string;
  offlineMode: boolean;
  thresholds: ConfidenceThresholds;
  libraryFolders: string[];
  fileNameTemplate: string;
  folderStructureTemplate: string;
  createBackupBeforeWrite: boolean;
  embedArtworkOnlyHighConfidence: boolean;
  artworkMaxDimensionPx: number;
  theme: 'dark' | 'light';
  databasePath: string;
}

export interface ChangeBackupRecord {
  backupId: string;
  trackId: string;
  timestampIso: string;
  operationType: 'Metadata Update' | 'Tag & Artwork Update' | 'File Rename / Organise' | 'Artwork Update';
  originalFilePath: string;
  newFilePath: string;
  originalMetadata: AudioMetadataSnapshot;
  appliedMetadata: AudioMetadataSnapshot;
  isRestored: boolean;
}

export interface DuplicateGroup {
  groupKey: string;
  matchReason: string;
  tracks: TrackRecord[];
}

export interface RenamePreviewItem {
  trackId: string;
  originalPath: string;
  proposedPath: string;
  hasConflict: boolean;
  warning: string | null;
}
