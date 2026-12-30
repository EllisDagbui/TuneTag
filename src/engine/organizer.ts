import { isGenericPlaceholder, normalizeToken } from './confidence';
import type {
  AudioMetadataSnapshot,
  DuplicateGroup,
  RenamePreviewItem,
  TrackRecord,
} from './types';

const RESERVED_WINDOWS_NAMES = new Set([
  'CON', 'PRN', 'AUX', 'NUL',
  'COM1', 'COM2', 'COM3', 'COM4', 'COM5', 'COM6', 'COM7', 'COM8', 'COM9',
  'LPT1', 'LPT2', 'LPT3', 'LPT4', 'LPT5', 'LPT6', 'LPT7', 'LPT8', 'LPT9',
]);

export function sanitizeWindowsSegment(segment: string): string {
  let cleaned = segment
    .replace(/[<>:"/\\|?*\x00-\x1F]/g, '_')
    .trim()
    .replace(/\.+$/, '');
  if (!cleaned) cleaned = 'Untitled';
  if (RESERVED_WINDOWS_NAMES.has(cleaned.toUpperCase())) {
    cleaned = `_${cleaned}`;
  }
  return cleaned.length > 120 ? cleaned.slice(0, 120).trimEnd() : cleaned;
}

export function renderMetadataTemplate(
  template: string,
  meta: AudioMetadataSnapshot,
): string {
  const artist = meta.artist.trim() || 'Unknown Artist';
  const albumArtist = meta.albumArtist.trim() || artist;
  const album = meta.album.trim() || 'Unknown Album';
  const title = meta.title.trim() || 'Untitled';
  const year = meta.year ? String(meta.year) : '0000';
  const track2 = meta.trackNumber ? String(meta.trackNumber).padStart(2, '0') : '00';
  const track1 = meta.trackNumber ? String(meta.trackNumber) : '0';
  const disc = meta.discNumber ? String(meta.discNumber) : '1';

  return template
    .replace(/\{AlbumArtist\}/gi, albumArtist)
    .replace(/\{Artist\}/gi, artist)
    .replace(/\{Album\}/gi, album)
    .replace(/\{Title\}/gi, title)
    .replace(/\{Year\}/gi, year)
    .replace(/\{Track:00\}/gi, track2)
    .replace(/\{Track\}/gi, track1)
    .replace(/\{Disc\}/gi, disc);
}

export function buildRenamePreview(
  tracks: readonly TrackRecord[],
  fileNameTemplate: string,
  organizeIntoFolders: boolean,
  rootMusicDir = 'C:\\Music',
  folderTemplate = '{Artist}/{Album}/{Track:00} - {Title}',
): RenamePreviewItem[] {
  const counts = new Map<string, number>();
  const items: RenamePreviewItem[] = [];

  for (const track of tracks) {
    const meta = track.proposedMetadata ?? track.originalMetadata;
    const dot = track.fileName.lastIndexOf('.');
    const ext = dot >= 0 ? track.fileName.slice(dot) : '.mp3';
    const lastSep = Math.max(track.filePath.lastIndexOf('\\'), track.filePath.lastIndexOf('/'));
    const currentDir = lastSep >= 0 ? track.filePath.slice(0, lastSep) : rootMusicDir;

    let warning: string | null = null;
    if (!meta.title.trim() || !meta.artist.trim()) {
      warning = 'Missing Artist or Title metadata; fallback placeholders used.';
    }

    let proposedPath: string;
    if (organizeIntoFolders) {
      const rendered = renderMetadataTemplate(folderTemplate || '{Artist}/{Album}/{Track:00} - {Title}', meta);
      const segments = rendered
        .split(/[\\/]+/)
        .filter(Boolean)
        .map(sanitizeWindowsSegment);
      const fileStem = segments.length > 0 ? segments[segments.length - 1] : 'Untitled';
      const folderSegments = segments.slice(0, -1);
      const base = rootMusicDir.replace(/[\\/]+$/, '');
      proposedPath = [base, ...folderSegments, `${fileStem}${ext}`].join('\\');
    } else {
      const rendered = sanitizeWindowsSegment(
        renderMetadataTemplate(fileNameTemplate || '{Artist} - {Title}', meta),
      );
      proposedPath = `${currentDir}\\${rendered}${ext}`;
    }

    const key = proposedPath.toLowerCase();
    const seen = counts.get(key) ?? 0;
    const hasConflict = seen > 0;
    counts.set(key, seen + 1);
    if (hasConflict) {
      warning = 'Destination filename collides with another track in this batch.';
    }

    items.push({
      trackId: track.id,
      originalPath: track.filePath,
      proposedPath,
      hasConflict,
      warning,
    });
  }

  return items;
}

export function detectDuplicates(tracks: readonly TrackRecord[]): DuplicateGroup[] {
  const groups: DuplicateGroup[] = [];
  const groupedIds = new Set<string>();

  // 1. Fingerprint hash duplicates
  const byFp = new Map<string, TrackRecord[]>();
  for (const t of tracks) {
    if (!t.fingerprintHash) continue;
    const list = byFp.get(t.fingerprintHash);
    if (list) list.push(t);
    else byFp.set(t.fingerprintHash, [t]);
  }

  for (const [hash, members] of byFp.entries()) {
    if (members.length < 2) continue;
    const sorted = [...members].sort(
      (a, b) => b.bitrateKbps - a.bitrateKbps || b.fileSizeBytes - a.fileSizeBytes,
    );
    groups.push({
      groupKey: `fp:${hash}`,
      matchReason: 'Matching Chromaprint acoustic fingerprint',
      tracks: sorted,
    });
    for (const m of sorted) groupedIds.add(m.id);
  }

  // 2. Metadata + duration fallback
  const byMeta = new Map<string, TrackRecord[]>();
  for (const t of tracks) {
    if (groupedIds.has(t.id)) continue;
    const meta = t.proposedMetadata ?? t.originalMetadata;
    if (isGenericPlaceholder(meta.artist) || isGenericPlaceholder(meta.title)) continue;
    const key = `${normalizeToken(meta.artist)}|${normalizeToken(meta.title)}`;
    const list = byMeta.get(key);
    if (list) list.push(t);
    else byMeta.set(key, [t]);
  }

  for (const [key, members] of byMeta.entries()) {
    if (members.length < 2) continue;
    const durations = members.map((m) => m.durationSeconds);
    const spread = Math.max(...durations) - Math.min(...durations);
    if (spread <= 8) {
      const sorted = [...members].sort(
        (a, b) => b.bitrateKbps - a.bitrateKbps || b.fileSizeBytes - a.fileSizeBytes,
      );
      groups.push({
        groupKey: `meta:${key}`,
        matchReason: 'Same Artist, Title, and duration (±8s)',
        tracks: sorted,
      });
    }
  }

  return groups;
}

export interface NamingInconsistency {
  kind: 'Artist' | 'Album';
  canonicalKey: string;
  variants: string[];
  affectedCount: number;
}

export function findNamingInconsistencies(tracks: readonly TrackRecord[]): NamingInconsistency[] {
  const results: NamingInconsistency[] = [];

  const auditField = (kind: 'Artist' | 'Album') => {
    const map = new Map<string, Map<string, number>>();
    for (const t of tracks) {
      const meta = t.originalMetadata;
      const val = (kind === 'Artist' ? meta.artist : meta.album).trim();
      if (!val || isGenericPlaceholder(val)) continue;
      const key = normalizeToken(val);
      let variants = map.get(key);
      if (!variants) {
        variants = new Map<string, number>();
        map.set(key, variants);
      }
      variants.set(val, (variants.get(val) ?? 0) + 1);
    }

    for (const [canonicalKey, variants] of map.entries()) {
      if (variants.size > 1) {
        const list = Array.from(variants.keys()).sort();
        const total = Array.from(variants.values()).reduce((s, n) => s + n, 0);
        results.push({ kind, canonicalKey, variants: list, affectedCount: total });
      }
    }
  };

  auditField('Artist');
  auditField('Album');
  return results;
}
