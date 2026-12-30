import React, { useState } from 'react';
import { Check, Upload, ShieldAlert } from 'lucide-react';
import { getFormatCapability } from '../engine/formats';
import type { TrackRecord } from '../engine/types';
import { ArtworkThumb } from './ArtworkThumb';

interface ArtworkViewProps {
  tracks: readonly TrackRecord[];
  onEmbedCoverArt: (trackId: string, imageUrl: string) => void;
}

export const ArtworkView: React.FC<ArtworkViewProps> = ({ tracks, onEmbedCoverArt }) => {
  const [filterMode, setFilterMode] = useState<'missing' | 'all'>('missing');

  const visibleTracks =
    filterMode === 'missing'
      ? tracks.filter((t) => !t.originalMetadata.hasArtwork)
      : tracks;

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
            Missing Artwork ({tracks.filter((t) => !t.originalMetadata.hasArtwork).length})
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

      <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
        {visibleTracks.slice(0, 48).map((track) => {
          const cap = getFormatCapability(track.format);
          const candidateArt = track.proposedMetadata?.artworkUrl;
          const existingArt = track.originalMetadata.artworkUrl;
          const isUncertain =
            track.confidence.level === 'Low' ||
            track.confidence.level === 'Medium' ||
            track.confidence.level === 'Unidentified';

          return (
            <div
              key={track.id}
              className="p-4 rounded bg-white dark:bg-[#16191D] border border-neutral-200 dark:border-[#252A32] flex gap-3.5"
            >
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
