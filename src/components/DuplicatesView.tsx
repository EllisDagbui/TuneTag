import React, { useMemo, useState } from 'react';
import { CheckCircle2, Trash2, RotateCcw, FolderX } from 'lucide-react';
import { detectDuplicates } from '../engine/organizer';
import type { TrackRecord } from '../engine/types';
import { ArtworkThumb } from './ArtworkThumb';

interface DuplicatesViewProps {
  tracks: readonly TrackRecord[];
  onToggleDuplicateRemoval: (trackId: string) => void;
  onMarkLowerQualityInGroup: (keepTrackId: string, removeTrackIds: string[]) => void;
  onMarkDuplicatesBatch: (trackIds: string[], marked: boolean) => void;
  onRemoveDuplicatesFromLibrary: (trackIds: string[]) => void;
}

export const DuplicatesView: React.FC<DuplicatesViewProps> = ({
  tracks,
  onToggleDuplicateRemoval,
  onMarkLowerQualityInGroup,
  onMarkDuplicatesBatch,
  onRemoveDuplicatesFromLibrary,
}) => {
  const groups = useMemo(() => detectDuplicates(tracks), [tracks]);
  const [selectedIds, setSelectedIds] = useState<Set<string>>(() => new Set());

  const allGroupTrackIds = useMemo(() => {
    const ids = new Set<string>();
    for (const group of groups) {
      for (const trk of group.tracks) {
        ids.add(trk.id);
      }
    }
    return ids;
  }, [groups]);

  // Keep selected count accurate if tracks are removed
  const activeSelectedIds = useMemo(
    () => Array.from(selectedIds).filter((id) => allGroupTrackIds.has(id)),
    [selectedIds, allGroupTrackIds],
  );
  const selectedCount = activeSelectedIds.length;

  const toggleSelect = (trackId: string) => {
    setSelectedIds((prev) => {
      const next = new Set(prev);
      if (next.has(trackId)) {
        next.delete(trackId);
      } else {
        next.add(trackId);
      }
      return next;
    });
  };

  const selectLowerQualityAll = () => {
    const next = new Set<string>();
    for (const group of groups) {
      for (const trk of group.tracks.slice(1)) {
        next.add(trk.id);
      }
    }
    setSelectedIds(next);
  };

  const selectGroupDuplicates = (duplicateIds: string[]) => {
    setSelectedIds((prev) => {
      const next = new Set(prev);
      for (const id of duplicateIds) {
        next.add(id);
      }
      return next;
    });
  };

  const selectAll = () => {
    setSelectedIds(new Set(allGroupTrackIds));
  };

  const clearSelection = () => {
    setSelectedIds(new Set());
  };

  const handleRemoveSelected = () => {
    if (selectedCount === 0) return;
    onRemoveDuplicatesFromLibrary(activeSelectedIds);
    setSelectedIds(new Set());
  };

  return (
    <div className="flex-1 overflow-y-auto p-6 space-y-5 bg-[#F9FAFB] dark:bg-[#111316]">
      <div className="flex items-end justify-between gap-4 border-b border-neutral-200 dark:border-[#242932] pb-4">
        <div>
          <h1 className="text-[19px] font-semibold tracking-tight text-neutral-900 dark:text-[#EEF1F5]">
            Duplicate Files
          </h1>
          <p className="text-[12.5px] text-neutral-500 dark:text-[#848E9B] mt-0.5">
            Detected by matching Chromaprint acoustic fingerprints and normalized Artist/Title/Duration signatures. Highest bitrate/lossless copy is ranked first.
          </p>
        </div>
        <span className="font-mono-tabular text-[12.5px] text-neutral-500 dark:text-[#848E9B]">
          {groups.length} duplicate group(s)
        </span>
      </div>

      {groups.length > 0 && (
        <div className="flex flex-wrap items-center justify-between gap-3 px-3.5 py-2.5 rounded border border-neutral-200 dark:border-[#252A32] bg-white dark:bg-[#16191D]">
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={selectLowerQualityAll}
              className="px-2.5 py-1 rounded text-[12px] bg-neutral-100 dark:bg-[#222731] hover:bg-neutral-200 dark:hover:bg-[#2A303D] border border-neutral-300 dark:border-[#323946] text-neutral-800 dark:text-[#DCE2EA]"
            >
              Select Lower Quality
            </button>
            <button
              type="button"
              onClick={selectAll}
              className="px-2.5 py-1 rounded text-[12px] bg-neutral-100 dark:bg-[#222731] hover:bg-neutral-200 dark:hover:bg-[#2A303D] border border-neutral-300 dark:border-[#323946] text-neutral-800 dark:text-[#DCE2EA]"
            >
              Select All
            </button>
            <button
              type="button"
              onClick={clearSelection}
              disabled={selectedCount === 0}
              className="px-2.5 py-1 rounded text-[12px] bg-neutral-100 dark:bg-[#222731] hover:bg-neutral-200 dark:hover:bg-[#2A303D] border border-neutral-300 dark:border-[#323946] text-neutral-800 dark:text-[#DCE2EA] disabled:opacity-40 disabled:cursor-not-allowed"
            >
              Clear
            </button>

            <span className="h-5 w-px bg-neutral-200 dark:bg-[#282E38] mx-1 hidden sm:inline-block" />

            <button
              type="button"
              disabled={selectedCount === 0}
              onClick={() => onMarkDuplicatesBatch(activeSelectedIds, true)}
              className="inline-flex items-center gap-1 px-2.5 py-1 rounded text-[12px] border border-amber-500/30 bg-amber-500/10 text-amber-700 dark:text-amber-300 hover:bg-amber-500/15 disabled:opacity-40 disabled:cursor-not-allowed"
            >
              <Trash2 className="w-3 h-3" />
              Mark Duplicate{selectedCount > 0 ? ` (${selectedCount})` : ''}
            </button>
            <button
              type="button"
              disabled={selectedCount === 0}
              onClick={() => onMarkDuplicatesBatch(activeSelectedIds, false)}
              className="inline-flex items-center gap-1 px-2.5 py-1 rounded text-[12px] border border-emerald-500/30 bg-emerald-500/10 text-emerald-700 dark:text-emerald-300 hover:bg-emerald-500/15 disabled:opacity-40 disabled:cursor-not-allowed"
            >
              <RotateCcw className="w-3 h-3" />
              Keep Selected{selectedCount > 0 ? ` (${selectedCount})` : ''}
            </button>
            <button
              type="button"
              disabled={selectedCount === 0}
              onClick={handleRemoveSelected}
              className="inline-flex items-center gap-1 px-2.5 py-1 rounded text-[12px] border border-rose-500/30 bg-rose-500/10 text-rose-700 dark:text-rose-300 hover:bg-rose-500/15 disabled:opacity-40 disabled:cursor-not-allowed"
            >
              <FolderX className="w-3 h-3" />
              Remove from Library{selectedCount > 0 ? ` (${selectedCount})` : ''}
            </button>
          </div>
          <span className="font-mono-tabular text-[11.5px] text-neutral-500 dark:text-[#848E9B]">
            {selectedCount} selected
          </span>
        </div>
      )}

      {groups.length === 0 ? (
        <div className="p-12 text-center border border-neutral-200 dark:border-[#252A32] rounded bg-white dark:bg-[#16191D] text-neutral-500 dark:text-[#7E8794]">
          <CheckCircle2 className="w-7 h-7 mx-auto mb-2 text-emerald-500" />
          <p className="text-[13.5px] font-medium text-neutral-800 dark:text-[#D5DCE4]">
            No duplicate tracks detected
          </p>
        </div>
      ) : (
        <div className="space-y-4">
          {groups.map((group) => {
            const best = group.tracks[0];
            const others = group.tracks.slice(1);
            return (
              <section
                key={group.groupKey}
                className="border border-neutral-200 dark:border-[#252A32] rounded bg-white dark:bg-[#16191D] overflow-hidden"
              >
                <div className="px-4 py-2.5 bg-neutral-50 dark:bg-[#1A1E24] border-b border-neutral-200 dark:border-[#252A32] flex flex-wrap items-center justify-between gap-3">
                  <div className="text-[12.5px]">
                    <span className="font-semibold text-neutral-900 dark:text-[#EEF1F5]">
                      {best.proposedMetadata?.artist || best.originalMetadata.artist || 'Unknown'} —{' '}
                      {best.proposedMetadata?.title || best.originalMetadata.title || best.fileName}
                    </span>
                    <span className="text-neutral-500 dark:text-[#7E8794] ml-2">
                      · {group.matchReason}
                    </span>
                  </div>
                  <div className="flex items-center gap-2">
                    <button
                      type="button"
                      onClick={() => selectGroupDuplicates(others.map((o) => o.id))}
                      className="px-2.5 py-1 rounded text-[12px] bg-white dark:bg-[#222731] hover:bg-neutral-100 dark:hover:bg-[#2A303D] border border-neutral-300 dark:border-[#323946] whitespace-nowrap"
                    >
                      Select Duplicates
                    </button>
                    <button
                      type="button"
                      onClick={() =>
                        onMarkLowerQualityInGroup(
                          best.id,
                          others.map((o) => o.id),
                        )
                      }
                      className="px-2.5 py-1 rounded text-[12px] bg-white dark:bg-[#222731] hover:bg-neutral-100 dark:hover:bg-[#2A303D] border border-neutral-300 dark:border-[#323946] whitespace-nowrap"
                    >
                      Keep Highest Quality ({best.format} {best.bitrateKbps} kbps)
                    </button>
                  </div>
                </div>

                <table className="w-full text-left border-collapse text-[12px]">
                  <tbody className="divide-y divide-neutral-200/70 dark:divide-[#20252E]">
                    {group.tracks.map((trk, idx) => {
                      const isChecked = selectedIds.has(trk.id);
                      return (
                        <tr
                          key={trk.id}
                          className={
                            trk.markedDuplicateRemoval
                              ? 'bg-rose-500/5 opacity-75'
                              : isChecked
                                ? 'bg-blue-500/5'
                                : undefined
                          }
                        >
                          <td className="pl-4 pr-1 py-2.5 w-8">
                            <input
                              type="checkbox"
                              checked={isChecked}
                              onChange={() => toggleSelect(trk.id)}
                              aria-label={`Select ${trk.fileName}`}
                              className="w-4 h-4 rounded border-neutral-300 dark:border-[#38404E] bg-white dark:bg-[#16191D] accent-[#2563EB] cursor-pointer"
                            />
                          </td>
                          <td className="px-3 py-2.5 w-12">
                            <ArtworkThumb
                              src={trk.originalMetadata.artworkUrl || trk.proposedMetadata?.artworkUrl}
                              alt={trk.fileName}
                              size="sm"
                            />
                          </td>
                          <td className="px-2 py-2.5">
                            <div className="font-medium text-neutral-900 dark:text-[#E6EAEF]">
                              {trk.fileName}
                              {idx === 0 && (
                                <span className="ml-2 text-[11px] font-medium text-emerald-600 dark:text-emerald-400">
                                  Recommended Keep
                                </span>
                              )}
                            </div>
                            <div className="text-[11px] font-mono-tabular text-neutral-500 dark:text-[#788290]">
                              {trk.filePath}
                            </div>
                          </td>
                          <td className="px-3 py-2.5 font-mono-tabular text-neutral-700 dark:text-[#B9C1CC] whitespace-nowrap">
                            {trk.format} · {trk.bitrateKbps} kbps · {(trk.fileSizeBytes / (1024 * 1024)).toFixed(2)} MB
                          </td>
                          <td className="px-4 py-2.5 text-right whitespace-nowrap">
                            <button
                              type="button"
                              onClick={() => onToggleDuplicateRemoval(trk.id)}
                              className={`inline-flex items-center gap-1 px-2.5 py-1 rounded text-[11.5px] border ${
                                trk.markedDuplicateRemoval
                                  ? 'text-emerald-700 dark:text-emerald-300 border-emerald-500/30 bg-emerald-500/10'
                                  : 'text-rose-700 dark:text-rose-300 border-rose-500/25 bg-rose-500/8 hover:bg-rose-500/15'
                              }`}
                            >
                              {trk.markedDuplicateRemoval ? (
                                <>
                                  <RotateCcw className="w-3 h-3" /> Keep Copy
                                </>
                              ) : (
                                <>
                                  <Trash2 className="w-3 h-3" /> Mark Duplicate
                                </>
                              )}
                            </button>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </section>
            );
          })}
        </div>
      )}
    </div>
  );
};
