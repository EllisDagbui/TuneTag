import React, { useEffect, useState } from 'react';
import {
  AlertTriangle,
  Check,
  Edit3,
  Info,
  RefreshCw,
  SkipForward,
  ShieldAlert,
  Upload,
} from 'lucide-react';
import { getFormatCapability } from '../engine/formats';
import type { AudioMetadataSnapshot, TrackRecord } from '../engine/types';
import { ArtworkThumb } from './ArtworkThumb';

interface TrackInspectorProps {
  track: TrackRecord | null;
  offlineMode: boolean;
  onSelectCandidate: (trackId: string, candidateIndex: number) => void;
  onApplyProposed: (trackId: string) => void;
  onSkipTrack: (trackId: string) => void;
  onIdentifySingle: (trackId: string) => void;
  onSaveManualMetadata: (trackId: string, edited: AudioMetadataSnapshot) => void;
  onUploadCustomArtwork: (trackId: string, dataUrl: string) => void;
}

export const TrackInspector: React.FC<TrackInspectorProps> = ({
  track,
  offlineMode,
  onSelectCandidate,
  onApplyProposed,
  onSkipTrack,
  onIdentifySingle,
  onSaveManualMetadata,
  onUploadCustomArtwork,
}) => {
  const [editingManual, setEditingManual] = useState(false);
  const [showEvidence, setShowEvidence] = useState(false);
  const [draft, setDraft] = useState<AudioMetadataSnapshot | null>(null);

  useEffect(() => {
    setEditingManual(false);
    setShowEvidence(false);
    if (track) {
      setDraft({ ...(track.proposedMetadata ?? track.originalMetadata) });
    } else {
      setDraft(null);
    }
  }, [track?.id, track?.selectedCandidateIndex]);

  if (!track) {
    return (
      <aside className="w-[356px] shrink-0 bg-white dark:bg-[#16191D] border-l border-neutral-200 dark:border-[#252A32] p-6 flex flex-col justify-center items-center text-center text-neutral-500 dark:text-[#7E8794]">
        <p className="text-[13.5px] font-medium text-neutral-700 dark:text-[#C8D0DA]">
          No track selected
        </p>
        <p className="text-[12px] mt-1">
          Select any music file in the library to compare original tags, review acoustic identification evidence, or edit metadata manually.
        </p>
      </aside>
    );
  }

  const capability = getFormatCapability(track.format);
  const orig = track.originalMetadata;
  const prop = track.proposedMetadata;
  const conf = track.confidence;
  const mis = track.mismatch;

  const canWriteTags = capability.writeSupport !== 'ReadOnly';

  const handleArtFile = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === 'string') {
        onUploadCustomArtwork(track.id, reader.result);
      }
    };
    reader.readAsDataURL(file);
    e.target.value = '';
  };

  return (
    <aside
      aria-label="Track Inspector"
      className="w-[356px] shrink-0 bg-white dark:bg-[#16191D] border-l border-neutral-200 dark:border-[#252A32] flex flex-col overflow-hidden"
    >
      {/* Header summary */}
      <div className="p-4 border-b border-neutral-200 dark:border-[#252A32]">
        <div className="flex items-start gap-3">
          <ArtworkThumb
            src={prop?.artworkUrl || orig.artworkUrl}
            alt={prop?.title || track.fileName}
            size="md"
          />
          <div className="min-w-0 flex-1">
            <h2 className="text-[14px] font-semibold text-neutral-900 dark:text-[#EEF1F5] truncate">
              {track.fileName}
            </h2>
            <p className="text-[11.5px] font-mono-tabular text-neutral-500 dark:text-[#7E8794] mt-0.5">
              {track.format} · {track.bitrateKbps} kbps · {(track.sampleRateHz / 1000).toFixed(1)} kHz ·{' '}
              {(track.fileSizeBytes / (1024 * 1024)).toFixed(2)} MB
            </p>
            <p className="text-[11px] text-neutral-500 dark:text-[#6C7684] truncate mt-0.5" title={track.filePath}>
              {track.filePath}
            </p>
          </div>
        </div>

        {/* Format write limitation notice (WAV / raw AAC) */}
        {capability.writeSupport !== 'Full' && (
          <div className="mt-3 px-2.5 py-2 rounded bg-amber-500/10 border border-amber-500/25 text-[11.5px] text-amber-800 dark:text-amber-300 flex items-start gap-2">
            <ShieldAlert className="w-4 h-4 shrink-0 mt-0.5" />
            <div>
              <span className="font-semibold">
                {capability.writeSupport === 'ReadOnly' ? 'Write not supported' : 'Limited write support'} ({track.format}):{' '}
              </span>
              {capability.notes}
            </div>
          </div>
        )}

        {track.lastError && (
          <div className="mt-2.5 px-2.5 py-2 rounded bg-rose-500/10 border border-rose-500/25 text-[11.5px] text-rose-700 dark:text-rose-300">
            {track.lastError}
          </div>
        )}
      </div>

      {/* Scrollable comparison body */}
      <div className="flex-1 overflow-y-auto p-4 space-y-4 text-[12.5px]">
        {/* Confidence & Evidence Panel */}
        <section>
          <div className="flex items-center justify-between mb-1.5">
            <h3 className="text-[11.5px] font-semibold text-neutral-500 dark:text-[#848E9B]">
              Identification Confidence
            </h3>
            <button
              type="button"
              onClick={() => setShowEvidence((v) => !v)}
              className="text-[11.5px] text-[#3B82F6] hover:underline inline-flex items-center gap-1"
            >
              <Info className="w-3.5 h-3.5" />
              <span>{showEvidence ? 'Hide evidence' : 'Why this score?'}</span>
            </button>
          </div>

          <div className="p-3 rounded bg-neutral-50 dark:bg-[#1B1F26] border border-neutral-200 dark:border-[#292F38]">
            <div className="flex items-baseline justify-between gap-2">
              <span className="font-semibold text-[13.5px] text-neutral-900 dark:text-[#EEF1F5]">
                {conf.summaryLabel}
              </span>
              <span className="font-mono-tabular text-[13.5px] font-semibold text-neutral-900 dark:text-[#EEF1F5]">
                {conf.level === 'Unidentified' ? '—' : `${conf.overallPercentage}%`}
              </span>
            </div>
            <p className="text-[11.5px] text-neutral-600 dark:text-[#96A0AD] mt-1 leading-relaxed">
              {conf.explanation}
            </p>

            {/* Three clearly separated evidence dimensions */}
            {conf.level !== 'Unidentified' && (
              <div className="grid grid-cols-3 gap-2 mt-3 pt-2.5 border-t border-neutral-200 dark:border-[#262C35] text-[11px]">
                <div>
                  <div className="text-neutral-500 dark:text-[#788290]">Fingerprint</div>
                  <div className="font-mono-tabular font-semibold text-neutral-900 dark:text-[#E6EAEF] mt-0.5">
                    {conf.fingerprintConfidenceScore}%
                  </div>
                </div>
                <div>
                  <div className="text-neutral-500 dark:text-[#788290]">MB Metadata</div>
                  <div className="font-mono-tabular font-semibold text-neutral-900 dark:text-[#E6EAEF] mt-0.5">
                    {conf.metadataCompletenessScore}%
                  </div>
                </div>
                <div>
                  <div className="text-neutral-500 dark:text-[#788290]">Tag Agreement</div>
                  <div className="font-mono-tabular font-semibold text-neutral-900 dark:text-[#E6EAEF] mt-0.5">
                    {conf.existingTagAgreementScore}%
                  </div>
                </div>
              </div>
            )}

            {showEvidence && (
              <div className="mt-3 pt-2.5 border-t border-neutral-200 dark:border-[#262C35] space-y-1">
                <div className="text-[11px] text-neutral-500 dark:text-[#7A8491] italic">
                  Internal TuneTag evidence breakdown (not an official AcoustID probability):
                </div>
                <ul className="list-disc pl-4 space-y-1 text-[11.5px] text-neutral-600 dark:text-[#A3ACB8]">
                  {conf.evidenceFactors.map((f, idx) => (
                    <li key={idx}>{f}</li>
                  ))}
                </ul>
              </div>
            )}
          </div>
        </section>

        {/* Mismatch Detection Notice */}
        <section>
          <h3 className="text-[11.5px] font-semibold text-neutral-500 dark:text-[#848E9B] mb-1.5">
            Mismatch Detection
          </h3>
          <div
            className={`p-3 rounded border text-[12px] ${
              mis.hasFilenameMismatch || mis.hasMetadataMismatch
                ? 'bg-rose-500/8 border-rose-500/25 text-rose-800 dark:text-rose-200'
                : mis.isGenericFilename || mis.hasVersionWarning || mis.flags.includes('MultipleCompetingRecordings')
                  ? 'bg-amber-500/8 border-amber-500/25 text-amber-800 dark:text-amber-200'
                  : 'bg-neutral-50 dark:bg-[#1B1F26] border-neutral-200 dark:border-[#292F38] text-neutral-700 dark:text-[#C8D0DA]'
            }`}
          >
            <div className="font-medium flex items-start gap-2">
              {(mis.hasFilenameMismatch || mis.hasMetadataMismatch || mis.isGenericFilename || mis.hasVersionWarning) && (
                <AlertTriangle className="w-4 h-4 shrink-0 mt-0.5" />
              )}
              <span>{mis.primaryNotice}</span>
            </div>
            <div className="mt-1.5 text-[11.5px] opacity-85 space-y-0.5">
              <div>Filename check: {mis.filenameStatus}</div>
              <div>Metadata check: {mis.metadataStatus}</div>
              {mis.details.map((d, i) => (
                <div key={i} className="pt-0.5">
                  · {d}
                </div>
              ))}
            </div>
          </div>
        </section>

        {/* Alternative Matches Picker */}
        {track.candidates.length > 1 && (
          <section>
            <h3 className="text-[11.5px] font-semibold text-neutral-500 dark:text-[#848E9B] mb-1.5">
              Alternative Recordings ({track.candidates.length})
            </h3>
            <div className="space-y-1.5">
              {track.candidates.map((cand, idx) => {
                const active = idx === track.selectedCandidateIndex;
                return (
                  <button
                    key={cand.recordingId}
                    type="button"
                    onClick={() => onSelectCandidate(track.id, idx)}
                    className={`w-full text-left p-2.5 rounded border transition-colors ${
                      active
                        ? 'bg-[#3B82F6]/12 border-[#3B82F6]/60 text-neutral-900 dark:text-[#F0F4F8]'
                        : 'bg-neutral-50 dark:bg-[#1B1F26] border-neutral-200 dark:border-[#292F38] text-neutral-700 dark:text-[#AEB7C4] hover:border-neutral-400 dark:hover:border-[#3E4756]'
                    }`}
                  >
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-medium truncate">{cand.title}</span>
                      <span className="font-mono-tabular text-[11px] shrink-0 text-neutral-500 dark:text-[#8892A0]">
                        {(cand.acoustIdScore * 100).toFixed(0)}% FP
                      </span>
                    </div>
                    <div className="text-[11.5px] text-neutral-500 dark:text-[#838D9B] truncate mt-0.5">
                      {cand.artist} · {cand.album} {cand.year ? `(${cand.year})` : ''}
                      {cand.disambiguation ? ` · ${cand.disambiguation}` : ''}
                    </div>
                  </button>
                );
              })}
            </div>
          </section>
        )}

        {/* Original vs Proposed Metadata (or Manual Offline Editor) */}
        <section>
          <div className="flex items-center justify-between mb-1.5">
            <h3 className="text-[11.5px] font-semibold text-neutral-500 dark:text-[#848E9B]">
              {editingManual ? 'Manual Tag Editor (Works Offline)' : 'Original vs. Proposed Metadata'}
            </h3>
            <button
              type="button"
              onClick={() => setEditingManual((v) => !v)}
              className="text-[11.5px] text-[#3B82F6] hover:underline inline-flex items-center gap-1"
            >
              <Edit3 className="w-3 h-3" />
              <span>{editingManual ? 'Compare View' : 'Edit Manually'}</span>
            </button>
          </div>

          {editingManual && draft ? (
            <form
              className="space-y-2.5 p-3 rounded bg-neutral-50 dark:bg-[#1B1F26] border border-neutral-200 dark:border-[#292F38]"
              onSubmit={(e) => {
                e.preventDefault();
                onSaveManualMetadata(track.id, draft);
                setEditingManual(false);
              }}
            >
              {(
                [
                  ['Title', 'title'],
                  ['Artist', 'artist'],
                  ['Album', 'album'],
                  ['Album Artist', 'albumArtist'],
                  ['Genre', 'genre'],
                ] as const
              ).map(([label, key]) => (
                <label key={key} className="block">
                  <span className="text-[11px] text-neutral-500 dark:text-[#848E9B]">{label}</span>
                  <input
                    type="text"
                    value={draft[key]}
                    onChange={(e) => setDraft({ ...draft, [key]: e.target.value })}
                    className="mt-0.5 w-full px-2.5 py-1.5 text-[12.5px] rounded bg-white dark:bg-[#121519] border border-neutral-300 dark:border-[#2F3642] text-neutral-900 dark:text-[#E6EAEF] focus:outline-none focus:border-[#3B82F6]"
                  />
                </label>
              ))}
              <div className="grid grid-cols-3 gap-2">
                <label className="block">
                  <span className="text-[11px] text-neutral-500 dark:text-[#848E9B]">Year</span>
                  <input
                    type="number"
                    value={draft.year ?? ''}
                    onChange={(e) =>
                      setDraft({ ...draft, year: e.target.value ? Number(e.target.value) : null })
                    }
                    className="mt-0.5 w-full px-2 py-1.5 text-[12.5px] font-mono-tabular rounded bg-white dark:bg-[#121519] border border-neutral-300 dark:border-[#2F3642]"
                  />
                </label>
                <label className="block">
                  <span className="text-[11px] text-neutral-500 dark:text-[#848E9B]">Track #</span>
                  <input
                    type="number"
                    value={draft.trackNumber ?? ''}
                    onChange={(e) =>
                      setDraft({
                        ...draft,
                        trackNumber: e.target.value ? Number(e.target.value) : null,
                      })
                    }
                    className="mt-0.5 w-full px-2 py-1.5 text-[12.5px] font-mono-tabular rounded bg-white dark:bg-[#121519] border border-neutral-300 dark:border-[#2F3642]"
                  />
                </label>
                <label className="block">
                  <span className="text-[11px] text-neutral-500 dark:text-[#848E9B]">Disc #</span>
                  <input
                    type="number"
                    value={draft.discNumber ?? ''}
                    onChange={(e) =>
                      setDraft({
                        ...draft,
                        discNumber: e.target.value ? Number(e.target.value) : null,
                      })
                    }
                    className="mt-0.5 w-full px-2 py-1.5 text-[12.5px] font-mono-tabular rounded bg-white dark:bg-[#121519] border border-neutral-300 dark:border-[#2F3642]"
                  />
                </label>
              </div>
              <div className="flex items-center justify-between pt-1">
                <label className="inline-flex items-center gap-1.5 text-[11.5px] text-neutral-600 dark:text-[#A4AEBA] hover:text-[#3B82F6] cursor-pointer">
                  <Upload className="w-3.5 h-3.5" />
                  <span>Select local cover image</span>
                  <input type="file" accept="image/*" onChange={handleArtFile} className="sr-only" />
                </label>
                <button
                  type="submit"
                  disabled={!canWriteTags}
                  className="px-3 py-1.5 rounded text-[12px] font-medium bg-[#2563EB] hover:bg-[#1D4ED8] text-white disabled:opacity-40"
                >
                  Save Tags
                </button>
              </div>
            </form>
          ) : (
            <div className="rounded border border-neutral-200 dark:border-[#292F38] overflow-hidden text-[12px]">
              <div className="grid grid-cols-[90px_1fr_1fr] bg-neutral-100 dark:bg-[#1B1F26] border-b border-neutral-200 dark:border-[#292F38] px-2.5 py-1.5 text-[11px] font-semibold text-neutral-500 dark:text-[#848E9B]">
                <span>Field</span>
                <span>Original</span>
                <span>Proposed</span>
              </div>
              {(
                [
                  ['Title', orig.title, prop?.title],
                  ['Artist', orig.artist, prop?.artist],
                  ['Album', orig.album, prop?.album],
                  ['Album Artist', orig.albumArtist, prop?.albumArtist],
                  ['Year', orig.year?.toString() ?? '', prop?.year?.toString() ?? ''],
                  ['Genre', orig.genre, prop?.genre],
                  ['Track / Disc', orig.trackNumber ? `${orig.trackNumber}/${orig.discNumber ?? 1}` : '', prop?.trackNumber ? `${prop.trackNumber}/${prop.discNumber ?? 1}` : ''],
                  ['Artwork', orig.hasArtwork ? 'Embedded' : 'Missing', prop?.hasArtwork ? 'Cover Art Archive' : '—'],
                ] as const
              ).map(([label, left, right]) => {
                const changed = Boolean(right) && left !== right;
                return (
                  <div
                    key={label}
                    className="grid grid-cols-[90px_1fr_1fr] px-2.5 py-1.5 border-b last:border-b-0 border-neutral-200/70 dark:border-[#222730]"
                  >
                    <span className="text-neutral-500 dark:text-[#788290]">{label}</span>
                    <span className="truncate pr-2 text-neutral-600 dark:text-[#98A2AF]">
                      {left || '—'}
                    </span>
                    <span
                      className={`truncate ${
                        changed
                          ? 'text-neutral-950 dark:text-[#F0F4F8] font-medium'
                          : 'text-neutral-500 dark:text-[#7E8794]'
                      }`}
                    >
                      {right || '—'}
                    </span>
                  </div>
                );
              })}
              {prop?.musicBrainzRecordingId && (
                <div className="px-2.5 py-2 bg-neutral-50 dark:bg-[#191D23] border-t border-neutral-200 dark:border-[#252B34] text-[10.5px] font-mono-tabular text-neutral-500 dark:text-[#76808E] space-y-0.5">
                  <div className="truncate">MB Recording: {prop.musicBrainzRecordingId}</div>
                  {prop.musicBrainzReleaseId && (
                    <div className="truncate">MB Release: {prop.musicBrainzReleaseId}</div>
                  )}
                </div>
              )}
            </div>
          )}
        </section>
      </div>

      {/* Action Footer */}
      <div className="p-3.5 border-t border-neutral-200 dark:border-[#252A32] bg-neutral-50 dark:bg-[#14171B] flex items-center gap-2">
        <button
          type="button"
          onClick={() => onApplyProposed(track.id)}
          disabled={!prop || !canWriteTags}
          className="flex-1 inline-flex items-center justify-center gap-1.5 px-3 py-2 rounded text-[12.5px] font-medium bg-[#2563EB] hover:bg-[#1D4ED8] text-white transition-colors disabled:opacity-40 whitespace-nowrap"
        >
          <Check className="w-3.5 h-3.5" />
          <span>Apply Approved Tags</span>
        </button>
        <button
          type="button"
          onClick={() => onIdentifySingle(track.id)}
          title={offlineMode ? 'Check SQLite cache (online lookup requires internet)' : 'Re-identify via Chromaprint + AcoustID'}
          className="px-2.5 py-2 rounded text-[12.5px] bg-white dark:bg-[#1E2229] hover:bg-neutral-100 dark:hover:bg-[#262C35] border border-neutral-300 dark:border-[#2E3440] text-neutral-700 dark:text-[#CBD3DD]"
          aria-label="Re-identify selected song"
        >
          <RefreshCw className="w-3.5 h-3.5" />
        </button>
        <button
          type="button"
          onClick={() => onSkipTrack(track.id)}
          title="Skip this track"
          className="px-2.5 py-2 rounded text-[12.5px] bg-white dark:bg-[#1E2229] hover:bg-neutral-100 dark:hover:bg-[#262C35] border border-neutral-300 dark:border-[#2E3440] text-neutral-700 dark:text-[#CBD3DD]"
          aria-label="Skip selected song"
        >
          <SkipForward className="w-3.5 h-3.5" />
        </button>
      </div>
    </aside>
  );
};
