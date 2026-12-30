import { isGenericPlaceholder, normalizeToken, stringSimilarity } from './confidence';
import type {
  IdentificationCandidate,
  LibraryFilterKind,
  MismatchAnalysis,
  MismatchFlag,
  TrackRecord,
} from './types';

const GENERIC_FILENAME_RE =
  /^(?:audio|track|song|recording|voice|clip|untitled|file|music|rec|sample)[\s_\-#]*\d*$|^[\d\s_\-#]+$/i;
const LEADING_TRACK_RE = /^\d{1,3}[\s._\-]+/;

const LIVE_MARKERS = ['live', 'concert', 'unplugged', 'tour'];
const REMIX_MARKERS = [
  'remix',
  'mix',
  'edit',
  'dub',
  'instrumental',
  'karaoke',
  'acoustic',
  'demo',
  'remaster',
  'vip',
];
const CLEAN_MARKERS = ['clean', 'radio edit', 'censored', 'edited'];
const EXPLICIT_MARKERS = ['explicit', 'uncensored', 'parental advisory'];

export function fileStem(fileName: string): string {
  const dot = fileName.lastIndexOf('.');
  return (dot > 0 ? fileName.slice(0, dot) : fileName).trim();
}

export function isGenericFilename(fileName: string): boolean {
  const stem = fileStem(fileName);
  if (!stem) return true;
  return GENERIC_FILENAME_RE.test(stem);
}

function parseArtistTitle(stem: string): { artist: string | null; title: string } {
  const separators = [' - ', ' – ', ' — ', ' _ '];
  for (const sep of separators) {
    const idx = stem.indexOf(sep);
    if (idx > 0 && idx < stem.length - sep.length) {
      const left = stem.slice(0, idx).trim();
      const right = stem.slice(idx + sep.length).trim();
      if (left && right) return { artist: left, title: right };
    }
  }
  return { artist: null, title: stem };
}

function hasAnyWordMarker(text: string, markers: readonly string[]): boolean {
  const lower = text.toLowerCase();
  return markers.some((m) => new RegExp(`\\b${m.replace(/\s+/g, '\\s+')}\\b`, 'i').test(lower));
}

function hasMarkerDiscrepancy(a: string, b: string, markers: readonly string[]): boolean {
  return hasAnyWordMarker(a, markers) !== hasAnyWordMarker(b, markers);
}

function hasCleanExplicitDiscrepancy(a: string, b: string): boolean {
  const aClean = hasAnyWordMarker(a, CLEAN_MARKERS);
  const bClean = hasAnyWordMarker(b, CLEAN_MARKERS);
  const aExplicit = hasAnyWordMarker(a, EXPLICIT_MARKERS);
  const bExplicit = hasAnyWordMarker(b, EXPLICIT_MARKERS);
  return aClean !== bClean || aExplicit !== bExplicit;
}

export function analyzeMismatch(
  track: Pick<TrackRecord, 'fileName' | 'originalMetadata'>,
  proposed: IdentificationCandidate | null,
  allCandidates: readonly IdentificationCandidate[],
): MismatchAnalysis {
  if (!proposed) {
    const generic = isGenericFilename(track.fileName);
    return {
      flags: generic ? ['GenericFilename'] : [],
      filenameStatus: generic ? 'Generic filename' : 'Unverified',
      metadataStatus: 'Unidentified',
      primaryNotice: generic
        ? 'Generic filename — song not yet identified.'
        : 'Song not identified.',
      details: [
        generic
          ? 'Filename does not contain descriptive artist or song title information.'
          : 'No reliable identification match available for comparison.',
      ],
      hasFilenameMismatch: false,
      hasMetadataMismatch: false,
      isGenericFilename: generic,
      hasVersionWarning: false,
    };
  }

  const flags = new Set<MismatchFlag>();
  const details: string[] = [];
  const stem = fileStem(track.fileName);
  const cleanedStem = stem.replace(LEADING_TRACK_RE, '').trim();

  // 1. Filename comparison
  let filenameStatus = 'Filename matches';
  if (isGenericFilename(track.fileName)) {
    flags.add('GenericFilename');
    filenameStatus = 'Generic filename';
    details.push(
      `Filename does not match identified song: "${track.fileName}" is a generic filename for "${proposed.title}" by ${proposed.artist}.`,
    );
  } else {
    const { artist: parsedArtist, title: parsedTitle } = parseArtistTitle(cleanedStem);
    const normStem = normalizeToken(cleanedStem);
    const normPropTitle = normalizeToken(proposed.title);
    const normPropArtist = normalizeToken(proposed.artist);

    const titleMatches =
      stringSimilarity(parsedTitle, proposed.title) >= 0.7 ||
      (Boolean(normPropTitle) && normStem.includes(normPropTitle));

    const artistMatches =
      parsedArtist !== null
        ? stringSimilarity(parsedArtist, proposed.artist) >= 0.72
        : Boolean(normPropArtist) && normStem.includes(normPropArtist);

    if (parsedArtist !== null && !artistMatches) {
      flags.add('FilenameDifferentArtist');
      details.push(
        `Filename indicates artist "${parsedArtist}", but audio identified as "${proposed.artist}".`,
      );
    }

    if (!titleMatches) {
      flags.add('FilenameDifferentTitle');
      details.push(`Filename does not match identified song "${proposed.title}".`);
    }

    if (flags.has('FilenameDifferentArtist') && flags.has('FilenameDifferentTitle')) {
      filenameStatus = 'Filename artist & song mismatch';
    } else if (flags.has('FilenameDifferentArtist')) {
      filenameStatus = 'Filename artist mismatch';
    } else if (flags.has('FilenameDifferentTitle')) {
      filenameStatus = 'Filename song mismatch';
    }
  }

  // 2. Existing metadata tags comparison
  const orig = track.originalMetadata;
  const hasOrigArtist = !isGenericPlaceholder(orig.artist);
  const hasOrigTitle = !isGenericPlaceholder(orig.title);
  const hasOrigAlbum = !isGenericPlaceholder(orig.album);

  if (hasOrigArtist && stringSimilarity(orig.artist, proposed.artist) < 0.72) {
    flags.add('MetadataArtistConflict');
    details.push(
      `Existing artist tag "${orig.artist}" conflicts with identified artist "${proposed.artist}".`,
    );
  }
  if (hasOrigTitle && stringSimilarity(orig.title, proposed.title) < 0.72) {
    flags.add('MetadataTitleConflict');
    details.push(
      `Existing title tag "${orig.title}" conflicts with identified title "${proposed.title}".`,
    );
  }
  if (
    hasOrigAlbum &&
    proposed.album.trim() &&
    stringSimilarity(orig.album, proposed.album) < 0.65
  ) {
    flags.add('MetadataAlbumConflict');
    details.push(
      `Existing album tag "${orig.album}" conflicts with identified release "${proposed.album}".`,
    );
  }

  let metadataStatus = 'Metadata matches';
  if (!hasOrigArtist && !hasOrigTitle && !hasOrigAlbum) {
    metadataStatus = 'Original tags missing';
  } else if (
    flags.has('MetadataArtistConflict') ||
    flags.has('MetadataTitleConflict') ||
    flags.has('MetadataAlbumConflict')
  ) {
    metadataStatus = 'Metadata conflict';
  }

  // 3. Competing recordings
  const distinctKeys = new Set(
    allCandidates.map((c) => `${normalizeToken(c.artist)}|${normalizeToken(c.title)}`),
  );
  if (distinctKeys.size > 1) {
    flags.add('MultipleCompetingRecordings');
    details.push(
      `${distinctKeys.size} distinct recordings matched this fingerprint; inspect alternatives before applying.`,
    );
  }

  // 4. Version / edition discrepancies
  const origCombined = `${track.fileName} ${orig.title} ${orig.album}`;
  const propCombined = `${proposed.title} ${proposed.album} ${proposed.disambiguation ?? ''}`;

  if (hasMarkerDiscrepancy(origCombined, propCombined, LIVE_MARKERS)) {
    flags.add('PossibleLiveVsStudio');
    details.push('Possible live recording vs. studio release difference detected.');
  }
  if (hasMarkerDiscrepancy(origCombined, propCombined, REMIX_MARKERS)) {
    flags.add('PossibleRemixOrAlternate');
    details.push('Possible remix, acoustic, remaster, or alternate version difference detected.');
  }
  if (hasCleanExplicitDiscrepancy(origCombined, propCombined)) {
    flags.add('PossibleCleanVsExplicit');
    details.push('Clean vs. explicit edition discrepancy detected.');
  }

  const flagArray = Array.from(flags);
  const hasFilenameMismatch =
    flags.has('FilenameDifferentArtist') || flags.has('FilenameDifferentTitle');
  const hasMetadataMismatch =
    flags.has('MetadataArtistConflict') ||
    flags.has('MetadataTitleConflict') ||
    flags.has('MetadataAlbumConflict');
  const isGeneric = flags.has('GenericFilename');
  const hasVersionWarning =
    flags.has('PossibleLiveVsStudio') ||
    flags.has('PossibleRemixOrAlternate') ||
    flags.has('PossibleCleanVsExplicit');

  let primaryNotice = 'Filename and metadata align with identified song.';
  if (hasFilenameMismatch) {
    primaryNotice = 'Filename does not match identified song.';
  } else if (flags.has('MetadataArtistConflict') || flags.has('MetadataTitleConflict')) {
    primaryNotice = 'Existing tags conflict with identified song.';
  } else if (isGeneric) {
    primaryNotice = 'Filename does not match identified song (Generic filename).';
  } else if (flags.has('MultipleCompetingRecordings')) {
    primaryNotice = 'Multiple possible recordings exist — inspect alternatives.';
  } else if (flags.has('MetadataAlbumConflict')) {
    primaryNotice = 'Album release differs from existing album tag.';
  } else if (hasVersionWarning) {
    primaryNotice = 'Possible version/edition difference (live, remix, or clean/explicit).';
  }

  return {
    flags: flagArray,
    filenameStatus,
    metadataStatus,
    primaryNotice,
    details,
    hasFilenameMismatch,
    hasMetadataMismatch,
    isGenericFilename: isGeneric,
    hasVersionWarning,
  };
}

export function matchesLibraryFilter(track: TrackRecord, filter: LibraryFilterKind): boolean {
  switch (filter) {
    case 'All':
      return true;
    case 'MatchingInformation':
      return (
        (track.confidence.level === 'VeryHigh' || track.confidence.level === 'High') &&
        !track.mismatch.hasFilenameMismatch &&
        !track.mismatch.hasMetadataMismatch &&
        !track.mismatch.isGenericFilename
      );
    case 'FilenameMismatch':
      return track.mismatch.hasFilenameMismatch;
    case 'MetadataMismatch':
      return track.mismatch.hasMetadataMismatch;
    case 'GenericFilename':
      return track.mismatch.isGenericFilename;
    case 'MultipleMatches':
      return (
        track.mismatch.flags.includes('MultipleCompetingRecordings') ||
        track.candidates.length > 1
      );
    case 'NeedsReview':
      return (
        track.confidence.requiresUserReview ||
        track.mismatch.hasFilenameMismatch ||
        track.mismatch.hasMetadataMismatch ||
        track.mismatch.hasVersionWarning
      );
    case 'Unidentified':
      return track.confidence.level === 'Unidentified';
    case 'MissingArtwork':
      return !track.originalMetadata.hasArtwork;
    case 'MissingMetadata':
      return (
        isGenericPlaceholder(track.originalMetadata.title) ||
        isGenericPlaceholder(track.originalMetadata.artist) ||
        isGenericPlaceholder(track.originalMetadata.album)
      );
    default:
      return true;
  }
}
