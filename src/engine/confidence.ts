import type {
  ConfidenceAssessment,
  ConfidenceLevel,
  ConfidenceThresholds,
  IdentificationCandidate,
  TrackRecord,
} from './types';

export const DEFAULT_THRESHOLDS: ConfidenceThresholds = {
  veryHighMinimum: 95,
  highMinimum: 85,
  mediumMinimum: 65,
};

export function normalizeToken(input: string | null | undefined): string {
  if (!input) return '';
  return input
    .toLowerCase()
    .replace(/[^a-z0-9\s]/g, ' ')
    .replace(/\s+/g, ' ')
    .trim();
}

export function isGenericPlaceholder(value: string | null | undefined): boolean {
  const norm = normalizeToken(value);
  if (!norm) return true;
  return [
    'unknown',
    'unknown artist',
    'unknown album',
    'unknown title',
    'untitled',
    'audio',
    'track',
    'various',
  ].includes(norm);
}

function levenshtein(a: string, b: string): number {
  const n = a.length;
  const m = b.length;
  let prev = Array.from({ length: m + 1 }, (_, i) => i);
  let curr = new Array<number>(m + 1).fill(0);

  for (let i = 1; i <= n; i++) {
    curr[0] = i;
    for (let j = 1; j <= m; j++) {
      const cost = a[i - 1] === b[j - 1] ? 0 : 1;
      curr[j] = Math.min(curr[j - 1] + 1, prev[j] + 1, prev[j - 1] + cost);
    }
    [prev, curr] = [curr, prev];
  }
  return prev[m];
}

export function stringSimilarity(a: string, b: string): number {
  const na = normalizeToken(a);
  const nb = normalizeToken(b);
  if (!na || !nb) return 0;
  if (na === nb) return 1;
  if (na.includes(nb) || nb.includes(na)) return 0.85;
  const dist = levenshtein(na, nb);
  const maxLen = Math.max(na.length, nb.length);
  return maxLen === 0 ? 1 : Math.max(0, 1 - dist / maxLen);
}

export function classifyConfidence(
  percentage: number,
  thresholds: ConfidenceThresholds = DEFAULT_THRESHOLDS,
): ConfidenceLevel {
  if (percentage <= 0) return 'Unidentified';
  if (percentage >= thresholds.veryHighMinimum) return 'VeryHigh';
  if (percentage >= thresholds.highMinimum) return 'High';
  if (percentage >= thresholds.mediumMinimum) return 'Medium';
  return 'Low';
}

export function evaluateConfidence(
  track: Pick<TrackRecord, 'durationSeconds' | 'originalMetadata'>,
  candidates: readonly IdentificationCandidate[],
  selectedCandidate: IdentificationCandidate | null,
  thresholds: ConfidenceThresholds = DEFAULT_THRESHOLDS,
): ConfidenceAssessment {
  if (!selectedCandidate || candidates.length === 0) {
    return {
      overallPercentage: 0,
      level: 'Unidentified',
      fingerprintConfidenceScore: 0,
      metadataCompletenessScore: 0,
      existingTagAgreementScore: 0,
      requiresUserReview: true,
      summaryLabel: 'Unidentified',
      explanation:
        'No reliable AcoustID fingerprint match or MusicBrainz recording was returned.',
      evidenceFactors: [
        'AcoustID returned zero qualifying recordings.',
        'Manual identification or offline metadata editing is required.',
      ],
    };
  }

  const factors: string[] = [];

  // 1. Fingerprint Identification Confidence (0-100)
  const rawScore = Math.max(0, Math.min(1, selectedCandidate.acoustIdScore));
  const fpBase = rawScore * 75;
  factors.push(
    `AcoustID fingerprint similarity: ${(rawScore * 100).toFixed(1)}% (${fpBase.toFixed(1)}/75 pts).`,
  );

  const support = selectedCandidate.supportingFingerprintMatches;
  const supportBonus =
    support >= 10 ? 10 : support >= 5 ? 8 : support >= 2 ? 5 : support === 1 ? 2 : 0;
  factors.push(`Supporting fingerprint submissions: ${support} (+${supportBonus}.0/10 pts).`);

  let durationScore = 4;
  if (
    selectedCandidate.durationSeconds &&
    selectedCandidate.durationSeconds > 0 &&
    track.durationSeconds > 0
  ) {
    const diff = Math.abs(selectedCandidate.durationSeconds - track.durationSeconds);
    if (diff <= 3) {
      durationScore = 8;
      factors.push(`Duration matches MusicBrainz recording closely (${diff.toFixed(1)}s delta, +8.0 pts).`);
    } else if (diff <= 10) {
      durationScore = 5;
      factors.push(`Duration within acceptable tolerance (${diff.toFixed(1)}s delta, +5.0 pts).`);
    } else {
      durationScore = -8;
      factors.push(
        `Duration differs by ${diff.toFixed(1)}s — possible radio edit, extended mix, or live recording (-8.0 pts).`,
      );
    }
  }

  const selectedKey = `${normalizeToken(selectedCandidate.artist)}|${normalizeToken(selectedCandidate.title)}`;
  const distinctKeys = new Set(
    candidates.map((c) => `${normalizeToken(c.artist)}|${normalizeToken(c.title)}`),
  );

  let agreementDelta = 0;
  if (distinctKeys.size === 1) {
    agreementDelta = 7;
    factors.push('All returned recordings agree on the same song and artist (+7.0 pts).');
  } else {
    const secondBest = candidates
      .filter(
        (c) => `${normalizeToken(c.artist)}|${normalizeToken(c.title)}` !== selectedKey,
      )
      .reduce((max, c) => Math.max(max, c.acoustIdScore), 0);
    const margin = rawScore - secondBest;
    if (margin < 0.05) {
      agreementDelta = -18;
      factors.push(
        `Competing recordings share nearly identical fingerprint scores (margin ${(margin * 100).toFixed(1)}%, -18.0 pts).`,
      );
    } else if (margin < 0.15) {
      agreementDelta = -9;
      factors.push(
        `Alternative recordings exist with moderate score separation (margin ${(margin * 100).toFixed(1)}%, -9.0 pts).`,
      );
    } else {
      factors.push(
        `Alternative recordings returned, but top candidate leads clearly (margin ${(margin * 100).toFixed(1)}%).`,
      );
    }
  }

  const fingerprintConfidenceScore = Math.round(
    Math.max(0, Math.min(100, fpBase + supportBonus + durationScore + agreementDelta)),
  );

  // 2. Metadata Completeness Score (tracked independently)
  let completeness = 0;
  if (selectedCandidate.title.trim()) completeness += 25;
  if (selectedCandidate.artist.trim()) completeness += 25;
  if (selectedCandidate.album.trim()) completeness += 18;
  if (selectedCandidate.year && selectedCandidate.year >= 1900 && selectedCandidate.year <= 2100)
    completeness += 12;
  if (selectedCandidate.releaseId) completeness += 10;
  if (selectedCandidate.trackNumber && selectedCandidate.trackNumber > 0) completeness += 5;
  if (selectedCandidate.genre.trim()) completeness += 5;
  factors.push(
    `MusicBrainz metadata completeness: ${completeness}% (evaluated separately from audio match).`,
  );

  // 3. Existing Tag Agreement Score
  const orig = track.originalMetadata;
  const hasTitle = !isGenericPlaceholder(orig.title);
  const hasArtist = !isGenericPlaceholder(orig.artist);
  const hasAlbum = !isGenericPlaceholder(orig.album);

  let existingTagAgreementScore = 50;
  if (!hasTitle && !hasArtist && !hasAlbum) {
    factors.push(
      'Original tags are empty or generic; agreement marked neutral (50%) so untagged files still identify cleanly.',
    );
  } else {
    let totalW = 0;
    let matchedW = 0;
    if (hasTitle) {
      totalW += 0.45;
      matchedW += 0.45 * stringSimilarity(orig.title, selectedCandidate.title);
    }
    if (hasArtist) {
      totalW += 0.4;
      matchedW += 0.4 * stringSimilarity(orig.artist, selectedCandidate.artist);
    }
    if (hasAlbum) {
      totalW += 0.15;
      matchedW += 0.15 * stringSimilarity(orig.album, selectedCandidate.album);
    }
    existingTagAgreementScore = totalW > 0 ? Math.round((matchedW / totalW) * 100) : 50;
    factors.push(`Agreement with existing file metadata: ${existingTagAgreementScore}%.`);
  }

  const hasMeaningfulTags = hasTitle && hasArtist;
  let overallRaw: number;
  if (hasMeaningfulTags) {
    overallRaw =
      fingerprintConfidenceScore * 0.78 +
      completeness * 0.12 +
      existingTagAgreementScore * 0.1;
    if (existingTagAgreementScore < 30 && fingerprintConfidenceScore < 92) {
      overallRaw -= 8;
      factors.push(
        'Existing tags conflict with proposed recording; certainty reduced to ensure manual review (-8.0 pts).',
      );
    }
  } else {
    overallRaw = fingerprintConfidenceScore * 0.86 + completeness * 0.14;
  }

  if (distinctKeys.size > 1 && overallRaw >= thresholds.veryHighMinimum) {
    overallRaw = thresholds.veryHighMinimum - 1;
    factors.push('Capped below Very High because multiple candidate recordings exist.');
  }

  const overallPercentage = Math.round(Math.max(0, Math.min(100, overallRaw)));
  const level = classifyConfidence(overallPercentage, thresholds);
  const requiresUserReview =
    level === 'Low' ||
    level === 'Medium' ||
    level === 'Unidentified' ||
    distinctKeys.size > 1 ||
    (hasMeaningfulTags && existingTagAgreementScore < 40);

  const summaryLabel =
    level === 'VeryHigh'
      ? 'Very High'
      : level === 'High'
        ? 'High'
        : level === 'Medium'
          ? 'Medium · Needs Review'
          : level === 'Low'
            ? 'Low · Uncertain'
            : 'Unidentified';

  const explanation =
    level === 'VeryHigh'
      ? `Internal TuneTag certainty (${overallPercentage}%): strong fingerprint alignment (${fingerprintConfidenceScore}%), complete MusicBrainz release metadata (${completeness}%), and no competing recordings.`
      : level === 'High'
        ? `Internal TuneTag certainty (${overallPercentage}%): reliable fingerprint match (${fingerprintConfidenceScore}%). Confirm release/album details before applying.`
        : level === 'Medium'
          ? `Internal TuneTag certainty (${overallPercentage}%): moderate evidence (${fingerprintConfidenceScore}% fingerprint, ${completeness}% metadata completeness). Manual verification recommended.`
          : `Internal TuneTag certainty (${overallPercentage}%): weak or conflicting evidence. Inspect alternative recordings before applying.`;

  return {
    overallPercentage,
    level,
    fingerprintConfidenceScore,
    metadataCompletenessScore: completeness,
    existingTagAgreementScore,
    requiresUserReview,
    summaryLabel,
    explanation,
    evidenceFactors: factors,
  };
}
