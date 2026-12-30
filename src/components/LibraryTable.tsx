import React, { useMemo, useRef, useState } from 'react';
import { ArrowDown, ArrowUp, AlertCircle, CheckCircle2, HelpCircle, MinusCircle } from 'lucide-react';
import type { ConfidenceLevel, TrackRecord } from '../engine/types';
import { ArtworkThumb } from './ArtworkThumb';

export type SortField =
  | 'fileName'
  | 'title'
  | 'artist'
  | 'album'
  | 'confidence'
  | 'match'
  | 'status';

interface LibraryTableProps {
  tracks: readonly TrackRecord[];
  selectedIds: ReadonlySet<string>;
  activeTrackId: string | null;
  sortField: SortField;
  sortAsc: boolean;
  onSort: (field: SortField) => void;
  onToggleSelect: (id: string) => void;
  onToggleSelectAllVisible: () => void;
  onActivateTrack: (id: string) => void;
}

const ROW_HEIGHT = 44;
const OVERSCAN = 10;

function confidenceColorClass(level: ConfidenceLevel): string {
  switch (level) {
    case 'VeryHigh':
      return 'text-emerald-600 dark:text-emerald-400';
    case 'High':
      return 'text-emerald-600/85 dark:text-emerald-300/90';
    case 'Medium':
      return 'text-amber-600 dark:text-amber-400';
    case 'Low':
      return 'text-rose-600 dark:text-rose-400';
    default:
      return 'text-neutral-500 dark:text-[#7E8794]';
  }
}

function confidenceLabel(level: ConfidenceLevel): string {
  switch (level) {
    case 'VeryHigh':
      return 'Very High';
    case 'High':
      return 'High';
    case 'Medium':
      return 'Medium';
    case 'Low':
      return 'Low';
    default:
      return 'Unidentified';
  }
}

function ConfidenceIcon({ level }: { level: ConfidenceLevel }) {
  switch (level) {
    case 'VeryHigh':
    case 'High':
      return <CheckCircle2 className="w-3.5 h-3.5 shrink-0" />;
    case 'Medium':
      return <AlertCircle className="w-3.5 h-3.5 shrink-0" />;
    case 'Low':
      return <AlertCircle className="w-3.5 h-3.5 shrink-0" />;
    default:
      return <HelpCircle className="w-3.5 h-3.5 shrink-0" />;
  }
}

export const LibraryTable: React.FC<LibraryTableProps> = ({
  tracks,
  selectedIds,
  activeTrackId,
  sortField,
  sortAsc,
  onSort,
  onToggleSelect,
  onToggleSelectAllVisible,
  onActivateTrack,
}) => {
  const scrollContainerRef = useRef<HTMLDivElement | null>(null);
  const [scrollTop, setScrollTop] = useState(0);
  const [viewportHeight, setViewportHeight] = useState(640);

  const allVisibleSelected =
    tracks.length > 0 && tracks.every((t) => selectedIds.has(t.id));

  const { startIndex, endIndex, topSpacer, bottomSpacer } = useMemo(() => {
    const visibleCount = Math.ceil(viewportHeight / ROW_HEIGHT);
    const start = Math.max(0, Math.floor(scrollTop / ROW_HEIGHT) - OVERSCAN);
    const end = Math.min(tracks.length, start + visibleCount + OVERSCAN * 2);
    return {
      startIndex: start,
      endIndex: end,
      topSpacer: start * ROW_HEIGHT,
      bottomSpacer: Math.max(0, (tracks.length - end) * ROW_HEIGHT),
    };
  }, [scrollTop, viewportHeight, tracks.length]);

  const visibleRows = tracks.slice(startIndex, endIndex);

  const handleScroll = (e: React.UIEvent<HTMLDivElement>) => {
    const el = e.currentTarget;
    setScrollTop(el.scrollTop);
    if (el.clientHeight !== viewportHeight && el.clientHeight > 0) {
      setViewportHeight(el.clientHeight);
    }
  };

  const renderSortIcon = (field: SortField) => {
    if (sortField !== field) return null;
    return sortAsc ? (
      <ArrowUp className="w-3 h-3 inline ml-1 text-[#3B82F6]" />
    ) : (
      <ArrowDown className="w-3 h-3 inline ml-1 text-[#3B82F6]" />
    );
  };

  if (tracks.length === 0) {
    return (
      <div className="flex-1 flex flex-col items-center justify-center p-10 text-center text-neutral-500 dark:text-[#7E8794]">
        <MinusCircle className="w-8 h-8 mb-3 opacity-50" />
        <p className="text-[14px] font-medium text-neutral-700 dark:text-[#C8D0DA]">
          No music files match the current filter
        </p>
        <p className="text-[12.5px] mt-1 max-w-sm">
          Clear the search query, switch filter categories, or drop local audio files into the window to scan them.
        </p>
      </div>
    );
  }

  return (
    <div
      ref={scrollContainerRef}
      onScroll={handleScroll}
      data-testid="music-library-table"
      className="flex-1 overflow-auto relative bg-[#F9FAFB] dark:bg-[#111316]"
    >
      <table className="w-full border-collapse text-left table-fixed min-w-[780px]">
        <thead className="sticky top-0 z-10 bg-neutral-100 dark:bg-[#16191D] border-b border-neutral-200 dark:border-[#262B33] text-[11.5px] font-semibold text-neutral-500 dark:text-[#848E9B]">
          <tr className="h-9">
            <th className="w-9 px-2 text-center">
              <input
                type="checkbox"
                aria-label="Select all visible songs"
                checked={allVisibleSelected}
                onChange={onToggleSelectAllVisible}
                className="rounded border-neutral-400 dark:border-[#3D4552] bg-transparent accent-[#3B82F6] cursor-pointer"
              />
            </th>
            <th className="w-11 px-1.5">Art</th>
            <th className="w-[20%] px-2">
              <button
                type="button"
                onClick={() => onSort('fileName')}
                className="hover:text-neutral-900 dark:hover:text-[#E6EAEF] whitespace-nowrap"
              >
                Filename{renderSortIcon('fileName')}
              </button>
            </th>
            <th className="w-[15%] px-2">
              <button
                type="button"
                onClick={() => onSort('title')}
                className="hover:text-neutral-900 dark:hover:text-[#E6EAEF] whitespace-nowrap"
              >
                Title{renderSortIcon('title')}
              </button>
            </th>
            <th className="w-[12%] px-2">
              <button
                type="button"
                onClick={() => onSort('artist')}
                className="hover:text-neutral-900 dark:hover:text-[#E6EAEF] whitespace-nowrap"
              >
                Artist{renderSortIcon('artist')}
              </button>
            </th>
            <th className="w-[12%] px-2">
              <button
                type="button"
                onClick={() => onSort('album')}
                className="hover:text-neutral-900 dark:hover:text-[#E6EAEF] whitespace-nowrap"
              >
                Album{renderSortIcon('album')}
              </button>
            </th>
            <th className="w-[15%] px-2">
              <button
                type="button"
                onClick={() => onSort('confidence')}
                className="hover:text-neutral-900 dark:hover:text-[#E6EAEF] whitespace-nowrap"
              >
                Confidence{renderSortIcon('confidence')}
              </button>
            </th>
            <th className="w-[15%] px-2">
              <button
                type="button"
                onClick={() => onSort('match')}
                className="hover:text-neutral-900 dark:hover:text-[#E6EAEF] whitespace-nowrap"
              >
                Match Status{renderSortIcon('match')}
              </button>
            </th>
            <th className="w-[8%] px-2">
              <button
                type="button"
                onClick={() => onSort('status')}
                className="hover:text-neutral-900 dark:hover:text-[#E6EAEF] whitespace-nowrap"
              >
                Status{renderSortIcon('status')}
              </button>
            </th>
          </tr>
        </thead>
        <tbody className="text-[12.5px] divide-y divide-neutral-200/70 dark:divide-[#1D2128]">
          {topSpacer > 0 && (
            <tr aria-hidden="true" style={{ height: topSpacer }}>
              <td colSpan={9} />
            </tr>
          )}
          {visibleRows.map((track) => {
            const isSelected = selectedIds.has(track.id);
            const isActive = activeTrackId === track.id;
            const title = track.proposedMetadata?.title || track.originalMetadata.title || '—';
            const artist = track.proposedMetadata?.artist || track.originalMetadata.artist || '—';
            const album = track.proposedMetadata?.album || track.originalMetadata.album || '—';
            const thumb = track.originalMetadata.artworkUrl || track.proposedMetadata?.artworkUrl;

            const matchClass = track.mismatch.hasFilenameMismatch || track.mismatch.hasMetadataMismatch
              ? 'text-rose-600 dark:text-rose-400'
              : track.mismatch.isGenericFilename || track.mismatch.hasVersionWarning || track.candidates.length > 1
                ? 'text-amber-600 dark:text-amber-400'
                : track.confidence.level === 'Unidentified'
                  ? 'text-neutral-500 dark:text-[#7A8390]'
                  : 'text-emerald-600 dark:text-emerald-400';

            const statusLabel =
              track.status === 'ReadyForReview'
                ? 'Review'
                : track.status === 'Identifying'
                  ? 'Working'
                  : track.status;

            const tooltipText = `${track.confidence.explanation}\nFingerprint: ${track.confidence.fingerprintConfidenceScore}% · Completeness: ${track.confidence.metadataCompletenessScore}% · Tag Agreement: ${track.confidence.existingTagAgreementScore}%`;

            return (
              <tr
                key={track.id}
                onClick={() => onActivateTrack(track.id)}
                style={{ height: ROW_HEIGHT }}
                className={`cursor-pointer transition-colors ${
                  isActive
                    ? 'bg-[#3B82F6]/10 dark:bg-[#222B3B]'
                    : 'hover:bg-neutral-100/90 dark:hover:bg-[#191D23]'
                }`}
              >
                <td
                  className="px-3 text-center"
                  onClick={(e) => {
                    e.stopPropagation();
                    onToggleSelect(track.id);
                  }}
                >
                  <input
                    type="checkbox"
                    aria-label={`Select ${track.fileName}`}
                    checked={isSelected}
                    onChange={() => {}}
                    className="rounded border-neutral-400 dark:border-[#3D4552] bg-transparent accent-[#3B82F6] cursor-pointer"
                  />
                </td>
                <td className="px-2">
                  <ArtworkThumb src={thumb} alt={title} size="sm" />
                </td>
                <td className="px-2 truncate">
                  <div className="truncate font-medium text-neutral-900 dark:text-[#E7EBF0]">
                    {track.fileName}
                  </div>
                  <div className="text-[11px] font-mono-tabular text-neutral-500 dark:text-[#6E7784] truncate">
                    {track.format} · {Math.floor(track.durationSeconds / 60)}:
                    {String(Math.round(track.durationSeconds % 60)).padStart(2, '0')} ·{' '}
                    {(track.fileSizeBytes / (1024 * 1024)).toFixed(1)} MB
                  </div>
                </td>
                <td className="px-2 truncate text-neutral-800 dark:text-[#DCE2EA]">{title}</td>
                <td className="px-2 truncate text-neutral-700 dark:text-[#B9C1CC]">{artist}</td>
                <td className="px-2 truncate text-neutral-600 dark:text-[#8E97A4]">{album}</td>
                <td className="px-2 truncate" title={tooltipText}>
                  <span
                    className={`inline-flex items-center gap-1.5 font-medium ${confidenceColorClass(
                      track.confidence.level,
                    )}`}
                  >
                    <ConfidenceIcon level={track.confidence.level} />
                    {track.confidence.level === 'Unidentified' ? (
                      <span>Unidentified</span>
                    ) : (
                      <span className="truncate">
                        <span className="font-mono-tabular">{track.confidence.overallPercentage}%</span>
                        <span className="opacity-70 mx-1">·</span>
                        <span>{confidenceLabel(track.confidence.level)}</span>
                      </span>
                    )}
                  </span>
                </td>
                <td className="px-2 truncate">
                  <span className={`truncate block text-[12px] ${matchClass}`}>
                    {track.mismatch.filenameStatus}
                  </span>
                </td>
                <td className="px-2 truncate text-[12px] text-neutral-600 dark:text-[#8E97A4]">
                  {statusLabel}
                </td>
              </tr>
            );
          })}
          {bottomSpacer > 0 && (
            <tr aria-hidden="true" style={{ height: bottomSpacer }}>
              <td colSpan={9} />
            </tr>
          )}
        </tbody>
      </table>
    </div>
  );
};
