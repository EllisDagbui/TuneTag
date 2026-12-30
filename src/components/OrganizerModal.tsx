import React, { useMemo, useState } from 'react';
import { FolderTree, X, AlertTriangle, RotateCcw, CheckCircle2 } from 'lucide-react';
import { buildRenamePreview } from '../engine/organizer';
import type { ChangeBackupRecord, TrackRecord } from '../engine/types';

interface OrganizerModalProps {
  open: boolean;
  tracks: readonly TrackRecord[];
  defaultFileTemplate: string;
  defaultFolderTemplate: string;
  onClose: () => void;
  onApplyRename: (
    previews: { trackId: string; proposedPath: string }[],
  ) => void;
}

export const OrganizerModal: React.FC<OrganizerModalProps> = ({
  open,
  tracks,
  defaultFileTemplate,
  defaultFolderTemplate,
  onClose,
  onApplyRename,
}) => {
  const [organizeIntoFolders, setOrganizeIntoFolders] = useState(true);
  const [fileTemplate, setFileTemplate] = useState(defaultFileTemplate);
  const [folderTemplate, setFolderTemplate] = useState(defaultFolderTemplate);
  const [rootDirectory, setRootDirectory] = useState('C:\\Users\\Ellis\\Music\\Library');

  const previews = useMemo(
    () =>
      buildRenamePreview(
        tracks,
        fileTemplate,
        organizeIntoFolders,
        rootDirectory,
        folderTemplate,
      ),
    [tracks, fileTemplate, organizeIntoFolders, rootDirectory, folderTemplate],
  );

  if (!open) return null;

  const conflictCount = previews.filter((p) => p.hasConflict).length;

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label="Organise and Rename Preview"
      className="fixed inset-0 z-50 bg-black/65 flex items-center justify-center p-6"
    >
      <div className="w-full max-w-4xl max-h-[85vh] flex flex-col rounded-lg bg-white dark:bg-[#16191D] border border-neutral-300 dark:border-[#2B313B] shadow-2xl overflow-hidden">
        <div className="px-5 py-3.5 border-b border-neutral-200 dark:border-[#262B33] flex items-center justify-between">
          <div className="flex items-center gap-2">
            <FolderTree className="w-4 h-4 text-[#3B82F6]" />
            <h2 className="text-[14.5px] font-semibold text-neutral-900 dark:text-[#EEF1F5]">
              Library Organiser &amp; Rename Preview ({tracks.length} tracks)
            </h2>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close organiser preview"
            className="p-1 rounded text-neutral-500 hover:text-neutral-900 dark:hover:text-white"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        <div className="p-4 border-b border-neutral-200 dark:border-[#262B33] bg-neutral-50 dark:bg-[#121519] grid grid-cols-1 md:grid-cols-3 gap-3 text-[12.5px]">
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => setOrganizeIntoFolders(false)}
              className={`px-3 py-1.5 rounded text-[12px] font-medium border ${
                !organizeIntoFolders
                  ? 'bg-[#2563EB] text-white border-[#2563EB]'
                  : 'bg-white dark:bg-[#1B1F26] text-neutral-700 dark:text-[#AEB7C4] border-neutral-300 dark:border-[#2E3440]'
              }`}
            >
              Rename in Place
            </button>
            <button
              type="button"
              onClick={() => setOrganizeIntoFolders(true)}
              className={`px-3 py-1.5 rounded text-[12px] font-medium border ${
                organizeIntoFolders
                  ? 'bg-[#2563EB] text-white border-[#2563EB]'
                  : 'bg-white dark:bg-[#1B1F26] text-neutral-700 dark:text-[#AEB7C4] border-neutral-300 dark:border-[#2E3440]'
              }`}
            >
              Organise into Folders
            </button>
          </div>

          <label className="block">
            <span className="text-[11px] text-neutral-500 dark:text-[#848E9B]">
              {organizeIntoFolders ? 'Folder & File Template' : 'Filename Template'}
            </span>
            <input
              type="text"
              value={organizeIntoFolders ? folderTemplate : fileTemplate}
              onChange={(e) =>
                organizeIntoFolders
                  ? setFolderTemplate(e.target.value)
                  : setFileTemplate(e.target.value)
              }
              className="mt-0.5 w-full px-2.5 py-1.5 font-mono-tabular text-[12px] rounded bg-white dark:bg-[#1B1F26] border border-neutral-300 dark:border-[#2E3440]"
            />
          </label>

          {organizeIntoFolders && (
            <label className="block">
              <span className="text-[11px] text-neutral-500 dark:text-[#848E9B]">
                Root Music Directory
              </span>
              <input
                type="text"
                value={rootDirectory}
                onChange={(e) => setRootDirectory(e.target.value)}
                className="mt-0.5 w-full px-2.5 py-1.5 font-mono-tabular text-[12px] rounded bg-white dark:bg-[#1B1F26] border border-neutral-300 dark:border-[#2E3440]"
              />
            </label>
          )}
        </div>

        <div className="flex-1 overflow-auto">
          <table className="w-full text-left border-collapse text-[12px]">
            <thead className="sticky top-0 bg-neutral-100 dark:bg-[#191D23] border-b border-neutral-200 dark:border-[#262B33] text-[11px] font-semibold text-neutral-500 dark:text-[#848E9B]">
              <tr className="h-8">
                <th className="px-4 w-[44%]">Original Path</th>
                <th className="px-4 w-[44%]">Proposed Path</th>
                <th className="px-4 w-[12%]">Check</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-neutral-200/70 dark:divide-[#1F242C]">
              {previews.slice(0, 150).map((item) => (
                <tr key={item.trackId} className="hover:bg-neutral-50 dark:hover:bg-[#1A1E25]">
                  <td className="px-4 py-2 font-mono-tabular text-neutral-600 dark:text-[#8F99A6] break-all">
                    {item.originalPath}
                  </td>
                  <td className="px-4 py-2 font-mono-tabular text-neutral-900 dark:text-[#E7EBF0] break-all">
                    {item.proposedPath}
                  </td>
                  <td className="px-4 py-2">
                    {item.hasConflict ? (
                      <span className="text-rose-600 dark:text-rose-400 inline-flex items-center gap-1">
                        <AlertTriangle className="w-3.5 h-3.5" /> Collision
                      </span>
                    ) : item.warning ? (
                      <span className="text-amber-600 dark:text-amber-400">Fallback</span>
                    ) : (
                      <span className="text-emerald-600 dark:text-emerald-400">Ready</span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        <div className="px-5 py-3 border-t border-neutral-200 dark:border-[#262B33] bg-neutral-50 dark:bg-[#14171B] flex items-center justify-between gap-4">
          <div className="text-[12px] text-neutral-600 dark:text-[#8E98A6]">
            {conflictCount > 0
              ? `${conflictCount} filename collision(s) detected and will be skipped safely.`
              : 'Every file move creates a reversible backup record before modifying disk paths.'}
          </div>
          <div className="flex items-center gap-2 shrink-0">
            <button
              type="button"
              onClick={onClose}
              className="px-3.5 py-1.5 rounded text-[12.5px] bg-white dark:bg-[#1E2229] border border-neutral-300 dark:border-[#2E3440]"
            >
              Cancel
            </button>
            <button
              type="button"
              onClick={() => {
                onApplyRename(
                  previews
                    .filter((p) => !p.hasConflict)
                    .map((p) => ({ trackId: p.trackId, proposedPath: p.proposedPath })),
                );
                onClose();
              }}
              className="px-4 py-1.5 rounded text-[12.5px] font-medium bg-[#2563EB] hover:bg-[#1D4ED8] text-white"
            >
              Approve &amp; Apply Changes
            </button>
          </div>
        </div>
      </div>
    </div>
  );
};

interface BackupHistoryModalProps {
  open: boolean;
  backups: readonly ChangeBackupRecord[];
  onClose: () => void;
  onUndo: (backupId: string) => void;
}

export const BackupHistoryModal: React.FC<BackupHistoryModalProps> = ({
  open,
  backups,
  onClose,
  onUndo,
}) => {
  if (!open) return null;

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label="Backup and Undo History"
      className="fixed inset-0 z-50 bg-black/65 flex items-center justify-center p-6"
    >
      <div className="w-full max-w-4xl max-h-[82vh] flex flex-col rounded-lg bg-white dark:bg-[#16191D] border border-neutral-300 dark:border-[#2B313B] shadow-2xl overflow-hidden">
        <div className="px-5 py-3.5 border-b border-neutral-200 dark:border-[#262B33] flex items-center justify-between">
          <h2 className="text-[14.5px] font-semibold text-neutral-900 dark:text-[#EEF1F5]">
            Backup &amp; Reversible Change History ({backups.length})
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close backup history"
            className="p-1 rounded text-neutral-500 hover:text-neutral-900 dark:hover:text-white"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        <div className="flex-1 overflow-auto">
          {backups.length === 0 ? (
            <div className="p-10 text-center text-[13px] text-neutral-500 dark:text-[#7E8794]">
              No modifications recorded yet. Applying tags or renaming files automatically saves a reversible backup here.
            </div>
          ) : (
            <table className="w-full text-left border-collapse text-[12px]">
              <thead className="sticky top-0 bg-neutral-100 dark:bg-[#191D23] border-b border-neutral-200 dark:border-[#262B33] text-[11px] font-semibold text-neutral-500 dark:text-[#848E9B]">
                <tr className="h-8">
                  <th className="px-4">Operation</th>
                  <th className="px-4">Original State</th>
                  <th className="px-4">Applied Change</th>
                  <th className="px-4 text-right">Restore</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-neutral-200/70 dark:divide-[#1F242C]">
                {backups.map((b) => (
                  <tr key={b.backupId}>
                    <td className="px-4 py-2.5 align-top">
                      <div className="font-medium text-neutral-900 dark:text-[#E7EBF0]">
                        {b.operationType}
                      </div>
                      <div className="text-[11px] font-mono-tabular text-neutral-500 dark:text-[#788290]">
                        {new Date(b.timestampIso).toLocaleTimeString()}
                      </div>
                    </td>
                    <td className="px-4 py-2.5 align-top text-neutral-600 dark:text-[#96A0AD]">
                      <div className="font-medium">{b.originalMetadata.title || '—'} · {b.originalMetadata.artist || '—'}</div>
                      <div className="font-mono-tabular text-[11px] opacity-80 break-all">{b.originalFilePath}</div>
                    </td>
                    <td className="px-4 py-2.5 align-top text-neutral-800 dark:text-[#DCE2EA]">
                      <div className="font-medium">{b.appliedMetadata.title || '—'} · {b.appliedMetadata.artist || '—'}</div>
                      <div className="font-mono-tabular text-[11px] opacity-80 break-all">{b.newFilePath}</div>
                    </td>
                    <td className="px-4 py-2.5 align-top text-right">
                      {b.isRestored ? (
                        <span className="inline-flex items-center gap-1 text-emerald-600 dark:text-emerald-400 text-[12px]">
                          <CheckCircle2 className="w-3.5 h-3.5" /> Restored
                        </span>
                      ) : (
                        <button
                          type="button"
                          onClick={() => onUndo(b.backupId)}
                          className="inline-flex items-center gap-1 px-2.5 py-1 rounded text-[12px] bg-white dark:bg-[#1E2229] hover:bg-neutral-100 dark:hover:bg-[#272D36] border border-neutral-300 dark:border-[#2E3440]"
                        >
                          <RotateCcw className="w-3 h-3" /> Undo
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>
      </div>
    </div>
  );
};
