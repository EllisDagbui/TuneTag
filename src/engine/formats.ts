import type { AudioFormat, FormatCapability } from './types';

export const FORMAT_CAPABILITIES: Record<AudioFormat, FormatCapability> = {
  MP3: {
    format: 'MP3',
    extension: '.mp3',
    tagStandard: 'ID3v2.3 / ID3v2.4',
    canReadMetadata: true,
    writeSupport: 'Full',
    supportsEmbeddedArtwork: true,
    notes: 'Full metadata and embedded cover art read/write support via ID3v2.',
  },
  FLAC: {
    format: 'FLAC',
    extension: '.flac',
    tagStandard: 'Vorbis Comments + FLAC Picture Block',
    canReadMetadata: true,
    writeSupport: 'Full',
    supportsEmbeddedArtwork: true,
    notes: 'Full lossless metadata and embedded cover art read/write support.',
  },
  M4A: {
    format: 'M4A',
    extension: '.m4a',
    tagStandard: 'MP4 / iTunes Atoms',
    canReadMetadata: true,
    writeSupport: 'Full',
    supportsEmbeddedArtwork: true,
    notes: 'Full metadata and covr artwork read/write support.',
  },
  OGG: {
    format: 'OGG',
    extension: '.ogg',
    tagStandard: 'Ogg Vorbis Comments',
    canReadMetadata: true,
    writeSupport: 'Full',
    supportsEmbeddedArtwork: true,
    notes: 'Full Vorbis comment and METADATA_BLOCK_PICTURE read/write support.',
  },
  OPUS: {
    format: 'OPUS',
    extension: '.opus',
    tagStandard: 'Ogg Opus Vorbis Comments',
    canReadMetadata: true,
    writeSupport: 'Full',
    supportsEmbeddedArtwork: true,
    notes: 'Full Vorbis comment and embedded cover art read/write support in TagLibSharp 2.3.0.',
  },
  WMA: {
    format: 'WMA',
    extension: '.wma',
    tagStandard: 'ASF / WM Attributes',
    canReadMetadata: true,
    writeSupport: 'Full',
    supportsEmbeddedArtwork: true,
    notes: 'Full ASF tag and WM/Picture artwork read/write support.',
  },
  WAV: {
    format: 'WAV',
    extension: '.wav',
    tagStandard: 'RIFF INFO + ID3v2 Chunk',
    canReadMetadata: true,
    writeSupport: 'Limited',
    supportsEmbeddedArtwork: false,
    notes:
      'Limited write support: RIFF INFO covers core text fields only, and many Windows players ignore ID3v2 chunks or embedded artwork inside WAV containers.',
  },
  AAC: {
    format: 'AAC',
    extension: '.aac',
    tagStandard: 'Raw ADTS Stream',
    canReadMetadata: true,
    writeSupport: 'ReadOnly',
    supportsEmbeddedArtwork: false,
    notes:
      'Write not supported safely: raw .aac ADTS streams lack a standard metadata container atom. Remux into .m4a (MP4 container) to store tags and cover art.',
  },
  UNKNOWN: {
    format: 'UNKNOWN',
    extension: '',
    tagStandard: 'Unsupported',
    canReadMetadata: false,
    writeSupport: 'ReadOnly',
    supportsEmbeddedArtwork: false,
    notes: 'Unsupported audio file format.',
  },
};

export const SUPPORTED_FORMAT_LIST: FormatCapability[] = [
  FORMAT_CAPABILITIES.MP3,
  FORMAT_CAPABILITIES.FLAC,
  FORMAT_CAPABILITIES.M4A,
  FORMAT_CAPABILITIES.OGG,
  FORMAT_CAPABILITIES.OPUS,
  FORMAT_CAPABILITIES.WMA,
  FORMAT_CAPABILITIES.WAV,
  FORMAT_CAPABILITIES.AAC,
];

export function formatFromFilename(fileName: string): AudioFormat {
  const dot = fileName.lastIndexOf('.');
  if (dot < 0) return 'UNKNOWN';
  const ext = fileName.slice(dot).toLowerCase();
  switch (ext) {
    case '.mp3':
      return 'MP3';
    case '.flac':
      return 'FLAC';
    case '.wav':
      return 'WAV';
    case '.m4a':
      return 'M4A';
    case '.aac':
      return 'AAC';
    case '.ogg':
      return 'OGG';
    case '.wma':
      return 'WMA';
    case '.opus':
      return 'OPUS';
    default:
      return 'UNKNOWN';
  }
}

export function getFormatCapability(format: AudioFormat): FormatCapability {
  return FORMAT_CAPABILITIES[format] ?? FORMAT_CAPABILITIES.UNKNOWN;
}
