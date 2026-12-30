import React from 'react';
import { ArrowRight, RotateCcw } from 'lucide-react';
import { SUPPORTED_FORMAT_LIST } from '../engine/formats';
import { findNamingInconsistencies } from '../engine/organizer';
import type { ChangeBackupRecord, LibraryFilterKind, TrackRecord } from '../engine/types';
import type { NavSection } from './Sidebar';

interface DashboardViewProps {
  tracks: readonly TrackRecord[];
  backups: readonly ChangeBackupRecord[];
  onNavigateWithFilter: (section: NavSection, filter?: LibraryFilterKind) => void;
  onUndoBackup: (backupId: string) => void;
}

export const DashboardView: React.FC<DashboardViewProps> = ({
  tracks,
  backups,
  onNavigateWithFilter,
  onUndoBackup,
}) => {
  const total = tracks.length;
  const identified = tracks.filter((t) => t.confidence.level !== 'Unidentified').length;
  const veryHigh = tracks.filter((t) => t.confidence.level === 'VeryHigh').length;
  const mediumLow = tracks.filter(
    (t) => t.confidence.level === 'Medium' || t.confidence.level === 'Low',
  ).length;
  const unidentified = tracks.filter((t) => t.confidence.level === 'Unidentified').length;
  const metadataProblems = tracks.filter(
    (t) => t.mismatch.hasFilenameMismatch || t.mismatch.hasMetadataMismatch,
  ).length;
  const missingArtwork = tracks.filter((t) => !t.originalMetadata.hasArtwork).length;
  const inconsistencies = findNamingInconsistencies(tracks);

  const metrics: {
    label: string;
    value: number;
    accent?: string;
    action?: () => void;
  }[] = [
    {
      label: 'Total Scanned',
      value: total,
      action: () => onNavigateWithFilter('library', 'All'),
    },
    {
      label: 'Identified',
      value: identified,
      accent: 'text-emerald-600 dark:text-emerald-400',
      action: () => onNavigateWithFilter('library', 'MatchingInformation'),
    },
    {
      label: 'Very High (95–100%)',
      value: veryHigh,
      accent: 'text-emerald-600 dark:text-emerald-400',
      action: () => onNavigateWithFilter('library', 'All'),
    },
    {
      label: 'Medium / Low',
      value: mediumLow,
      accent: 'text-amber-600 dark:text-amber-400',
      action: () => onNavigateWithFilter('review', 'NeedsReview'),
    },
    {
      label: 'Unidentified',
      value: unidentified,
      accent: 'text-neutral-600 dark:text-[#96A0AD]',
      action: () => onNavigateWithFilter('library', 'Unidentified'),
    },
    {
      label: 'Metadata Problems',
      value: metadataProblems,
      accent: 'text-rose-600 dark:text-rose-400',
      action: () => onNavigateWithFilter('library', 'FilenameMismatch'),
    },
    {
      label: 'Missing Artwork',
      value: missingArtwork,
      accent: 'text-amber-600 dark:text-amber-400',
      action: () => onNavigateWithFilter('artwork'),
    },
  ];

  return (
    <div className="flex-1 overflow-y-auto p-6 space-y-6 bg-[#F9FAFB] dark:bg-[#111316]">
      <div className="flex items-end justify-between gap-4 border-b border-neutral-200 dark:border-[#242932] pb-4">
        <div>
          <h1 className="text-[19px] font-semibold tracking-tight text-neutral-900 dark:text-[#EEF1F5]">
            Library Overview
          </h1>
          <p className="text-[12.5px] text-neutral-500 dark:text-[#848E9B] mt-0.5">
            Acoustic identification health, format write capabilities, and recent reversible changes.
          </p>
        </div>
        <button
          type="button"
          onClick={() => onNavigateWithFilter('library', 'All')}
          className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded text-[12.5px] font-medium bg-[#2563EB] hover:bg-[#1D4ED8] text-white whitespace-nowrap shrink-0"
        >
          <span>Open Music Library</span>
          <ArrowRight className="w-3.5 h-3.5" />
        </button>
      </div>

      {/* Flat single-elevation desktop metrics strip — zero nested card clutter */}
      <div className="grid grid-cols-2 sm:grid-cols-4 lg:grid-cols-7 border border-neutral-200 dark:border-[#252A32] rounded bg-white dark:bg-[#16191D] divide-y sm:divide-y-0 sm:divide-x divide-neutral-200 dark:divide-[#252A32]">
        {metrics.map((m) => (
          <button
            key={m.label}
            type="button"
            onClick={m.action}
            className="text-left px-3.5 py-3 hover:bg-neutral-50 dark:hover:bg-[#1C2026] transition-colors focus-visible:outline-2 focus-visible:outline-[#3B82F6]"
          >
            <div className="text-[11px] text-neutral-500 dark:text-[#808A97] truncate">
              {m.label}
            </div>
            <div
              className={`mt-1 text-[20px] font-semibold font-mono-tabular leading-none ${
                m.accent ?? 'text-neutral-900 dark:text-[#EEF1F5]'
              }`}
            >
              {m.value}
            </div>
          </button>
        ))}
      </div>

      {/* Two balanced desktop inspection tables */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
        {/* Format Support Matrix */}
        <section className="lg:col-span-7 border border-neutral-200 dark:border-[#252A32] rounded bg-white dark:bg-[#16191D] overflow-hidden">
          <div className="px-4 py-3 border-b border-neutral-200 dark:border-[#252A32] flex items-center justify-between">
            <h2 className="text-[13.5px] font-semibold text-neutral-900 dark:text-[#E8ECF1]">
              TagLibSharp Format Support Matrix
            </h2>
            <span className="text-[11.5px] text-neutral-500 dark:text-[#7D8794]">
              8 audio formats verified
            </span>
          </div>
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse text-[12px]">
              <thead className="bg-neutral-50 dark:bg-[#1A1E24] border-b border-neutral-200 dark:border-[#252A32] text-[11px] font-semibold text-neutral-500 dark:text-[#848E9B]">
                <tr className="h-8">
                  <th className="px-3.5">Format</th>
                  <th className="px-3.5">Tag Standard</th>
                  <th className="px-3.5">Write Support</th>
                  <th className="px-3.5">Artwork</th>
                  <th className="px-3.5 text-right">Files</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-neutral-200/70 dark:divide-[#20252E]">
                {SUPPORTED_FORMAT_LIST.map((cap) => {
                  const fileCount = tracks.filter((t) => t.format === cap.format).length;
                  const writeColor =
                    cap.writeSupport === 'Full'
                      ? 'text-emerald-600 dark:text-emerald-400'
                      : cap.writeSupport === 'Limited'
                        ? 'text-amber-600 dark:text-amber-400'
                        : 'text-rose-600 dark:text-rose-400';

                  return (
                    <tr key={cap.format} title={cap.notes}>
                      <td className="px-3.5 py-2 font-mono-tabular font-medium text-neutral-900 dark:text-[#E6EAEF]">
                        {cap.format}
                      </td>
                      <td className="px-3.5 py-2 text-neutral-600 dark:text-[#9AA3AF]">
                        {cap.tagStandard}
                      </td>
                      <td className={`px-3.5 py-2 font-medium ${writeColor}`}>
                        {cap.writeSupport === 'ReadOnly' ? 'Read-Only (Remux to M4A)' : cap.writeSupport}
                      </td>
                      <td className="px-3.5 py-2 text-neutral-600 dark:text-[#9AA3AF]">
                        {cap.supportsEmbeddedArtwork ? 'Supported' : 'Not Supported'}
                      </td>
                      <td className="px-3.5 py-2 text-right font-mono-tabular text-neutral-700 dark:text-[#C8D0DA]">
                        {fileCount}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </section>

        {/* Right column: Naming Consistency + Recent Backups */}
        <div className="lg:col-span-5 space-y-6">
          <section className="border border-neutral-200 dark:border-[#252A32] rounded bg-white dark:bg-[#16191D] overflow-hidden">
            <div className="px-4 py-3 border-b border-neutral-200 dark:border-[#252A32] flex items-center justify-between">
              <h2 className="text-[13.5px] font-semibold text-neutral-900 dark:text-[#E8ECF1]">
                Inconsistent Naming Audit
              </h2>
              <span className="font-mono-tabular text-[11.5px] text-neutral-500 dark:text-[#7D8794]">
                {inconsistencies.length} found
              </span>
            </div>
            <div className="divide-y divide-neutral-200/70 dark:divide-[#20252E] text-[12px]">
              {inconsistencies.length === 0 ? (
                <div className="p-4 text-neutral-500 dark:text-[#7E8794]">
                  No inconsistent artist or album spellings detected across the library.
                </div>
              ) : (
                inconsistencies.slice(0, 6).map((inc) => (
                  <div key={`${inc.kind}-${inc.canonicalKey}`} className="px-4 py-2.5">
                    <div className="flex items-center justify-between">
                      <span className="font-medium text-neutral-900 dark:text-[#E6EAEF]">
                        {inc.kind} naming mismatch
                      </span>
                      <span className="font-mono-tabular text-[11px] text-neutral-500">
                        {inc.affectedCount} tracks
                      </span>
                    </div>
                    <div className="text-neutral-600 dark:text-[#96A0AD] mt-0.5">
                      Variants: {inc.variants.join(' / ')}
                    </div>
                  </div>
                ))
              )}
            </div>
          </section>

          <section className="border border-neutral-200 dark:border-[#252A32] rounded bg-white dark:bg-[#16191D] overflow-hidden">
            <div className="px-4 py-3 border-b border-neutral-200 dark:border-[#252A32] flex items-center justify-between">
              <h2 className="text-[13.5px] font-semibold text-neutral-900 dark:text-[#E8ECF1]">
                Recent Backups &amp; Undo Log
              </h2>
              <span className="font-mono-tabular text-[11.5px] text-neutral-500 dark:text-[#7D8794]">
                {backups.length} records
              </span>
            </div>
            <div className="divide-y divide-neutral-200/70 dark:divide-[#20252E] text-[12px]">
              {backups.slice(0, 5).map((b) => (
                <div key={b.backupId} className="px-4 py-2.5 flex items-center justify-between gap-3">
                  <div className="min-w-0">
                    <div className="font-medium text-neutral-900 dark:text-[#E6EAEF] truncate">
                      {b.operationType} · {b.appliedMetadata.title || 'File path update'}
                    </div>
                    <div className="text-[11px] font-mono-tabular text-neutral-500 dark:text-[#788290] truncate">
                      {b.originalFilePath}
                    </div>
                  </div>
                  {b.isRestored ? (
                    <span className="text-[11.5px] text-emerald-600 dark:text-emerald-400 shrink-0">
                      Restored
                    </span>
                  ) : (
                    <button
                      type="button"
                      onClick={() => onUndoBackup(b.backupId)}
                      className="inline-flex items-center gap-1 px-2 py-1 rounded text-[11.5px] bg-neutral-100 dark:bg-[#1E2229] hover:bg-neutral-200 dark:hover:bg-[#272D36] border border-neutral-300 dark:border-[#2E3440] shrink-0"
                    >
                      <RotateCcw className="w-3 h-3" /> Undo
                    </button>
                  )}
                </div>
              ))}
            </div>
          </section>
        </div>
      </div>
    </div>
  );
};
