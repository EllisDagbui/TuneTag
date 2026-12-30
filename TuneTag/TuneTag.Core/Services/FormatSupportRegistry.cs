using TuneTag.Core.Models;

namespace TuneTag.Core.Services;

/// <summary>
/// Documents actual TagLibSharp 2.3.0 read, write, and embedded artwork capabilities
/// for each audio format supported by TuneTag.
/// </summary>
public static class FormatSupportRegistry
{
    private static readonly Dictionary<AudioFormat, FormatCapability> Capabilities = new()
    {
        [AudioFormat.Mp3] = new FormatCapability(
            AudioFormat.Mp3, ".mp3", "ID3v2.3 / ID3v2.4",
            CanReadMetadata: true,
            WriteSupport: WriteSupportLevel.Full,
            SupportsEmbeddedArtwork: true,
            Notes: "Full metadata and embedded cover art read/write support via ID3v2."),

        [AudioFormat.Flac] = new FormatCapability(
            AudioFormat.Flac, ".flac", "Vorbis Comments + FLAC Picture Block",
            CanReadMetadata: true,
            WriteSupport: WriteSupportLevel.Full,
            SupportsEmbeddedArtwork: true,
            Notes: "Full lossless tag and embedded cover art read/write support."),

        [AudioFormat.M4a] = new FormatCapability(
            AudioFormat.M4a, ".m4a", "MP4 / iTunes Atoms",
            CanReadMetadata: true,
            WriteSupport: WriteSupportLevel.Full,
            SupportsEmbeddedArtwork: true,
            Notes: "Full metadata and covr artwork read/write support."),

        [AudioFormat.Ogg] = new FormatCapability(
            AudioFormat.Ogg, ".ogg", "Ogg Vorbis Comments",
            CanReadMetadata: true,
            WriteSupport: WriteSupportLevel.Full,
            SupportsEmbeddedArtwork: true,
            Notes: "Full Vorbis comment and METADATA_BLOCK_PICTURE read/write support."),

        [AudioFormat.Opus] = new FormatCapability(
            AudioFormat.Opus, ".opus", "Ogg Opus Vorbis Comments",
            CanReadMetadata: true,
            WriteSupport: WriteSupportLevel.Full,
            SupportsEmbeddedArtwork: true,
            Notes: "Full Vorbis comment and embedded cover art read/write support in TagLibSharp 2.3.0."),

        [AudioFormat.Wma] = new FormatCapability(
            AudioFormat.Wma, ".wma", "ASF / WM Attributes",
            CanReadMetadata: true,
            WriteSupport: WriteSupportLevel.Full,
            SupportsEmbeddedArtwork: true,
            Notes: "Full ASF tag and WM/Picture artwork read/write support."),

        [AudioFormat.Wav] = new FormatCapability(
            AudioFormat.Wav, ".wav", "RIFF INFO + ID3v2 Chunk",
            CanReadMetadata: true,
            WriteSupport: WriteSupportLevel.Limited,
            SupportsEmbeddedArtwork: false,
            Notes: "Limited write support: RIFF INFO tags have limited field coverage and many Windows media players ignore ID3v2 chunks or embedded artwork inside WAV containers."),

        [AudioFormat.Aac] = new FormatCapability(
            AudioFormat.Aac, ".aac", "Raw ADTS Stream",
            CanReadMetadata: true,
            WriteSupport: WriteSupportLevel.ReadOnly,
            SupportsEmbeddedArtwork: false,
            Notes: "Write not supported safely: raw .aac ADTS streams do not have a standard container metadata atom. Remux into .m4a (MP4 container) to write tags and artwork reliably.")
    };

    public static IReadOnlyCollection<FormatCapability> All => Capabilities.Values;

    public static AudioFormat FromExtension(string? extension)
    {
        return (extension ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            ".mp3" => AudioFormat.Mp3,
            ".flac" => AudioFormat.Flac,
            ".wav" => AudioFormat.Wav,
            ".m4a" => AudioFormat.M4a,
            ".aac" => AudioFormat.Aac,
            ".ogg" => AudioFormat.Ogg,
            ".wma" => AudioFormat.Wma,
            ".opus" => AudioFormat.Opus,
            _ => AudioFormat.Unknown
        };
    }

    public static bool IsSupportedExtension(string? extension) =>
        FromExtension(extension) != AudioFormat.Unknown;

    public static FormatCapability GetCapability(AudioFormat format) =>
        Capabilities.TryGetValue(format, out var cap)
            ? cap
            : new FormatCapability(
                AudioFormat.Unknown, string.Empty, "Unsupported",
                CanReadMetadata: false,
                WriteSupport: WriteSupportLevel.ReadOnly,
                SupportsEmbeddedArtwork: false,
                Notes: "Unsupported audio file format.");
}
