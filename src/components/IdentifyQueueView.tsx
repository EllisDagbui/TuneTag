import React from 'react';
import { Play, Pause, Square, RotateCw, WifiOff, KeyRound } from 'lucide-react';
import type { TrackRecord } from '../engine/types';

export interface BatchQueueState {
  active: boolean;
  paused: boolean;
  queueIds: string[];
  completedCount: number;
  succeededCount: number;
  needsReviewCount: number;
  failedCount: number;
  currentFileName: string;
  stageMessage: string;
  logEntries: { id: string; fileName: string; outcome: string; detail: string }[];
}

interface IdentifyQueueViewProps {
  tracks: readonly TrackRecord[];
  selectedIds: ReadonlySet<string>;
  offlineMode: boolean;
  hasAcoustIdKey: boolean;
  batchState: BatchQueueState;
  onStartQueue: (targetIds: string[]) => void;
  onTogglePause: () => void;
  onCancelQueue: () => void;
  onGoToSettings: () => void;
}

export const IdentifyQueueView: React.FC<IdentifyQueueViewProps> = ({
  tracks,
  selectedIds,
  offlineMode,
  hasAcoustIdKey,
  batchState,
  onStartQueue,
  onTogglePause,
  onCancelQueue,
  onGoToSettings,
}) => {
  const unidentifiedIds = tracks
    .filter((t) => t.confidence.level === 'Unidentified')
    .map((t) => t.id);
  const mismatchIds = tracks
    .filter((t) => t.mismatch.hasFilenameMismatch || t.mismatch.hasMetadataMismatch)
    .map((t) => t.id);
  const failedIds = tracks
    .filter((t) => t.status === 'Error' || Boolean(t.lastError))
    .map((t) => t.id);

  const progressPct =
    batchState.queueIds.length > 0
      ? (batchState.completedCount / batchState.queueIds.length) * 100
      : 0;

  return (
    <div className="flex-1 overflow-y-auto p-6 space-y-5 bg-[#F9FAFB] dark:bg-[#111316]">
      <div className="flex flex-wrap items-center justify-between gap-4 border-b border-neutral-200 dark:border-[#242932] pb-4">
        <div>
          <h1 className="text-[19px] font-semibold tracking-tight text-neutral-900 dark:text-[#EEF1F5]">
            Identify Music Queue
          </h1>
          <p className="text-[12.5px] text-neutral-500 dark:text-[#848E9B] mt-0.5">
            Local Chromaprint fingerprinting with rate-limited AcoustID (≤3 req/s), MusicBrainz WS/2 (1 req/s), and SQLite caching.
          </p>
        </div>

        <div className="flex items-center gap-2">
          {!batchState.active ? (
            <button
              type="button"
              onClick={() =>
                onStartQueue(
                  selectedIds.size > 0
                    ? Array.from(selectedIds)
                    : unidentifiedIds.length > 0
                      ? unidentifiedIds
                      : tracks.slice(0, 6).map((t) => t.id),
                )
              }
              className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded text-[12.5px] font-medium bg-[#2563EB] hover:bg-[#1D4ED8] text-white whitespace-nowrap"
            >
              <Play className="w-3.5 h-3.5" />
              <span>
                {selectedIds.size > 0
                  ? `Identify Selected (${selectedIds.size})`
                  : `Identify Unidentified (${unidentifiedIds.length})`}
              </span>
            </button>
          ) : (
            <>
              <button
                type="button"
                onClick={onTogglePause}
                className="inline-flex items-center gap-1.5 px-3 py-2 rounded text-[12.5px] font-medium bg-white dark:bg-[#1E2229] border border-neutral-300 dark:border-[#2E3440]"
              >
                {batchState.paused ? (
                  <>
                    <Play className="w-3.5 h-3.5" /> Resume
                  </>
                ) : (
                  <>
                    <Pause className="w-3.5 h-3.5" /> Pause
                  </>
                )}
              </button>
              <button
                type="button"
                onClick={onCancelQueue}
                className="inline-flex items-center gap-1.5 px-3 py-2 rounded text-[12.5px] font-medium text-rose-600 dark:text-rose-400 bg-rose-500/10 border border-rose-500/25"
              >
                <Square className="w-3.5 h-3.5" /> Cancel
              </button>
            </>
          )}
        </div>
      </div>

      {offlineMode && (
        <div className="p-3.5 rounded bg-amber-500/10 border border-amber-500/25 text-amber-800 dark:text-amber-200 text-[12.5px] flex items-start gap-2.5">
          <WifiOff className="w-4 h-4 shrink-0 mt-0.5" />
          <div>
            <div className="font-semibold">Internet connection required for new identifications</div>
            <div className="opacity-90 mt-0.5">
              Offline Mode is active. Tracks with previously cached fingerprints in SQLite will still resolve locally, while uncached audio files are preserved safely without inventing matches.
            </div>
          </div>
        </div>
      )}

      {!hasAcoustIdKey && !offlineMode && (
        <div className="p-3.5 rounded bg-neutral-100 dark:bg-[#181C22] border border-neutral-300 dark:border-[#2A303B] text-[12.5px] flex items-center justify-between gap-4">
          <div className="flex items-start gap-2.5 text-neutral-700 dark:text-[#B9C2CE]">
            <KeyRound className="w-4 h-4 shrink-0 mt-0.5 text-[#3B82F6]" />
            <div>
              <span className="font-medium text-neutral-900 dark:text-[#EEF1F5]">
                AcoustID API Key recommended:{' '}
              </span>
              In the Windows desktop app, register a free key at acoustid.org/new-application and enter it in Settings. Local cached fingerprints work immediately.
            </div>
          </div>
          <button
            type="button"
            onClick={onGoToSettings}
            className="px-3 py-1.5 rounded text-[12px] bg-white dark:bg-[#222731] border border-neutral-300 dark:border-[#323946] whitespace-nowrap shrink-0"
          >
            Open Settings
          </button>
        </div>
      )}

      {/* Quick Batch Queue Triggers */}
      <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
        <div className="p-4 rounded bg-white dark:bg-[#16191D] border border-neutral-200 dark:border-[#252A32] flex items-center justify-between gap-3">
          <div>
            <div className="text-[13px] font-medium text-neutral-900 dark:text-[#E8ECF1]">
              Unidentified Songs
            </div>
            <div className="text-[11.5px] font-mono-tabular text-neutral-500 dark:text-[#7E8794] mt-0.5">
              {unidentifiedIds.length} track(s) waiting
            </div>
          </div>
          <button
            type="button"
            disabled={batchState.active || unidentifiedIds.length === 0}
            onClick={() => onStartQueue(unidentifiedIds)}
            className="px-3 py-1.5 rounded text-[12px] bg-neutral-100 dark:bg-[#1F242C] hover:bg-neutral-200 dark:hover:bg-[#282E38] border border-neutral-300 dark:border-[#303744] disabled:opacity-40 whitespace-nowrap"
          >
            Queue Batch
          </button>
        </div>

        <div className="p-4 rounded bg-white dark:bg-[#16191D] border border-neutral-200 dark:border-[#252A32] flex items-center justify-between gap-3">
          <div>
            <div className="text-[13px] font-medium text-neutral-900 dark:text-[#E8ECF1]">
              Re-check Mismatches
            </div>
            <div className="text-[11.5px] font-mono-tabular text-neutral-500 dark:text-[#7E8794] mt-0.5">
              {mismatchIds.length} track(s) flagged
            </div>
          </div>
          <button
            type="button"
            disabled={batchState.active || mismatchIds.length === 0}
            onClick={() => onStartQueue(mismatchIds)}
            className="px-3 py-1.5 rounded text-[12px] bg-neutral-100 dark:bg-[#1F242C] hover:bg-neutral-200 dark:hover:bg-[#282E38] border border-neutral-300 dark:border-[#303744] disabled:opacity-40 whitespace-nowrap"
          >
            Re-verify
          </button>
        </div>

        <div className="p-4 rounded bg-white dark:bg-[#16191D] border border-neutral-200 dark:border-[#252A32] flex items-center justify-between gap-3">
          <div>
            <div className="text-[13px] font-medium text-neutral-900 dark:text-[#E8ECF1]">
              Retry Failed Lookups
            </div>
            <div className="text-[11.5px] font-mono-tabular text-neutral-500 dark:text-[#7E8794] mt-0.5">
              {failedIds.length} track(s) with errors
            </div>
          </div>
          <button
            type="button"
            disabled={batchState.active || failedIds.length === 0}
            onClick={() => onStartQueue(failedIds)}
            className="inline-flex items-center gap-1 px-3 py-1.5 rounded text-[12px] bg-neutral-100 dark:bg-[#1F242C] hover:bg-neutral-200 dark:hover:bg-[#282E38] border border-neutral-300 dark:border-[#303744] disabled:opacity-40 whitespace-nowrap"
          >
            <RotateCw className="w-3 h-3" /> Retry
          </button>
        </div>
      </div>

      {/* Live Queue Progress & Activity Table */}
      <section className="border border-neutral-200 dark:border-[#252A32] rounded bg-white dark:bg-[#16191D] overflow-hidden">
        <div className="p-4 border-b border-neutral-200 dark:border-[#252A32]">
          <div className="flex items-center justify-between text-[12.5px] mb-2">
            <span className="font-medium text-neutral-900 dark:text-[#E8ECF1]">
              {batchState.active
                ? `${batchState.paused ? 'Paused' : batchState.stageMessage} — ${batchState.currentFileName}`
                : batchState.completedCount > 0
                  ? `Last batch completed (${batchState.completedCount}/${batchState.queueIds.length})`
                  : 'Queue idle — select a batch above to begin Chromaprint identification'}
            </span>
            <span className="font-mono-tabular text-neutral-500 dark:text-[#848E9B]">
              {batchState.completedCount} / {batchState.queueIds.length} · {Math.round(progressPct)}%
            </span>
          </div>
          <div className="h-2 w-full rounded bg-neutral-200 dark:bg-[#222731] overflow-hidden">
            <div
              className={`h-full transition-all duration-150 ${
                batchState.paused ? 'bg-amber-500' : 'bg-[#3B82F6]'
              }`}
              style={{ width: `${progressPct}%` }}
            />
          </div>
          <div className="flex items-center gap-6 mt-2.5 text-[11.5px] font-mono-tabular text-neutral-500 dark:text-[#848E9B]">
            <span>Matched: {batchState.succeededCount}</span>
            <span>Needs Review: {batchState.needsReviewCount}</span>
            <span>Errors / Unmatched: {batchState.failedCount}</span>
          </div>
        </div>

        <div className="max-h-[340px] overflow-y-auto">
          {batchState.logEntries.length === 0 ? (
            <div className="p-6 text-center text-[12.5px] text-neutral-500 dark:text-[#7E8794]">
              Processed tracks will appear here with their fingerprint source (SQLite cache vs. AcoustID/MusicBrainz) and confidence result.
            </div>
          ) : (
            <table className="w-full text-left border-collapse text-[12px]">
              <thead className="sticky top-0 bg-neutral-50 dark:bg-[#191D23] border-b border-neutral-200 dark:border-[#252A32] text-[11px] font-semibold text-neutral-500 dark:text-[#848E9B]">
                <tr className="h-8">
                  <th className="px-4 w-[30%]">Filename</th>
                  <th className="px-4 w-[20%]">Outcome</th>
                  <th className="px-4">Pipeline Detail</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-neutral-200/70 dark:divide-[#1F242C]">
                {batchState.logEntries.map((entry) => (
                  <tr key={entry.id}>
                    <td className="px-4 py-2 font-medium text-neutral-900 dark:text-[#E6EAEF]">
                      {entry.fileName}
                    </td>
                    <td className="px-4 py-2 text-neutral-700 dark:text-[#B9C1CC]">
                      {entry.outcome}
                    </td>
                    <td className="px-4 py-2 text-neutral-500 dark:text-[#8892A0]">
                      {entry.detail}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>
      </section>
    </div>
  );
};
