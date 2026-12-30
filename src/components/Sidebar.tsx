import React from 'react';
import {
  LayoutDashboard,
  Library,
  AudioWaveform,
  AlertTriangle,
  Copy,
  Image as ImageIcon,
  Settings,
  WifiOff,
  History,
} from 'lucide-react';

export type NavSection =
  | 'dashboard'
  | 'library'
  | 'identify'
  | 'review'
  | 'duplicates'
  | 'artwork'
  | 'settings';

interface SidebarProps {
  activeSection: NavSection;
  onSelectSection: (section: NavSection) => void;
  counts: {
    total: number;
    needsReview: number;
    duplicates: number;
    missingArtwork: number;
    unidentified: number;
    backups: number;
  };
  offlineMode: boolean;
  batchActive: boolean;
  batchPaused: boolean;
  batchProgressPct: number;
  batchLabel: string;
  onOpenHistory: () => void;
}

export const Sidebar: React.FC<SidebarProps> = ({
  activeSection,
  onSelectSection,
  counts,
  offlineMode,
  batchActive,
  batchPaused,
  batchProgressPct,
  batchLabel,
  onOpenHistory,
}) => {
  const navItems: {
    id: NavSection;
    label: string;
    icon: React.ReactNode;
    count?: number;
    warn?: boolean;
  }[] = [
    { id: 'dashboard', label: 'Dashboard', icon: <LayoutDashboard className="w-4 h-4" /> },
    { id: 'library', label: 'Music Library', icon: <Library className="w-4 h-4" />, count: counts.total },
    { id: 'identify', label: 'Identify Music', icon: <AudioWaveform className="w-4 h-4" />, count: counts.unidentified },
    {
      id: 'review',
      label: 'Needs Review',
      icon: <AlertTriangle className="w-4 h-4" />,
      count: counts.needsReview,
      warn: counts.needsReview > 0,
    },
    { id: 'duplicates', label: 'Duplicates', icon: <Copy className="w-4 h-4" />, count: counts.duplicates },
    { id: 'artwork', label: 'Artwork', icon: <ImageIcon className="w-4 h-4" />, count: counts.missingArtwork },
    { id: 'settings', label: 'Settings', icon: <Settings className="w-4 h-4" /> },
  ];

  return (
    <aside className="w-[208px] shrink-0 flex flex-col bg-white dark:bg-[#16191D] border-r border-neutral-200 dark:border-[#252A32] select-none">
      {/* Brand Lockup — clean desktop title, no pill tags */}
      <div className="px-4 py-4 border-b border-neutral-200 dark:border-[#252A32]">
        <div className="flex items-center gap-2.5">
          <div className="w-7 h-7 rounded bg-[#2563EB] text-white flex items-center justify-center shrink-0">
            <AudioWaveform className="w-4 h-4" />
          </div>
          <div className="min-w-0">
            <div className="text-[15px] font-semibold tracking-tight text-neutral-900 dark:text-[#EEF1F5] leading-tight">
              TuneTag
            </div>
            <div className="text-[11px] text-neutral-500 dark:text-[#788290] truncate">
              Music Tag &amp; ID Studio
            </div>
          </div>
        </div>
      </div>

      {/* Primary Navigation */}
      <nav aria-label="Main navigation" className="flex-1 px-2.5 py-3 space-y-0.5 overflow-y-auto">
        {navItems.map((item) => {
          const isActive = activeSection === item.id;
          return (
            <button
              key={item.id}
              type="button"
              onClick={() => onSelectSection(item.id)}
              aria-current={isActive ? 'page' : undefined}
              className={`w-full flex items-center justify-between gap-2 px-2.5 py-2 rounded text-[13px] transition-colors whitespace-nowrap focus-visible:outline-2 focus-visible:outline-[#3B82F6] ${
                isActive
                  ? 'bg-neutral-100 dark:bg-[#232831] text-neutral-950 dark:text-[#F2F5F8] font-medium'
                  : 'text-neutral-600 dark:text-[#9AA3AF] hover:bg-neutral-100/70 dark:hover:bg-[#1D2128] hover:text-neutral-900 dark:hover:text-[#E6EAEF]'
              }`}
            >
              <span className="flex items-center gap-2.5 min-w-0">
                <span className={isActive ? 'text-[#3B82F6]' : 'text-neutral-400 dark:text-[#6D7684]'}>
                  {item.icon}
                </span>
                <span className="truncate">{item.label}</span>
              </span>
              {typeof item.count === 'number' && (
                <span
                  className={`font-mono-tabular text-[11.5px] ${
                    item.warn
                      ? 'text-amber-600 dark:text-amber-400 font-medium'
                      : 'text-neutral-400 dark:text-[#697280]'
                  }`}
                >
                  {item.count}
                </span>
              )}
            </button>
          );
        })}
      </nav>

      {/* Bottom utility section: Backup Undo History + Batch Progress / Offline notice */}
      <div className="p-3 border-t border-neutral-200 dark:border-[#252A32] space-y-2.5">
        <button
          type="button"
          onClick={onOpenHistory}
          className="w-full flex items-center justify-between px-2.5 py-2 rounded text-[12.5px] text-neutral-700 dark:text-[#A9B2BE] bg-neutral-100/80 dark:bg-[#1C2026] hover:bg-neutral-200/70 dark:hover:bg-[#232832] border border-neutral-200 dark:border-[#2A3039] transition-colors"
        >
          <span className="flex items-center gap-2">
            <History className="w-3.5 h-3.5 text-neutral-500 dark:text-[#7D8794]" />
            <span>Backups &amp; Undo</span>
          </span>
          <span className="font-mono-tabular text-[11.5px] text-neutral-500 dark:text-[#7D8794]">
            {counts.backups}
          </span>
        </button>

        {offlineMode && (
          <div className="flex items-center gap-2 px-2.5 py-1.5 rounded bg-amber-500/10 border border-amber-500/25 text-amber-700 dark:text-amber-300 text-[11.5px]">
            <WifiOff className="w-3.5 h-3.5 shrink-0" />
            <span className="truncate">Offline Mode active</span>
          </div>
        )}

        {batchActive && (
          <div className="px-2.5 py-2 rounded bg-neutral-100 dark:bg-[#1C2026] border border-neutral-200 dark:border-[#2A3039]">
            <div className="flex items-center justify-between text-[11px] text-neutral-600 dark:text-[#A2ABB7] mb-1.5">
              <span className="truncate">{batchPaused ? 'Paused' : batchLabel}</span>
              <span className="font-mono-tabular shrink-0 ml-1">{Math.round(batchProgressPct)}%</span>
            </div>
            <div className="h-1.5 w-full rounded-full bg-neutral-200 dark:bg-[#292F39] overflow-hidden">
              <div
                className={`h-full transition-all duration-150 ${
                  batchPaused ? 'bg-amber-500' : 'bg-[#3B82F6]'
                }`}
                style={{ width: `${Math.min(100, Math.max(0, batchProgressPct))}%` }}
              />
            </div>
          </div>
        )}
      </div>
    </aside>
  );
};
