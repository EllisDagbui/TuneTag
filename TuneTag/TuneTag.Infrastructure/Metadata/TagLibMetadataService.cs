using System.Security.Cryptography;
using TagLib;
using TuneTag.Core.Interfaces;
using TuneTag.Core.Models;
using TuneTag.Core.Services;

namespace TuneTag.Infrastructure.Metadata;

/// <summary>
/// Reads and writes audio metadata using TagLibSharp 2.3.0 with explicit format write-support checks,
/// strict resource disposal, and safe error reporting for corrupted or locked files.
/// </summary>
public sealed class TagLibMetadataService : ITagService
{
    public Task<TrackRecord> ReadTrackAsync(string filePath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.Run(() => ReadTrackInternal(filePath), ct);
    }

    private static TrackRecord ReadTrackInternal(string filePath)
    {
        var fileInfo = new FileInfo(filePath);
        if (!fileInfo.Exists)
        {
            throw new FileNotFoundException("Audio file does not exist.", filePath);
        }

        var format = FormatSupportRegistry.FromExtension(fileInfo.Extension);
        var record = new TrackRecord
        {
            FilePath = fileInfo.FullName,
            FileName = fileInfo.Name,
            Format = format,
            FileSizeBytes = fileInfo.Length,
            LastModifiedUtc = new DateTimeOffset(fileInfo.LastWriteTimeUtc, TimeSpan.Zero),
            Status = TrackEditStatus.Scanned
        };

        try
        {
            using var tfile = TagLib.File.Create(filePath);
            var tag = tfile.Tag;
            var props = tfile.Properties;

            record.DurationSeconds = props?.Duration.TotalSeconds ?? 0;
            record.BitrateKbps = props?.AudioBitrate ?? 0;
            record.SampleRateHz = props?.AudioSampleRate ?? 0;

            IPicture? firstPic = tag?.Pictures is { Length: > 0 } ? tag.Pictures[0] : null;
            string? artworkHash = firstPic?.Data?.Data is { Length: > 0 } bytes
                ? Convert.ToHexString(SHA256.HashData(bytes))[..16]
                : null;

            record.OriginalMetadata = new AudioMetadataSnapshot
            {
                Title = tag?.Title?.Trim() ?? string.Empty,
                Artist = tag?.FirstPerformer?.Trim() ?? string.Empty,
                Album = tag?.Album?.Trim() ?? string.Empty,
                AlbumArtist = tag?.FirstAlbumArtist?.Trim() ?? string.Empty,
                Year = tag?.Year is > 0 ? (int)tag.Year : null,
                Genre = tag?.FirstGenre?.Trim() ?? string.Empty,
                TrackNumber = tag?.Track is > 0 ? (int)tag.Track : null,
                DiscNumber = tag?.Disc is > 0 ? (int)tag.Disc : null,
                HasArtwork = firstPic is not null,
                ArtworkHash = artworkHash,
                ArtworkMimeType = firstPic?.MimeType,
                MusicBrainzRecordingId = tag?.MusicBrainzTrackId,
                MusicBrainzReleaseId = tag?.MusicBrainzReleaseId
            };
        }
        catch (CorruptFileException ex)
        {
            record.Status = TrackEditStatus.Error;
            record.LastError = $"Corrupted or unreadable audio header: {ex.Message}";
        }
        catch (UnsupportedFormatException ex)
        {
            record.Status = TrackEditStatus.Error;
            record.LastError = $"Unsupported audio container format: {ex.Message}";
        }
        catch (IOException ex)
        {
            record.Status = TrackEditStatus.Error;
            record.LastError = $"File is locked or inaccessible: {ex.Message}";
        }
        catch (UnauthorizedAccessException)
        {
            record.Status = TrackEditStatus.Error;
            record.LastError = "Permission denied while reading this audio file.";
        }

        return record;
    }

    public Task<MetadataWriteResult> WriteMetadataAsync(
        string filePath,
        AudioMetadataSnapshot metadata,
        byte[]? artworkBytes = null,
        string? artworkMimeType = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.Run(() => WriteMetadataInternal(filePath, metadata, artworkBytes, artworkMimeType), ct);
    }

    private static MetadataWriteResult WriteMetadataInternal(
        string filePath,
        AudioMetadataSnapshot metadata,
        byte[]? artworkBytes,
        string? artworkMimeType)
    {
        if (!System.IO.File.Exists(filePath))
        {
            return new MetadataWriteResult(false, "Target audio file could not be found on disk.");
        }

        var format = FormatSupportRegistry.FromExtension(Path.GetExtension(filePath));
        var capability = FormatSupportRegistry.GetCapability(format);

        if (capability.WriteSupport == WriteSupportLevel.ReadOnly)
        {
            return new MetadataWriteResult(false, capability.Notes);
        }

        try
        {
            using var tfile = TagLib.File.Create(filePath);
            var tag = tfile.Tag;

            tag.Title = metadata.Title;
            tag.Performers = string.IsNullOrWhiteSpace(metadata.Artist) ? [] : [metadata.Artist];
            tag.Album = metadata.Album;
            tag.AlbumArtists = string.IsNullOrWhiteSpace(metadata.AlbumArtist)
                ? (string.IsNullOrWhiteSpace(metadata.Artist) ? [] : [metadata.Artist])
                : [metadata.AlbumArtist];
            tag.Year = metadata.Year is > 0 ? (uint)metadata.Year.Value : 0;
            tag.Genres = string.IsNullOrWhiteSpace(metadata.Genre) ? [] : [metadata.Genre];
            tag.Track = metadata.TrackNumber is > 0 ? (uint)metadata.TrackNumber.Value : 0;
            tag.Disc = metadata.DiscNumber is > 0 ? (uint)metadata.DiscNumber.Value : 0;

            if (!string.IsNullOrWhiteSpace(metadata.MusicBrainzRecordingId))
            {
                tag.MusicBrainzTrackId = metadata.MusicBrainzRecordingId;
            }
            if (!string.IsNullOrWhiteSpace(metadata.MusicBrainzReleaseId))
            {
                tag.MusicBrainzReleaseId = metadata.MusicBrainzReleaseId;
            }

            string? warning = null;
            if (artworkBytes is { Length: > 0 })
            {
                if (capability.SupportsEmbeddedArtwork)
                {
                    var picture = new Picture(new ByteVector(artworkBytes))
                    {
                        Type = PictureType.FrontCover,
                        MimeType = string.IsNullOrWhiteSpace(artworkMimeType) ? "image/jpeg" : artworkMimeType,
                        Description = "Front Cover"
                    };
                    tag.Pictures = [picture];
                }
                else
                {
                    warning = $"{capability.Extension.ToUpperInvariant()} tags were written, but embedded artwork is skipped because {capability.Notes}";
                }
            }

            tfile.Save();

            if (capability.WriteSupport == WriteSupportLevel.Limited && warning is null)
            {
                warning = $"Saved with format caveat: {capability.Notes}";
            }

            return new MetadataWriteResult(true, warning);
        }
        catch (IOException ex)
        {
            return new MetadataWriteResult(false, $"Could not write tags because the file is locked or in use: {ex.Message}");
        }
        catch (UnauthorizedAccessException)
        {
            return new MetadataWriteResult(false, "Permission denied: the audio file or folder is read-only.");
        }
        catch (CorruptFileException ex)
        {
            return new MetadataWriteResult(false, $"Cannot write tags to a corrupted audio file: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new MetadataWriteResult(false, $"Metadata write failed cleanly without altering the track: {ex.Message}");
        }
    }

    public Task<byte[]?> ExtractArtworkAsync(string filePath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.Run<byte[]?>(() =>
        {
            try
            {
                using var tfile = TagLib.File.Create(filePath);
                var pic = tfile.Tag?.Pictures?.FirstOrDefault();
                return pic?.Data?.Data is { Length: > 0 } data ? data : null;
            }
            catch
            {
                return null;
            }
        }, ct);
    }
}
