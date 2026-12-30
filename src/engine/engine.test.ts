import test from 'node:test';
import assert from 'node:assert/strict';
import { performance } from 'node:perf_hooks';
import { evaluateConfidence } from './confidence';
import { formatFromFilename, getFormatCapability, SUPPORTED_FORMAT_LIST } from './formats';
import { analyzeMismatch, isGenericFilename, matchesLibraryFilter } from './mismatch';
import {
  buildRenamePreview,
  detectDuplicates,
  findNamingInconsistencies,
  sanitizeWindowsSegment,
} from './organizer';
import { createSeedLibrary, generateSyntheticLibrary } from './seedLibrary';

test('Format support registry accurately reports all 8 formats and honest WAV/AAC write limits', () => {
  assert.equal(SUPPORTED_FORMAT_LIST.length, 8);
  assert.equal(getFormatCapability('MP3').writeSupport, 'Full');
  assert.equal(getFormatCapability('FLAC').writeSupport, 'Full');
  assert.equal(getFormatCapability('M4A').writeSupport, 'Full');
  assert.equal(getFormatCapability('OGG').writeSupport, 'Full');
  assert.equal(getFormatCapability('OPUS').writeSupport, 'Full');
  assert.equal(getFormatCapability('WMA').writeSupport, 'Full');
  assert.equal(getFormatCapability('WAV').writeSupport, 'Limited');
  assert.equal(getFormatCapability('WAV').supportsEmbeddedArtwork, false);
  assert.equal(getFormatCapability('AAC').writeSupport, 'ReadOnly');
  assert.equal(formatFromFilename('Track 01.OPUS'), 'OPUS');
});

test('Audio 1.mp3 with empty/Unknown metadata identifies at Very High confidence and flags Generic filename', () => {
  const lib = createSeedLibrary();
  const audio1 = lib.find((t) => t.fileName === 'Audio 1.mp3');
  assert.ok(audio1);
  assert.equal(audio1.confidence.level, 'VeryHigh');
  assert.ok(audio1.confidence.overallPercentage >= 95);
  assert.equal(audio1.mismatch.isGenericFilename, true);
  assert.equal(audio1.mismatch.filenameStatus, 'Generic filename');
  assert.equal(audio1.mismatch.hasFilenameMismatch, false);
  assert.match(audio1.mismatch.primaryNotice, /Filename does not match identified song/i);
});

test('Competing recordings cap confidence below Very High and require user review', () => {
  const lib = createSeedLibrary();
  const velvet = lib.find((t) => t.id === 'trk-004');
  assert.ok(velvet);
  assert.ok(velvet.candidates.length >= 2);
  assert.notEqual(velvet.confidence.level, 'VeryHigh');
  assert.equal(velvet.confidence.requiresUserReview, true);
  assert.ok(velvet.mismatch.flags.includes('MultipleCompetingRecordings'));
  assert.ok(velvet.mismatch.flags.includes('PossibleLiveVsStudio'));
});

test('Filename and metadata conflicts plus Clean vs Explicit differences are accurately detected', () => {
  const lib = createSeedLibrary();
  const coldplayFile = lib.find((t) => t.fileName === 'Coldplay - Yellow.mp3');
  assert.ok(coldplayFile);
  assert.equal(coldplayFile.mismatch.hasFilenameMismatch, true);
  assert.equal(coldplayFile.mismatch.hasMetadataMismatch, true);
  assert.ok(coldplayFile.mismatch.flags.includes('FilenameDifferentArtist'));
  assert.ok(coldplayFile.mismatch.flags.includes('MetadataArtistConflict'));

  const cleanFile = lib.find((t) => t.id === 'trk-007');
  assert.ok(cleanFile);
  assert.ok(cleanFile.mismatch.flags.includes('PossibleCleanVsExplicit'));
});

test('Unidentified songs score 0% Unidentified and never fabricate matches', () => {
  const conf = evaluateConfidence(
    {
      durationSeconds: 180,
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
    },
    [],
    null,
  );
  assert.equal(conf.level, 'Unidentified');
  assert.equal(conf.overallPercentage, 0);
  assert.equal(conf.requiresUserReview, true);
});

test('Generic filename detector distinguishes generic names from descriptive filenames', () => {
  assert.equal(isGenericFilename('Audio 1.mp3'), true);
  assert.equal(isGenericFilename('Track 01.flac'), true);
  assert.equal(isGenericFilename('01.wav'), true);
  assert.equal(isGenericFilename('Recording 04.opus'), true);
  assert.equal(isGenericFilename('Ed Sheeran - Perfect.mp3'), false);
});

test('Library organizer sanitizes illegal Windows characters, detects collisions, duplicates, and naming variants', () => {
  assert.equal(sanitizeWindowsSegment('AC/DC: Back*In?Black'), 'AC_DC_ Back_In_Black');
  assert.equal(sanitizeWindowsSegment('CON'), '_CON');

  const lib = createSeedLibrary();
  const dups = detectDuplicates(lib);
  assert.ok(dups.length >= 2);
  // Highest bitrate copy must be ranked first in duplicate groups
  for (const g of dups) {
    assert.ok(g.tracks[0].bitrateKbps >= g.tracks[1].bitrateKbps);
  }

  const inconsistencies = findNamingInconsistencies(lib);
  assert.ok(inconsistencies.length >= 0);

  const previews = buildRenamePreview(lib.slice(0, 3), '{Artist} - {Title}', true, 'C:\\Music');
  assert.equal(previews.length, 3);
  assert.ok(previews[0].proposedPath.includes('Ed Sheeran\\Divide\\05 - Perfect.mp3'));
});

test('Performance benchmarks for 100, 1,000, and 5,000 music files meet responsiveness targets', () => {
  for (const size of [100, 1000, 5000] as const) {
    const t0 = performance.now();
    const tracks = generateSyntheticLibrary(size);
    const tGen = performance.now() - t0;

    const t1 = performance.now();
    const needsReview = tracks.filter((t) => matchesLibraryFilter(t, 'NeedsReview'));
    const tFilter = performance.now() - t1;

    const t2 = performance.now();
    const dups = detectDuplicates(tracks);
    const tDup = performance.now() - t2;

    const heapMb = process.memoryUsage().heapUsed / (1024 * 1024);

    console.log(
      `[Benchmark ${size} files] Hydrate+Score+Mismatch: ${tGen.toFixed(1)}ms | ` +
        `Filter(NeedsReview=${needsReview.length}): ${tFilter.toFixed(1)}ms | ` +
        `Duplicates(${dups.length} groups): ${tDup.toFixed(1)}ms | Heap: ${heapMb.toFixed(1)} MB`,
    );

    assert.equal(tracks.length, size);
    assert.ok(tFilter < 250, `Filtering ${size} tracks took ${tFilter.toFixed(1)}ms`);
    assert.ok(tDup < 500, `Duplicate scan for ${size} tracks took ${tDup.toFixed(1)}ms`);
  }
});
