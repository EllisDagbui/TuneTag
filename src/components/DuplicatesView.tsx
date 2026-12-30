import React from 'react';
import { CheckCircle2, Trash2, RotateCcw } from 'lucide-react';
import { detectDuplicates } from '../engine/organizer';
import type { TrackRecord } from '../engine/types';
import { ArtworkThumb } from './ArtworkThumb';

interface DuplicatesViewProps {
  tracks: readonly TrackRecord[];
  onToggleDuplicateRemoval: (trackId: string) => void;
  onMarkLowerQualityInGroup: (keepTrackId: string, removeTrackIds: string[]) => void;
}

export const DuplicatesView: React.FC<DuplicatesViewProps> = ({
  tracks,
  onToggleDuplicateRemoval,
  onMarkLowerQualityInGroup,
}) => {
  const groups = detectDuplicates(tracks);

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
                <div className="px-4 py-2.5 bg-neutral-50 dark:bg-[#1A1E24] border-b border-neutral-200 dark:border-[#252A32] flex items-center justify-between gap-3">
                  <div className="text-[12.5px]">
                    <span className="font-semibold text-neutral-900 dark:text-[#EEF1F5]">
                      {best.proposedMetadata?.artist || best.originalMetadata.artist || 'Unknown'} —{' '}
                      {best.proposedMetadata?.title || best.originalMetadata.title || best.fileName}
                    </span>
                    <span className="text-neutral-500 dark:text-[#7E8794] ml-2">
                      · {group.matchReason}
                    </span>
                  </div>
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

                <table className="w-full text-left border-collapse text-[12px]">
                  <tbody className="divide-y divide-neutral-200/70 dark:divide-[#20252E]">
                    {group.tracks.map((trk, idx) => (
                      <tr
                        key={trk.id}
                        className={
                          trk.markedDuplicateRemoval
                            ? 'bg-rose-500/5 opacity-70'
                            : undefined
                        }
                      >
                        <td className="px-4 py-2.5 w-12">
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
                    ))}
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
