using System.Text.Json;
using Microsoft.Data.Sqlite;
using TuneTag.Core.Interfaces;
using TuneTag.Core.Models;

namespace TuneTag.Infrastructure.Persistence;

/// <summary>
/// High-performance SQLite repository with WAL mode, indexes for large libraries (5,000+ tracks),
/// offline fingerprint identification cache, and reversible change backup history.
/// </summary>
public sealed class SqliteLibraryRepository : ILibraryRepository
{
    private readonly string _connectionString;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public SqliteLibraryRepository(string databasePath)
    {
        string? dir = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        const string sql = """
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;

            CREATE TABLE IF NOT EXISTS tracks (
                id TEXT PRIMARY KEY,
                file_path TEXT NOT NULL UNIQUE,
                file_name TEXT NOT NULL,
                format INTEGER NOT NULL,
                file_size_bytes INTEGER NOT NULL,
                last_modified_utc TEXT NOT NULL,
                duration_seconds REAL NOT NULL,
                bitrate_kbps INTEGER NOT NULL,
                sample_rate_hz INTEGER NOT NULL,
                fingerprint_hash TEXT,
                confidence_level INTEGER NOT NULL,
                confidence_pct INTEGER NOT NULL,
                edit_status INTEGER NOT NULL,
                payload_json TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_tracks_filepath ON tracks(file_path);
            CREATE INDEX IF NOT EXISTS idx_tracks_fingerprint ON tracks(fingerprint_hash);
            CREATE INDEX IF NOT EXISTS idx_tracks_confidence ON tracks(confidence_level, confidence_pct);
            CREATE INDEX IF NOT EXISTS idx_tracks_status ON tracks(edit_status);

            CREATE TABLE IF NOT EXISTS backup_history (
                backup_id TEXT PRIMARY KEY,
                track_id TEXT NOT NULL,
                timestamp_utc TEXT NOT NULL,
                operation_type TEXT NOT NULL,
                original_file_path TEXT NOT NULL,
                new_file_path TEXT NOT NULL,
                original_meta_json TEXT NOT NULL,
                applied_meta_json TEXT NOT NULL,
                is_restored INTEGER NOT NULL DEFAULT 0
            );

            CREATE INDEX IF NOT EXISTS idx_backups_timestamp ON backup_history(timestamp_utc DESC);
            CREATE INDEX IF NOT EXISTS idx_backups_trackid ON backup_history(track_id);

            CREATE TABLE IF NOT EXISTS fingerprint_cache (
                fingerprint_hash TEXT PRIMARY KEY,
                candidates_json TEXT NOT NULL,
                cached_utc TEXT NOT NULL
            );
            """;

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task UpsertTrackAsync(TrackRecord track, CancellationToken ct = default)
    {
        await UpsertTracksBulkAsync([track], ct).ConfigureAwait(false);
    }

    public async Task UpsertTracksBulkAsync(IEnumerable<TrackRecord> tracks, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);

        const string sql = """
            INSERT INTO tracks (
                id, file_path, file_name, format, file_size_bytes, last_modified_utc,
                duration_seconds, bitrate_kbps, sample_rate_hz, fingerprint_hash,
                confidence_level, confidence_pct, edit_status, payload_json
            ) VALUES (
                $id, $file_path, $file_name, $format, $file_size_bytes, $last_modified_utc,
                $duration_seconds, $bitrate_kbps, $sample_rate_hz, $fingerprint_hash,
                $confidence_level, $confidence_pct, $edit_status, $payload_json
            )
            ON CONFLICT(file_path) DO UPDATE SET
                file_name = excluded.file_name,
                format = excluded.format,
                file_size_bytes = excluded.file_size_bytes,
                last_modified_utc = excluded.last_modified_utc,
                duration_seconds = excluded.duration_seconds,
                bitrate_kbps = excluded.bitrate_kbps,
                sample_rate_hz = excluded.sample_rate_hz,
                fingerprint_hash = excluded.fingerprint_hash,
                confidence_level = excluded.confidence_level,
                confidence_pct = excluded.confidence_pct,
                edit_status = excluded.edit_status,
                payload_json = excluded.payload_json;
            """;

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;

        var pId = cmd.Parameters.Add("$id", SqliteType.Text);
        var pPath = cmd.Parameters.Add("$file_path", SqliteType.Text);
        var pName = cmd.Parameters.Add("$file_name", SqliteType.Text);
        var pFmt = cmd.Parameters.Add("$format", SqliteType.Integer);
        var pSize = cmd.Parameters.Add("$file_size_bytes", SqliteType.Integer);
        var pMod = cmd.Parameters.Add("$last_modified_utc", SqliteType.Text);
        var pDur = cmd.Parameters.Add("$duration_seconds", SqliteType.Real);
        var pBr = cmd.Parameters.Add("$bitrate_kbps", SqliteType.Integer);
        var pSr = cmd.Parameters.Add("$sample_rate_hz", SqliteType.Integer);
        var pFp = cmd.Parameters.Add("$fingerprint_hash", SqliteType.Text);
        var pCl = cmd.Parameters.Add("$confidence_level", SqliteType.Integer);
        var pCp = cmd.Parameters.Add("$confidence_pct", SqliteType.Integer);
        var pSt = cmd.Parameters.Add("$edit_status", SqliteType.Integer);
        var pJson = cmd.Parameters.Add("$payload_json", SqliteType.Text);

        foreach (var track in tracks)
        {
            ct.ThrowIfCancellationRequested();
            pId.Value = track.Id;
            pPath.Value = track.FilePath;
            pName.Value = track.FileName;
            pFmt.Value = (int)track.Format;
            pSize.Value = track.FileSizeBytes;
            pMod.Value = track.LastModifiedUtc.ToString("O");
            pDur.Value = track.DurationSeconds;
            pBr.Value = track.BitrateKbps;
            pSr.Value = track.SampleRateHz;
            pFp.Value = (object?)track.FingerprintHash ?? DBNull.Value;
            pCl.Value = (int)track.Confidence.Level;
            pCp.Value = track.Confidence.OverallPercentage;
            pSt.Value = (int)track.Status;
            pJson.Value = JsonSerializer.Serialize(track, JsonOptions);

            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<TrackRecord>> GetAllTracksAsync(CancellationToken ct = default)
    {
        var list = new List<TrackRecord>();
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT payload_json FROM tracks ORDER BY file_name ASC;";

        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            string json = reader.GetString(0);
            var track = JsonSerializer.Deserialize<TrackRecord>(json, JsonOptions);
            if (track is not null) list.Add(track);
        }

        return list;
    }

    public async Task<TrackRecord?> GetByFilePathAsync(string filePath, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT payload_json FROM tracks WHERE file_path = $path LIMIT 1;";
        cmd.Parameters.AddWithValue("$path", filePath);

        object? result = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return result is string json ? JsonSerializer.Deserialize<TrackRecord>(json, JsonOptions) : null;
    }

    public async Task SaveBackupRecordAsync(ChangeBackupRecord record, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO backup_history (
                backup_id, track_id, timestamp_utc, operation_type,
                original_file_path, new_file_path, original_meta_json, applied_meta_json, is_restored
            ) VALUES (
                $id, $tid, $ts, $op, $orig_path, $new_path, $orig_meta, $applied_meta, $restored
            );
            """;

        cmd.Parameters.AddWithValue("$id", record.BackupId);
        cmd.Parameters.AddWithValue("$tid", record.TrackId);
        cmd.Parameters.AddWithValue("$ts", record.TimestampUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$op", record.OperationType);
        cmd.Parameters.AddWithValue("$orig_path", record.OriginalFilePath);
        cmd.Parameters.AddWithValue("$new_path", record.NewFilePath);
        cmd.Parameters.AddWithValue("$orig_meta", JsonSerializer.Serialize(record.OriginalMetadata, JsonOptions));
        cmd.Parameters.AddWithValue("$applied_meta", JsonSerializer.Serialize(record.AppliedMetadata, JsonOptions));
        cmd.Parameters.AddWithValue("$restored", record.IsRestored ? 1 : 0);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ChangeBackupRecord>> GetBackupHistoryAsync(int limit = 200, CancellationToken ct = default)
    {
        var list = new List<ChangeBackupRecord>();
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT backup_id, track_id, timestamp_utc, operation_type,
                   original_file_path, new_file_path, original_meta_json, applied_meta_json, is_restored
            FROM backup_history
            ORDER BY timestamp_utc DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$limit", limit);

        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new ChangeBackupRecord
            {
                BackupId = reader.GetString(0),
                TrackId = reader.GetString(1),
                TimestampUtc = DateTimeOffset.Parse(reader.GetString(2)),
                OperationType = reader.GetString(3),
                OriginalFilePath = reader.GetString(4),
                NewFilePath = reader.GetString(5),
                OriginalMetadata = JsonSerializer.Deserialize<AudioMetadataSnapshot>(reader.GetString(6), JsonOptions) ?? new(),
                AppliedMetadata = JsonSerializer.Deserialize<AudioMetadataSnapshot>(reader.GetString(7), JsonOptions) ?? new(),
                IsRestored = reader.GetInt32(8) == 1
            });
        }

        return list;
    }

    public async Task MarkBackupRestoredAsync(string backupId, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE backup_history SET is_restored = 1 WHERE backup_id = $id;";
        cmd.Parameters.AddWithValue("$id", backupId);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task SaveFingerprintCacheAsync(string fingerprintHash, string candidatesJson, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO fingerprint_cache (fingerprint_hash, candidates_json, cached_utc)
            VALUES ($hash, $json, $ts)
            ON CONFLICT(fingerprint_hash) DO UPDATE SET
                candidates_json = excluded.candidates_json,
                cached_utc = excluded.cached_utc;
            """;
        cmd.Parameters.AddWithValue("$hash", fingerprintHash);
        cmd.Parameters.AddWithValue("$json", candidatesJson);
        cmd.Parameters.AddWithValue("$ts", DateTimeOffset.UtcNow.ToString("O"));
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task<string?> GetFingerprintCacheAsync(string fingerprintHash, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT candidates_json FROM fingerprint_cache WHERE fingerprint_hash = $hash LIMIT 1;";
        cmd.Parameters.AddWithValue("$hash", fingerprintHash);
        object? val = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return val as string;
    }

    public async Task ClearCacheAsync(CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM fingerprint_cache;";
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task DeleteTrackAsync(string id, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM tracks WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Clears pooled SQLite connections for this database file so Windows releases
    /// open handles to the database and any WAL/SHM sidecar files before deletion.
    /// </summary>
    public void ReleaseConnectionPool()
    {
        using var conn = new SqliteConnection(_connectionString);
        SqliteConnection.ClearPool(conn);
    }
}
