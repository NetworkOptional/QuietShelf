using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using QuietShelf.Core.Interfaces;

namespace QuietShelf.Data;

public sealed record StoragePaths(
    string DataDirectory,
    string DatabasePath,
    string CoverArtDirectory,
    string AutomaticBackupsDirectory)
{
    public static StoragePaths CreateDefault(string? baseDirectory = null)
    {
        string root = baseDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "com.networkoptional.quietshelf");

        return new StoragePaths(
            DataDirectory: root,
            DatabasePath: Path.Combine(root, "quietshelf.db"),
            CoverArtDirectory: Path.Combine(root, "covers"),
            AutomaticBackupsDirectory: Path.Combine(root, "backups"));
    }

    public void EnsureDirectoriesExist()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(CoverArtDirectory);
        Directory.CreateDirectory(AutomaticBackupsDirectory);
    }
}

public sealed class BackupIntegrityException(string message) : IOException(message);

/// <summary>
/// Implements WAL-safe online SQLite backup and verified restore using native BackupDatabase,
/// SHA-256 manifest validation and strict Zip Slip path-traversal checks.
/// </summary>
public sealed class SqliteBackupService(StoragePaths paths, string appVersion) : IBackupService
{
    private const string DatabaseEntryName = "quietshelf.db";
    private const string ManifestEntryName = "manifest.json";
    private const string CoversFolderPrefix = "covers/";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public async Task<string> CreateBackupAsync(string destinationZipPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationZipPath);
        paths.EnsureDirectoriesExist();

        if (!File.Exists(paths.DatabasePath))
        {
            throw new FileNotFoundException("QuietShelf database file does not exist.", paths.DatabasePath);
        }

        string tempDir = Path.Combine(Path.GetTempPath(), $"quietshelf-backup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            string snapshotDbPath = Path.Combine(tempDir, DatabaseEntryName);
            await CreateSqliteSnapshotAsync(paths.DatabasePath, snapshotDbPath, cancellationToken);

            int schemaVersion;
            await using (var checkConn = new SqliteConnection($"Data Source={snapshotDbPath};Mode=ReadOnly"))
            {
                await checkConn.OpenAsync(cancellationToken);
                schemaVersion = await DatabaseInitializer.ReadUserVersionAsync(checkConn, cancellationToken);
            }

            string dbHash = await ComputeSha256Async(snapshotDbPath, cancellationToken);
            var coverChecksums = new Dictionary<string, string>(StringComparer.Ordinal);

            string? targetParent = Path.GetDirectoryName(Path.GetFullPath(destinationZipPath));
            if (!string.IsNullOrEmpty(targetParent))
            {
                Directory.CreateDirectory(targetParent);
            }

            string tempZipPath = destinationZipPath + ".tmp";
            if (File.Exists(tempZipPath))
            {
                File.Delete(tempZipPath);
            }

            using (var archive = ZipFile.Open(tempZipPath, ZipArchiveMode.Create))
            {
                archive.CreateEntryFromFile(snapshotDbPath, DatabaseEntryName, CompressionLevel.Optimal);

                if (Directory.Exists(paths.CoverArtDirectory))
                {
                    foreach (string filePath in Directory.EnumerateFiles(paths.CoverArtDirectory))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        string fileName = Path.GetFileName(filePath);
                        string hash = await ComputeSha256Async(filePath, cancellationToken);
                        coverChecksums[fileName] = hash;
                        archive.CreateEntryFromFile(filePath, CoversFolderPrefix + fileName, CompressionLevel.Optimal);
                    }
                }

                var manifest = new BackupManifest(
                    AppVersion: appVersion,
                    SchemaVersion: schemaVersion,
                    CreatedUtc: DateTimeOffset.UtcNow,
                    DatabaseFileName: DatabaseEntryName,
                    DatabaseSha256: dbHash,
                    CoverArtChecksums: coverChecksums);

                var manifestEntry = archive.CreateEntry(ManifestEntryName, CompressionLevel.Optimal);
                await using var stream = manifestEntry.Open();
                await JsonSerializer.SerializeAsync(stream, manifest, JsonOptions, cancellationToken);
            }

            File.Move(tempZipPath, destinationZipPath, overwrite: true);
            return destinationZipPath;
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    public async Task<string> CreateAutomaticBackupAsync(string reasonSlug, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reasonSlug);
        paths.EnsureDirectoriesExist();

        string safeSlug = string.Concat(reasonSlug.Where(ch => char.IsAsciiLetterOrDigit(ch) || ch == '-' || ch == '_'));
        if (string.IsNullOrEmpty(safeSlug))
        {
            safeSlug = "auto";
        }

        string stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string fileName = $"quietshelf-{safeSlug}-{stamp}.qsbackup";
        string fullPath = Path.Combine(paths.AutomaticBackupsDirectory, fileName);
        return await CreateBackupAsync(fullPath, cancellationToken);
    }

    public async Task RestoreBackupAsync(string backupZipPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupZipPath);

        if (!File.Exists(backupZipPath))
        {
            throw new FileNotFoundException("Backup archive was not found.", backupZipPath);
        }

        paths.EnsureDirectoriesExist();
        string tempDir = Path.Combine(Path.GetTempPath(), $"quietshelf-restore-{Guid.NewGuid():N}");
        string stagingCovers = Path.Combine(tempDir, "covers");
        Directory.CreateDirectory(stagingCovers);

        try
        {
            BackupManifest manifest;
            string extractedDbPath = Path.Combine(tempDir, DatabaseEntryName);

            using (var archive = ZipFile.OpenRead(backupZipPath))
            {
                var manifestEntry = archive.GetEntry(ManifestEntryName)
                    ?? throw new BackupIntegrityException("Backup archive is missing manifest.json.");

                await using (var manifestStream = manifestEntry.Open())
                {
                    manifest = await JsonSerializer.DeserializeAsync<BackupManifest>(manifestStream, cancellationToken: cancellationToken)
                        ?? throw new BackupIntegrityException("Backup manifest could not be read.");
                }

                if (manifest.SchemaVersion > QuietShelfDbContext.CurrentSchemaVersion)
                {
                    throw new DatabaseSchemaTooNewException(manifest.SchemaVersion, QuietShelfDbContext.CurrentSchemaVersion);
                }

                if (string.IsNullOrWhiteSpace(manifest.DatabaseFileName) ||
                    manifest.DatabaseFileName.Contains('/') ||
                    manifest.DatabaseFileName.Contains('\\') ||
                    manifest.DatabaseFileName.Contains("..", StringComparison.Ordinal))
                {
                    throw new BackupIntegrityException("Backup manifest contains an invalid database filename.");
                }

                var dbEntry = archive.GetEntry(manifest.DatabaseFileName)
                    ?? throw new BackupIntegrityException("Backup archive is missing the database file.");

                dbEntry.ExtractToFile(extractedDbPath, overwrite: true);
                string actualDbHash = await ComputeSha256Async(extractedDbPath, cancellationToken);
                if (!string.Equals(actualDbHash, manifest.DatabaseSha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new BackupIntegrityException("Database checksum mismatch inside backup archive.");
                }

                await using (var verifyConn = new SqliteConnection($"Data Source={extractedDbPath};Mode=ReadOnly;Pooling=False"))
                {
                    await verifyConn.OpenAsync(cancellationToken);
                    int actualSchemaVersion = await DatabaseInitializer.ReadUserVersionAsync(verifyConn, cancellationToken);
                    if (actualSchemaVersion > QuietShelfDbContext.CurrentSchemaVersion)
                    {
                        throw new DatabaseSchemaTooNewException(actualSchemaVersion, QuietShelfDbContext.CurrentSchemaVersion);
                    }
                }

                string stagingCoversFull = Path.GetFullPath(stagingCovers) + Path.DirectorySeparatorChar;
                foreach ((string coverName, string expectedHash) in manifest.CoverArtChecksums)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (coverName.Contains('/') || coverName.Contains('\\') || coverName.Contains("..", StringComparison.Ordinal))
                    {
                        throw new BackupIntegrityException($"Unsafe cover art filename in manifest: {coverName}");
                    }

                    var coverEntry = archive.GetEntry(CoversFolderPrefix + coverName)
                        ?? throw new BackupIntegrityException($"Backup archive is missing cover art file: {coverName}");

                    string targetFile = Path.GetFullPath(Path.Combine(stagingCovers, coverName));
                    if (!targetFile.StartsWith(stagingCoversFull, StringComparison.Ordinal))
                    {
                        throw new BackupIntegrityException($"Unsafe cover art extraction path: {coverName}");
                    }

                    coverEntry.ExtractToFile(targetFile, overwrite: true);
                    string actualHash = await ComputeSha256Async(targetFile, cancellationToken);
                    if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new BackupIntegrityException($"Checksum mismatch for cover art file: {coverName}");
                    }
                }
            }

            if (File.Exists(paths.DatabasePath))
            {
                await CreateAutomaticBackupAsync("pre-restore", cancellationToken);
            }

            SqliteConnection.ClearAllPools();

            foreach (string sidecar in new[] { paths.DatabasePath + "-wal", paths.DatabasePath + "-shm" })
            {
                if (File.Exists(sidecar))
                {
                    File.Delete(sidecar);
                }
            }

            File.Copy(extractedDbPath, paths.DatabasePath, overwrite: true);

            if (Directory.Exists(paths.CoverArtDirectory))
            {
                foreach (string existingCover in Directory.EnumerateFiles(paths.CoverArtDirectory))
                {
                    File.Delete(existingCover);
                }
            }

            Directory.CreateDirectory(paths.CoverArtDirectory);
            foreach (string stagedCover in Directory.EnumerateFiles(stagingCovers))
            {
                string dest = Path.Combine(paths.CoverArtDirectory, Path.GetFileName(stagedCover));
                File.Copy(stagedCover, dest, overwrite: true);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static async Task CreateSqliteSnapshotAsync(string sourcePath, string destinationPath, CancellationToken cancellationToken)
    {
        await using var source = new SqliteConnection($"Data Source={sourcePath};Mode=ReadOnly;Pooling=False");
        await using var destination = new SqliteConnection($"Data Source={destinationPath};Pooling=False");
        await source.OpenAsync(cancellationToken);
        await destination.OpenAsync(cancellationToken);
        source.BackupDatabase(destination);
    }

    private static async Task<string> ComputeSha256Async(string filePath, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(filePath);
        byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexStringLower(hash);
    }
}
