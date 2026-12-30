import React, { useMemo, useState } from 'react';
import { Check, Upload, ShieldAlert } from 'lucide-react';
import { getFormatCapability } from '../engine/formats';
import type { TrackRecord } from '../engine/types';
import { ArtworkThumb } from './ArtworkThumb';

interface ArtworkViewProps {
  tracks: readonly TrackRecord[];
  onEmbedCoverArt: (trackId: string, imageUrl: string) => void;
  onEmbedCoverArtBatch: (items: { trackId: string; imageUrl: string }[]) => void;
}

export const ArtworkView: React.FC<ArtworkViewProps> = ({
  tracks,
  onEmbedCoverArt,
  onEmbedCoverArtBatch,
}) => {
  const [filterMode, setFilterMode] = useState<'missing' | 'all'>('missing');
  const [selectedIds, setSelectedIds] = useState<Set<string>>(() => new Set());

  const missingTracks = useMemo(
    () => tracks.filter((t) => !t.originalMetadata.hasArtwork),
    [tracks],
  );
  const visibleTracks = filterMode === 'missing' ? missingTracks : tracks;
  const renderedTracks = visibleTracks.slice(0, 48);

  const trackById = useMemo(() => new Map(tracks.map((t) => [t.id, t])), [tracks]);

  const activeSelectedTracks = useMemo(
    () =>
      Array.from(selectedIds)
        .map((id) => trackById.get(id))
        .filter((t): t is TrackRecord => Boolean(t)),
    [selectedIds, trackById],
  );
  const selectedCount = activeSelectedTracks.length;

  const readyToEmbedItems = useMemo(
    () =>
      activeSelectedTracks
        .filter((t) => {
          const cap = getFormatCapability(t.format);
          return cap.supportsEmbeddedArtwork && Boolean(t.proposedMetadata?.artworkUrl);
        })
        .map((t) => ({
          trackId: t.id,
          imageUrl: t.proposedMetadata!.artworkUrl!,
        })),
    [activeSelectedTracks],
  );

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

  const selectMissing = () => {
    setSelectedIds(new Set(missingTracks.map((t) => t.id)));
  };

  const selectAllVisible = () => {
    setSelectedIds(new Set(renderedTracks.map((t) => t.id)));
  };

  const clearSelection = () => {
    setSelectedIds(new Set());
  };

  const handleBatchEmbedCandidates = () => {
    if (readyToEmbedItems.length === 0) return;
    onEmbedCoverArtBatch(readyToEmbedItems);
    setSelectedIds(new Set());
  };

  const handleBatchLocalUpload = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file || activeSelectedTracks.length === 0) {
      e.target.value = '';
      return;
    }
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === 'string') {
        const dataUrl = reader.result;
        const items = activeSelectedTracks.map((t) => ({
          trackId: t.id,
          imageUrl: dataUrl,
        }));
        onEmbedCoverArtBatch(items);
        setSelectedIds(new Set());
      }
    };
    reader.readAsDataURL(file);
    e.target.value = '';
  };

  const handleLocalUpload = (trackId: string, e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === 'string') {
        onEmbedCoverArt(trackId, reader.result);
      }
    };
    reader.readAsDataURL(file);
    e.target.value = '';
  };

  return (
    <div className="flex-1 overflow-y-auto p-6 space-y-5 bg-[#F9FAFB] dark:bg-[#111316]">
      <div className="flex flex-wrap items-end justify-between gap-4 border-b border-neutral-200 dark:border-[#242932] pb-4">
        <div>
          <h1 className="text-[19px] font-semibold tracking-tight text-neutral-900 dark:text-[#EEF1F5]">
            Album Artwork Manager
          </h1>
          <p className="text-[12.5px] text-neutral-500 dark:text-[#848E9B] mt-0.5">
            Preview Cover Art Archive releases or embed local images. Uncertain album matches always require explicit approval before embedding.
          </p>
        </div>

        <div className="flex items-center gap-1 p-1 rounded bg-neutral-200/70 dark:bg-[#1A1E24] border border-neutral-300 dark:border-[#282E38]">
          <button
            type="button"
            onClick={() => setFilterMode('missing')}
            className={`px-3 py-1 rounded text-[12px] font-medium transition-colors ${
              filterMode === 'missing'
                ? 'bg-white dark:bg-[#272D37] text-neutral-950 dark:text-white'
                : 'text-neutral-600 dark:text-[#8F99A6]'
            }`}
          >
            Missing Artwork ({missingTracks.length})
          </button>
          <button
            type="button"
            onClick={() => setFilterMode('all')}
            className={`px-3 py-1 rounded text-[12px] font-medium transition-colors ${
              filterMode === 'all'
                ? 'bg-white dark:bg-[#272D37] text-neutral-950 dark:text-white'
                : 'text-neutral-600 dark:text-[#8F99A6]'
            }`}
          >
            All Tracks ({tracks.length})
          </button>
        </div>
      </div>

      {/* Batch Selection & Actions Toolbar */}
      <div className="flex flex-wrap items-center justify-between gap-3 px-3.5 py-2.5 rounded border border-neutral-200 dark:border-[#252A32] bg-white dark:bg-[#16191D]">
        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={selectMissing}
            className="px-2.5 py-1 rounded text-[12px] bg-neutral-100 dark:bg-[#222731] hover:bg-neutral-200 dark:hover:bg-[#2A303D] border border-neutral-300 dark:border-[#323946] text-neutral-800 dark:text-[#DCE2EA]"
          >
            Select Missing
          </button>
          <button
            type="button"
            onClick={selectAllVisible}
            className="px-2.5 py-1 rounded text-[12px] bg-neutral-100 dark:bg-[#222731] hover:bg-neutral-200 dark:hover:bg-[#2A303D] border border-neutral-300 dark:border-[#323946] text-neutral-800 dark:text-[#DCE2EA]"
          >
            Select All Visible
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
            onClick={handleBatchEmbedCandidates}
            disabled={readyToEmbedItems.length === 0}
            className="inline-flex items-center gap-1 px-2.5 py-1 rounded text-[12px] font-medium bg-[#2563EB] hover:bg-[#1D4ED8] text-white disabled:opacity-40 disabled:cursor-not-allowed"
          >
            <Check className="w-3 h-3" />
            Embed Cover for Selected{readyToEmbedItems.length > 0 ? ` (${readyToEmbedItems.length})` : ''}
          </button>

          <label
            className={`inline-flex items-center gap-1 px-2.5 py-1 rounded text-[12px] border border-neutral-300 dark:border-[#323946] ${
              selectedCount === 0
                ? 'bg-neutral-100 dark:bg-[#1E2229] text-neutral-400 dark:text-[#66707E] opacity-50 cursor-not-allowed'
                : 'bg-neutral-100 dark:bg-[#222731] hover:bg-neutral-200 dark:hover:bg-[#2A303D] text-neutral-800 dark:text-[#DCE2EA] cursor-pointer'
            }`}
          >
            <Upload className="w-3 h-3" />
            <span>Apply Local Image{selectedCount > 0 ? ` (${selectedCount})` : ''}</span>
            <input
              type="file"
              accept="image/*"
              disabled={selectedCount === 0}
              onChange={handleBatchLocalUpload}
              className="sr-only"
            />
          </label>
        </div>
        <span className="font-mono-tabular text-[11.5px] text-neutral-500 dark:text-[#848E9B]">
          {selectedCount} selected
        </span>
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
        {renderedTracks.map((track) => {
          const cap = getFormatCapability(track.format);
          const candidateArt = track.proposedMetadata?.artworkUrl;
          const existingArt = track.originalMetadata.artworkUrl;
          const isChecked = selectedIds.has(track.id);
          const isUncertain =
            track.confidence.level === 'Low' ||
            track.confidence.level === 'Medium' ||
            track.confidence.level === 'Unidentified';

          return (
            <div
              key={track.id}
              className={`p-4 rounded bg-white dark:bg-[#16191D] border flex gap-3 ${
                isChecked
                  ? 'border-[#2563EB]/70 bg-blue-500/[0.03]'
                  : 'border-neutral-200 dark:border-[#252A32]'
              }`}
            >
              <div className="pt-0.5">
                <input
                  type="checkbox"
                  checked={isChecked}
                  onChange={() => toggleSelect(track.id)}
                  aria-label={`Select ${track.fileName}`}
                  className="w-4 h-4 rounded border-neutral-300 dark:border-[#38404E] bg-white dark:bg-[#16191D] accent-[#2563EB] cursor-pointer"
                />
              </div>
              <ArtworkThumb
                src={existingArt || candidateArt}
                alt={track.proposedMetadata?.album || track.fileName}
                size="lg"
              />
              <div className="min-w-0 flex-1 flex flex-col justify-between">
                <div>
                  <div className="text-[13px] font-semibold text-neutral-900 dark:text-[#EEF1F5] truncate">
                    {track.proposedMetadata?.album || track.originalMetadata.album || 'Unknown Album'}
                  </div>
                  <div className="text-[12px] text-neutral-600 dark:text-[#96A0AD] truncate">
                    {track.proposedMetadata?.artist || track.originalMetadata.artist || 'Unknown Artist'}
                  </div>
                  <div className="text-[11px] font-mono-tabular text-neutral-500 dark:text-[#727C8A] truncate mt-0.5">
                    {track.fileName} · {track.format}
                  </div>
                  <div className="text-[11.5px] mt-1.5">
                    {track.originalMetadata.hasArtwork ? (
                      <span className="text-emerald-600 dark:text-emerald-400">
                        Artwork embedded
                      </span>
                    ) : candidateArt ? (
                      <span className={isUncertain ? 'text-amber-600 dark:text-amber-400' : 'text-[#3B82F6]'}>
                        {isUncertain
                          ? 'Uncertain match — approve manually'
                          : 'Cover Art Archive ready'}
                      </span>
                    ) : (
                      <span className="text-neutral-500 dark:text-[#7E8794]">
                        No release cover found
                      </span>
                    )}
                  </div>
                </div>

                <div className="pt-2.5 flex flex-wrap items-center gap-2">
                  {!cap.supportsEmbeddedArtwork ? (
                    <span className="inline-flex items-center gap-1 text-[11px] text-amber-600 dark:text-amber-400">
                      <ShieldAlert className="w-3.5 h-3.5" /> {track.format} does not embed cover art
                    </span>
                  ) : (
                    <>
                      {candidateArt && (
                        <button
                          type="button"
                          onClick={() => onEmbedCoverArt(track.id, candidateArt)}
                          className="inline-flex items-center gap-1 px-2.5 py-1 rounded text-[11.5px] font-medium bg-[#2563EB] hover:bg-[#1D4ED8] text-white"
                        >
                          <Check className="w-3 h-3" />
                          {track.originalMetadata.hasArtwork ? 'Replace Art' : 'Embed Cover'}
                        </button>
                      )}
                      <label className="inline-flex items-center gap-1 px-2.5 py-1 rounded text-[11.5px] bg-neutral-100 dark:bg-[#1E2229] hover:bg-neutral-200 dark:hover:bg-[#272D36] border border-neutral-300 dark:border-[#2E3440] cursor-pointer">
                        <Upload className="w-3 h-3" />
                        <span>Local Image</span>
                        <input
                          type="file"
                          accept="image/*"
                          onChange={(e) => handleLocalUpload(track.id, e)}
                          className="sr-only"
                        />
                      </label>
                    </>
                  )}
                </div>
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
};
