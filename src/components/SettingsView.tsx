import React from 'react';
import { Trash2, Sun, Moon, Layers, PackageCheck } from 'lucide-react';
import type { AppSettings } from '../engine/types';

interface SettingsViewProps {
  settings: AppSettings;
  trackCount: number;
  onUpdateSettings: (patch: Partial<AppSettings>) => void;
  onClearCache: () => void;
  onLoadScaleDataset: (count: 13 | 100 | 1000 | 5000) => void;
}

export const SettingsView: React.FC<SettingsViewProps> = ({
  settings,
  trackCount,
  onUpdateSettings,
  onClearCache,
  onLoadScaleDataset,
}) => {
  return (
    <div className="flex-1 overflow-y-auto p-6 bg-[#F9FAFB] dark:bg-[#111316]">
      <div className="max-w-4xl space-y-6">
        <div className="border-b border-neutral-200 dark:border-[#242932] pb-4">
          <h1 className="text-[19px] font-semibold tracking-tight text-neutral-900 dark:text-[#EEF1F5]">
            Settings &amp; Configuration
          </h1>
          <p className="text-[12.5px] text-neutral-500 dark:text-[#848E9B] mt-0.5">
            Stored locally in <code className="font-mono-tabular">%LocalAppData%\TuneTag\settings.json</code>. Private API keys are never hardcoded or committed.
          </p>
        </div>

        {/* AcoustID & Connectivity */}
        <section className="p-4 rounded bg-white dark:bg-[#16191D] border border-neutral-200 dark:border-[#252A32] space-y-4">
          <h2 className="text-[13.5px] font-semibold text-neutral-900 dark:text-[#EEF1F5]">
            Audio Identification &amp; Network
          </h2>

          <div className="grid grid-cols-1 md:grid-cols-2 gap-4 text-[12.5px]">
            <label className="block">
              <span className="text-neutral-700 dark:text-[#B9C1CC] font-medium">
                AcoustID Application API Key
              </span>
              <input
                type="password"
                value={settings.acoustIdApiKey}
                placeholder="Paste your free AcoustID API key"
                onChange={(e) => onUpdateSettings({ acoustIdApiKey: e.target.value })}
                className="mt-1 w-full px-3 py-1.5 font-mono-tabular text-[12.5px] rounded bg-neutral-50 dark:bg-[#111316] border border-neutral-300 dark:border-[#2E3440]"
              />
              <span className="block text-[11px] text-neutral-500 dark:text-[#7A8491] mt-1">
                Obtain a free personal key at acoustid.org/new-application. No subscription required.
              </span>
            </label>

            <label className="block">
              <span className="text-neutral-700 dark:text-[#B9C1CC] font-medium">
                Chromaprint (fpcalc.exe) Path
              </span>
              <input
                type="text"
                value={settings.fpcalcPath}
                onChange={(e) => onUpdateSettings({ fpcalcPath: e.target.value })}
                className="mt-1 w-full px-3 py-1.5 font-mono-tabular text-[12.5px] rounded bg-neutral-50 dark:bg-[#111316] border border-neutral-300 dark:border-[#2E3440]"
              />
              <span className="block text-[11px] text-neutral-500 dark:text-[#7A8491] mt-1">
                Generates fingerprints locally so audio files are never uploaded.
              </span>
            </label>
          </div>

          <div className="flex flex-wrap items-center justify-between gap-4 pt-2 border-t border-neutral-200 dark:border-[#242932]">
            <label className="inline-flex items-center gap-2.5 text-[12.5px] cursor-pointer">
              <input
                type="checkbox"
                checked={settings.offlineMode}
                onChange={(e) => onUpdateSettings({ offlineMode: e.target.checked })}
                className="rounded accent-[#3B82F6]"
              />
              <span>
                <strong className="font-medium text-neutral-900 dark:text-[#E8ECF1]">Offline Mode</strong>
                <span className="text-neutral-500 dark:text-[#848E9B] ml-1.5">
                  — Use SQLite cache, manual tag editing, and local file renaming without internet requests
                </span>
              </span>
            </label>
          </div>
        </section>

        {/* Confidence Thresholds & Templates */}
        <section className="p-4 rounded bg-white dark:bg-[#16191D] border border-neutral-200 dark:border-[#252A32] space-y-4">
          <h2 className="text-[13.5px] font-semibold text-neutral-900 dark:text-[#EEF1F5]">
            Confidence Thresholds &amp; Naming Templates
          </h2>

          <div className="grid grid-cols-3 gap-4 text-[12.5px]">
            <label className="block">
              <span className="text-neutral-600 dark:text-[#96A0AD]">Very High Min (%)</span>
              <input
                type="number"
                min={85}
                max={100}
                value={settings.thresholds.veryHighMinimum}
                onChange={(e) =>
                  onUpdateSettings({
                    thresholds: { ...settings.thresholds, veryHighMinimum: Number(e.target.value) || 95 },
                  })
                }
                className="mt-1 w-full px-3 py-1.5 font-mono-tabular rounded bg-neutral-50 dark:bg-[#111316] border border-neutral-300 dark:border-[#2E3440]"
              />
            </label>
            <label className="block">
              <span className="text-neutral-600 dark:text-[#96A0AD]">High Min (%)</span>
              <input
                type="number"
                min={70}
                max={94}
                value={settings.thresholds.highMinimum}
                onChange={(e) =>
                  onUpdateSettings({
                    thresholds: { ...settings.thresholds, highMinimum: Number(e.target.value) || 85 },
                  })
                }
                className="mt-1 w-full px-3 py-1.5 font-mono-tabular rounded bg-neutral-50 dark:bg-[#111316] border border-neutral-300 dark:border-[#2E3440]"
              />
            </label>
            <label className="block">
              <span className="text-neutral-600 dark:text-[#96A0AD]">Medium Min (%)</span>
              <input
                type="number"
                min={40}
                max={84}
                value={settings.thresholds.mediumMinimum}
                onChange={(e) =>
                  onUpdateSettings({
                    thresholds: { ...settings.thresholds, mediumMinimum: Number(e.target.value) || 65 },
                  })
                }
                className="mt-1 w-full px-3 py-1.5 font-mono-tabular rounded bg-neutral-50 dark:bg-[#111316] border border-neutral-300 dark:border-[#2E3440]"
              />
            </label>
          </div>

          <div className="grid grid-cols-1 md:grid-cols-2 gap-4 text-[12.5px]">
            <label className="block">
              <span className="text-neutral-600 dark:text-[#96A0AD]">File Naming Template</span>
              <input
                type="text"
                value={settings.fileNameTemplate}
                onChange={(e) => onUpdateSettings({ fileNameTemplate: e.target.value })}
                className="mt-1 w-full px-3 py-1.5 font-mono-tabular rounded bg-neutral-50 dark:bg-[#111316] border border-neutral-300 dark:border-[#2E3440]"
              />
            </label>
            <label className="block">
              <span className="text-neutral-600 dark:text-[#96A0AD]">Folder Organisation Template</span>
              <input
                type="text"
                value={settings.folderStructureTemplate}
                onChange={(e) => onUpdateSettings({ folderStructureTemplate: e.target.value })}
                className="mt-1 w-full px-3 py-1.5 font-mono-tabular rounded bg-neutral-50 dark:bg-[#111316] border border-neutral-300 dark:border-[#2E3440]"
              />
            </label>
          </div>
        </section>

        {/* Appearance, Storage & Virtualized Library Scale Test */}
        <section className="p-4 rounded bg-white dark:bg-[#16191D] border border-neutral-200 dark:border-[#252A32] space-y-4 text-[12.5px]">
          <h2 className="text-[13.5px] font-semibold text-neutral-900 dark:text-[#EEF1F5]">
            Theme, SQLite Cache &amp; Large-Library Virtualisation Test
          </h2>

          <div className="flex flex-wrap items-center justify-between gap-4">
            <div className="flex items-center gap-2">
              <button
                type="button"
                onClick={() => onUpdateSettings({ theme: 'dark' })}
                className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded border ${
                  settings.theme === 'dark'
                    ? 'bg-[#2563EB] text-white border-[#2563EB]'
                    : 'bg-neutral-50 dark:bg-[#1C2026] border-neutral-300 dark:border-[#2E3440]'
                }`}
              >
                <Moon className="w-3.5 h-3.5" /> Dark Charcoal
              </button>
              <button
                type="button"
                onClick={() => onUpdateSettings({ theme: 'light' })}
                className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded border ${
                  settings.theme === 'light'
                    ? 'bg-[#2563EB] text-white border-[#2563EB]'
                    : 'bg-neutral-50 dark:bg-[#1C2026] border-neutral-300 dark:border-[#2E3440]'
                }`}
              >
                <Sun className="w-3.5 h-3.5" /> Light Desktop
              </button>
            </div>

            <button
              type="button"
              onClick={onClearCache}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded text-rose-600 dark:text-rose-400 bg-rose-500/10 border border-rose-500/25 hover:bg-rose-500/15"
            >
              <Trash2 className="w-3.5 h-3.5" /> Clear SQLite Fingerprint Cache
            </button>
          </div>

          <div className="pt-3 border-t border-neutral-200 dark:border-[#242932] flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-2 text-neutral-600 dark:text-[#96A0AD]">
              <Layers className="w-4 h-4 text-[#3B82F6]" />
              <span>
                Test virtualised Music Library table responsiveness (current:{' '}
                <strong className="font-mono-tabular text-neutral-900 dark:text-[#EEF1F5]">
                  {trackCount.toLocaleString()}
                </strong>{' '}
                songs):
              </span>
            </div>
            <div className="flex items-center gap-1.5">
              {([13, 100, 1000, 5000] as const).map((n) => (
                <button
                  key={n}
                  type="button"
                  onClick={() => onLoadScaleDataset(n)}
                  className={`px-2.5 py-1 rounded font-mono-tabular text-[12px] border ${
                    trackCount === n
                      ? 'bg-[#2563EB] text-white border-[#2563EB]'
                      : 'bg-neutral-50 dark:bg-[#1B1F26] border-neutral-300 dark:border-[#2E3440] hover:border-[#3B82F6]'
                  }`}
                >
                  {n === 13 ? 'Default (13)' : `${n.toLocaleString()}`}
                </button>
              ))}
            </div>
          </div>
        </section>

        {/* Native Windows .NET 10 WPF Project & Packaging Summary */}
        <section className="p-4 rounded bg-white dark:bg-[#16191D] border border-neutral-200 dark:border-[#252A32] space-y-3 text-[12.5px]">
          <div className="flex items-center gap-2">
            <PackageCheck className="w-4 h-4 text-emerald-500" />
            <h2 className="text-[13.5px] font-semibold text-neutral-900 dark:text-[#EEF1F5]">
              Windows Desktop Solution &amp; Release Packaging
            </h2>
          </div>
          <p className="text-neutral-600 dark:text-[#96A0AD] leading-relaxed">
            The complete native Windows 10/11 application source (C#, .NET 10 LTS, WPF MVVM, TagLibSharp 2.3.0, Microsoft.Data.Sqlite 10.0.0, CommunityToolkit.Mvvm 8.4.2, xUnit tests, Inno Setup 6 installer script, and GitHub Actions release pipeline) is included in this repository.
          </p>
          <div className="grid grid-cols-1 md:grid-cols-2 gap-2.5 font-mono-tabular text-[11.5px] text-neutral-700 dark:text-[#B9C1CC] bg-neutral-50 dark:bg-[#111316] p-3 rounded border border-neutral-200 dark:border-[#242932]">
            <div>TuneTag.sln · 4 .NET 10 projects</div>
            <div>installer/TuneTag.iss · Inno Setup 6</div>
            <div>.github/workflows/build-windows.yml</div>
            <div>Outputs: Release/TuneTag.exe &amp; TuneTag-Setup.exe</div>
          </div>
        </section>
      </div>
    </div>
  );
};
