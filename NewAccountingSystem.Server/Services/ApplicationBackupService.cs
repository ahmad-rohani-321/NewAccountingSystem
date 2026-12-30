using System.IO.Compression;
using NewAccountingSystem.Server.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace NewAccountingSystem.Server.Services;

public sealed class ApplicationBackupService(IWebHostEnvironment environment, SqliteConnectionStringBuilder databaseOptions)
{
    private string DataRoot => Path.Combine(environment.ContentRootPath, "App_Data");
    private string LiveFolder(string folder) => Path.Combine(DataRoot, folder == "Items" ? "ItemImages" : folder);

    public const long MaxArchiveSize = 512L * 1024 * 1024;
    private const long MaxExtractedSize = 2L * 1024 * 1024 * 1024;
    private const string DatabaseEntry = "AccountingSystemDatabase.db";
    private static readonly string[] UploadFolders = ["Items", "Profiles", "Journal"];
    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".gif", ".webp"];

    public Stream CreateProtectedBackup(string password)
    {
        using var archive = CreateBackup();
        var result = BackupEncryption.Encrypt(archive, password);
        if (result.Length <= MaxArchiveSize) return result;
        result.Dispose();
        throw new InvalidDataException("Archive exceeds restore size limit.");
    }

    private Stream CreateBackup()
    {
        using var workspace = new TemporaryDirectory(Path.GetTempPath());
        var database = Path.Combine(workspace.Path, DatabaseEntry);
        CopyDatabase(databaseOptions.DataSource, database);

        var output = new FileStream(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".zip"),
            FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose);
        try
        {
            using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
            {
                long total = new FileInfo(database).Length;
                if (total > MaxExtractedSize) throw new InvalidDataException();
                archive.CreateEntryFromFile(database, DatabaseEntry);
                foreach (var folder in UploadFolders)
                {
                    var path = LiveFolder(folder);
                    if (!Directory.Exists(path))
                    {
                        continue;
                    }
                    if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException();
                    foreach (var file in Directory.EnumerateFiles(path))
                    {
                        var name = Path.GetFileName(file);
                        if (IsUploadName(name) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0)
                        {
                            total += new FileInfo(file).Length;
                            if (total > MaxExtractedSize) throw new InvalidDataException();
                            archive.CreateEntryFromFile(file, $"{folder}/{name}");
                        }
                    }
                }
            }
            output.Position = 0;
            return output;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    public async Task RestoreAsync(IFormFile file, string? password, CancellationToken cancellationToken)
    {
        using var workspace = new TemporaryDirectory(environment.ContentRootPath);
        var incoming = Directory.CreateDirectory(Path.Combine(workspace.Path, "incoming")).FullName;
        foreach (var folder in UploadFolders)
        {
            Directory.CreateDirectory(Path.Combine(incoming, folder));
        }
        using (var upload = file.OpenReadStream())
        {
            if (password != null)
            {
                await using var decrypted = new FileStream(Path.Combine(workspace.Path, "contents.zip"),
                    FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose);
                await BackupEncryption.DecryptAsync(upload, decrypted, password, cancellationToken);
                decrypted.Position = 0;
                await ExtractAsync(decrypted, incoming, cancellationToken);
            }
            else
            {
                await ExtractAsync(upload, incoming, cancellationToken);
            }
        }
        var database = Path.Combine(incoming, DatabaseEntry);
        ValidateDatabase(database);
        cancellationToken.ThrowIfCancellationRequested();
        ReplaceData(workspace, incoming);
    }

    public async Task ResetAsync(CancellationToken cancellationToken)
    {
        using var workspace = new TemporaryDirectory(environment.ContentRootPath);
        var incoming = Directory.CreateDirectory(Path.Combine(workspace.Path, "incoming")).FullName;
        foreach (var folder in UploadFolders)
        {
            var target = Directory.CreateDirectory(Path.Combine(incoming, folder)).FullName;
            var placeholder = Path.Combine(LiveFolder(folder), ".gitkeep");
            if (File.Exists(placeholder))
            {
                File.Copy(placeholder, Path.Combine(target, ".gitkeep"));
            }
        }

        var defaultImage = Path.Combine(LiveFolder("Items"), "default.png");
        if (File.Exists(defaultImage))
        {
            File.Copy(defaultImage, Path.Combine(incoming, "Items", "default.png"));
        }

        var options = new SqliteConnectionStringBuilder(databaseOptions.ConnectionString)
        {
            DataSource = Path.Combine(incoming, DatabaseEntry),
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        };
        var database = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(options.ConnectionString)
            .ReplaceService<Microsoft.EntityFrameworkCore.Infrastructure.IModelCustomizer, JournalMapping>()
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options;
        await using (var context = new ApplicationDbContext(database))
        {
            await context.Database.MigrateAsync(cancellationToken);
            if (await context.Users.AnyAsync(cancellationToken))
            {
                throw new InvalidDataException("A reset database must have no user accounts.");
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        ReplaceData(workspace, incoming);
    }

    private void ReplaceData(TemporaryDirectory workspace, string incoming)
    {
        var database = Path.Combine(incoming, DatabaseEntry);
        var previous = Directory.CreateDirectory(Path.Combine(workspace.Path, "previous")).FullName;
        var oldDatabase = Path.Combine(previous, DatabaseEntry);
        CopyDatabase(databaseOptions.DataSource, oldDatabase);
        Directory.CreateDirectory(DataRoot);
        SqliteConnection.ClearAllPools();
        var movedFolders = new List<string>();
        var installedFolders = new List<string>();
        var databaseStarted = false;
        try
        {
            foreach (var folder in UploadFolders)
            {
                var live = LiveFolder(folder);
                if (Directory.Exists(live))
                {
                    if (File.GetAttributes(live).HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException();
                    Directory.Move(live, Path.Combine(previous, folder));
                    movedFolders.Add(folder);
                }
                Directory.Move(Path.Combine(incoming, folder), live);
                installedFolders.Add(folder);
            }
            databaseStarted = true;
            CopyDatabase(database, databaseOptions.DataSource);
        }
        catch
        {
            try
            {
                foreach (var folder in installedFolders)
                {
                    Directory.Move(LiveFolder(folder), Path.Combine(incoming, folder));
                }
                foreach (var folder in movedFolders)
                {
                    Directory.Move(Path.Combine(previous, folder), LiveFolder(folder));
                }
                if (databaseStarted)
                {
                    CopyDatabase(oldDatabase, databaseOptions.DataSource);
                }
            }
            catch
            {
                workspace.Keep = true;
                throw new IOException($"Restore rollback failed. Recovery files are in {workspace.Path}.");
            }
            throw;
        }
    }

    private static async Task ExtractAsync(Stream source, string destination, CancellationToken cancellationToken)
    {
        using var archive = ReadArchive(source);
        var entries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var parts = entry.FullName.Split('/');
            if (!entries.Add(entry.FullName) ||
                (entry.FullName != DatabaseEntry &&
                    (parts.Length != 2 || !UploadFolders.Contains(parts[0]) || !IsUploadName(parts[1]))) ||
                entry.Length < 0 || entry.Length > MaxExtractedSize - total)
            {
                throw new InvalidDataException();
            }
            total += entry.Length;

            using var input = entry.Open();
            await using var output = new FileStream(Path.Combine(destination, Path.Combine(parts)), FileMode.CreateNew);
            var remaining = entry.Length;
            var buffer = new byte[65536];
            while (remaining > 0)
            {
                var count = await input.ReadAsync(buffer.AsMemory(0, (int)Math.Min(remaining, buffer.Length)), cancellationToken);
                if (count == 0)
                {
                    throw new InvalidDataException();
                }
                await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                remaining -= count;
            }
            if (input.ReadByte() != -1)
            {
                throw new InvalidDataException();
            }
        }

        if (!entries.Contains(DatabaseEntry))
        {
            throw new InvalidDataException();
        }
    }

    private static ZipArchive ReadArchive(Stream source)
    {
        try
        {
            return new ZipArchive(source, ZipArchiveMode.Read);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new InvalidDataException("Invalid ZIP directory.", ex);
        }
    }

    private void ValidateDatabase(string file)
    {
        using var backup = OpenDatabase(file, SqliteOpenMode.ReadOnly);
        using var current = OpenDatabase(databaseOptions.DataSource, SqliteOpenMode.ReadOnly);
        using var check = backup.CreateCommand();
        check.CommandText = "PRAGMA trusted_schema=OFF";
        check.ExecuteNonQuery();
        check.CommandText = "PRAGMA quick_check";
        if (!string.Equals(check.ExecuteScalar() as string, "ok", StringComparison.Ordinal) ||
            !ReadSchema(backup).SequenceEqual(ReadSchema(current)))
        {
            throw new InvalidDataException();
        }
    }

    private static List<string> ReadSchema(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT type || ':' || name || ':' || COALESCE(sql, '') FROM sqlite_master
            WHERE name NOT GLOB 'sqlite_*' AND name <> '__EFMigrationsLock'
            UNION ALL
            SELECT 'migration:' || MigrationId FROM __EFMigrationsHistory
            ORDER BY 1;
            """;
        using var reader = command.ExecuteReader();
        var schema = new List<string>();
        while (reader.Read())
        {
            var definition = reader.GetString(0).ReplaceLineEndings("\n");
            // These exact objects are installed lazily on the first grant or share posting.
            // A fresh reset has neither. Never skip an object solely by its name.
            if (!OptionalSchema.Contains(definition)) schema.Add(definition);
        }
        return schema;
    }

    private static readonly HashSet<string> OptionalSchema = new(StringComparer.Ordinal)
    {
        "table:PanelGrantRecipients:CREATE TABLE PanelGrantRecipients (\n" +
        "    GrantId INTEGER PRIMARY KEY REFERENCES UserPermissions(ID) ON DELETE CASCADE,\n" +
        "    UserId TEXT NOT NULL REFERENCES Users(Id) ON DELETE CASCADE\n)",
        "index:IX_PanelGrantRecipients_UserId:CREATE INDEX IX_PanelGrantRecipients_UserId ON PanelGrantRecipients(UserId)",
        "table:ShareJournalEntries:CREATE TABLE ShareJournalEntries (\n" +
        "    EntryId INTEGER PRIMARY KEY REFERENCES JournalEntries(ID) ON DELETE CASCADE\n)"
    };

    private void CopyDatabase(string source, string destination)
    {
        using var from = OpenDatabase(source, SqliteOpenMode.ReadOnly);
        using var to = OpenDatabase(destination, SqliteOpenMode.ReadWriteCreate);
        from.BackupDatabase(to);
    }

    private SqliteConnection OpenDatabase(string file, SqliteOpenMode mode)
    {
        var options = new SqliteConnectionStringBuilder(databaseOptions.ConnectionString)
        {
            DataSource = file,
            Mode = mode,
            Pooling = false
        };
        var connection = new SqliteConnection(options.ConnectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static bool IsUploadName(string name)
    {
        return name == ".gitkeep" || (name.Length > 0 && !name.Contains('\\') && !name.EndsWith(' ') &&
            !name.Contains(':') && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
            ImageExtensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase));
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory(string parent)
        {
            Path = Directory.CreateDirectory(System.IO.Path.Combine(parent, ".backup-" + Guid.NewGuid())).FullName;
        }

        public string Path { get; }
        public bool Keep { get; set; }

        public void Dispose()
        {
            if (!Keep)
            {
                try { Directory.Delete(Path, recursive: true); }
                catch (IOException) { /* A cleanup failure must not report a completed restore as failed. */ }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
