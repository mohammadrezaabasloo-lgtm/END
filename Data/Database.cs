using Microsoft.Data.Sqlite;
using System.IO;
namespace WallcretePM.Data;
public static class Database
{
    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WallcretePM");
    public static string DbPath => Path.Combine(Folder, "wallcrete-pm.db");
    public static SqliteConnection Open()
    {
        Directory.CreateDirectory(Folder);
        var c = new SqliteConnection($"Data Source={DbPath};Foreign Keys=True");
        c.Open(); return c;
    }
    public static void Initialize()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
        PRAGMA journal_mode=WAL;
        CREATE TABLE IF NOT EXISTS Equipment(
          Id INTEGER PRIMARY KEY AUTOINCREMENT, Code TEXT NOT NULL UNIQUE, Name TEXT NOT NULL,
          Category TEXT, Location TEXT, Criticality TEXT, Status TEXT, InstallDate TEXT,
          Model TEXT, SerialNumber TEXT, Description TEXT, CreatedAt TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS PMPlans(
          Id INTEGER PRIMARY KEY AUTOINCREMENT, EquipmentId INTEGER, Title TEXT NOT NULL,
          IntervalType TEXT, IntervalDays INTEGER DEFAULT 30, Assignee TEXT, LastDone TEXT,
          NextDue TEXT, Instructions TEXT, Checklist TEXT, IsActive INTEGER DEFAULT 1,
          FOREIGN KEY(EquipmentId) REFERENCES Equipment(Id));
        CREATE TABLE IF NOT EXISTS WorkOrders(
          Id INTEGER PRIMARY KEY AUTOINCREMENT, Number TEXT NOT NULL UNIQUE, EquipmentId INTEGER,
          PlanId INTEGER, Type TEXT, Priority TEXT, Status TEXT, Assignee TEXT, DueDate TEXT,
          CompletedDate TEXT, Cost REAL DEFAULT 0, DowntimeHours REAL DEFAULT 0,
          Description TEXT, PartsUsed TEXT, CreatedAt TEXT NOT NULL,
          FOREIGN KEY(EquipmentId) REFERENCES Equipment(Id), FOREIGN KEY(PlanId) REFERENCES PMPlans(Id));
        CREATE TABLE IF NOT EXISTS SpareParts(
          Id INTEGER PRIMARY KEY AUTOINCREMENT, Code TEXT UNIQUE, Name TEXT NOT NULL, Unit TEXT,
          Stock REAL DEFAULT 0, MinStock REAL DEFAULT 0, UnitPrice REAL DEFAULT 0, Location TEXT);
        CREATE TABLE IF NOT EXISTS PartTransactions(
          Id INTEGER PRIMARY KEY AUTOINCREMENT, PartId INTEGER NOT NULL, WorkOrderId INTEGER,
          Quantity REAL NOT NULL, Type TEXT NOT NULL, Date TEXT NOT NULL, Note TEXT,
          FOREIGN KEY(PartId) REFERENCES SpareParts(Id), FOREIGN KEY(WorkOrderId) REFERENCES WorkOrders(Id));
        CREATE TABLE IF NOT EXISTS Users(
          Id INTEGER PRIMARY KEY AUTOINCREMENT, FullName TEXT NOT NULL, UserName TEXT UNIQUE,
          PasswordHash TEXT, Mobile TEXT, Role TEXT, IsActive INTEGER DEFAULT 1);
        CREATE TABLE IF NOT EXISTS AppSettings(Key TEXT PRIMARY KEY, Value TEXT);
        CREATE TABLE IF NOT EXISTS AuditLog(Id INTEGER PRIMARY KEY AUTOINCREMENT, UserName TEXT, Action TEXT, Entity TEXT, EntityId INTEGER, At TEXT);
        CREATE TABLE IF NOT EXISTS SmsLog(Id INTEGER PRIMARY KEY AUTOINCREMENT, CreatedAt TEXT NOT NULL, Receptor TEXT NOT NULL, Message TEXT NOT NULL, Category TEXT, Status TEXT NOT NULL, ProviderMessageId TEXT, ProviderResponse TEXT, ReferenceKey TEXT UNIQUE);
        CREATE TABLE IF NOT EXISTS PMGenerationLog(
          Id INTEGER PRIMARY KEY AUTOINCREMENT, PlanId INTEGER NOT NULL, DueDate TEXT NOT NULL,
          WorkOrderId INTEGER NOT NULL, GeneratedAt TEXT NOT NULL,
          UNIQUE(PlanId,DueDate),
          FOREIGN KEY(PlanId) REFERENCES PMPlans(Id), FOREIGN KEY(WorkOrderId) REFERENCES WorkOrders(Id));
        """;
        cmd.ExecuteNonQuery();
        using var count = c.CreateCommand(); count.CommandText = "SELECT COUNT(*) FROM Users";
        if (Convert.ToInt64(count.ExecuteScalar()) == 0)
        {
            using var seed = c.CreateCommand();
            seed.CommandText = "INSERT INTO Users(FullName,UserName,PasswordHash,Role) VALUES('مدیر سیستم','admin',$hash,'مدیر')";
            seed.Parameters.AddWithValue("$hash", Security.PasswordHash("ChangeMe123!"));
            seed.ExecuteNonQuery();
        }
    }

    public static void BackupTo(string destinationPath)
    {
        if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("مسیر فایل پشتیبان معتبر نیست.");
        var fullDestination = Path.GetFullPath(destinationPath);
        if (string.Equals(fullDestination, Path.GetFullPath(DbPath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("مسیر فایل پشتیبان نمی‌تواند با مسیر پایگاه داده فعال یکسان باشد.");
        Directory.CreateDirectory(Path.GetDirectoryName(fullDestination)!);
        if (File.Exists(fullDestination)) File.Delete(fullDestination);
        if (File.Exists(fullDestination + "-wal")) File.Delete(fullDestination + "-wal");
        if (File.Exists(fullDestination + "-shm")) File.Delete(fullDestination + "-shm");
        using var source = new SqliteConnection($"Data Source={DbPath};Mode=ReadWrite;Cache=Private");
        source.Open();
        using var destination = new SqliteConnection($"Data Source={destinationPath};Mode=ReadWriteCreate;Cache=Private");
        destination.Open();
        source.BackupDatabase(destination);
        using var verify = destination.CreateCommand();
        verify.CommandText = "PRAGMA integrity_check;";
        var result = Convert.ToString(verify.ExecuteScalar());
        if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("اعتبارسنجی فایل پشتیبان ناموفق بود: " + result);
    }

    public static string RestoreFrom(string backupPath)
    {
        if (string.IsNullOrWhiteSpace(backupPath) || !File.Exists(backupPath))
            throw new FileNotFoundException("فایل پشتیبان پیدا نشد.", backupPath);
        var fullBackup = Path.GetFullPath(backupPath);
        if (string.Equals(fullBackup, Path.GetFullPath(DbPath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("فایل انتخاب‌شده همان پایگاه داده فعال است.");

        // Validate the selected backup before touching the live database.
        using (var checkConnection = new SqliteConnection($"Data Source={fullBackup};Mode=ReadOnly;Cache=Private"))
        {
            checkConnection.Open();
            using var integrity = checkConnection.CreateCommand();
            integrity.CommandText = "PRAGMA integrity_check;";
            var result = Convert.ToString(integrity.ExecuteScalar());
            if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("فایل انتخاب‌شده پایگاه داده سالمی نیست: " + result);

            using var tables = checkConnection.CreateCommand();
            tables.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('Equipment','PMPlans','WorkOrders','SpareParts','PartTransactions','Users','AppSettings','AuditLog');";
            if (Convert.ToInt32(tables.ExecuteScalar()) < 8)
                throw new InvalidDataException("ساختار فایل انتخاب‌شده با پایگاه داده والکریت PM مطابقت ندارد.");
        }

        // Keep a safety copy of the current database before restoring.
        var safetyFolder = Path.Combine(Path.GetDirectoryName(DbPath)!, "Backups");
        Directory.CreateDirectory(safetyFolder);
        var safetyPath = Path.Combine(safetyFolder, $"BeforeRestore-{DateTime.Now:yyyyMMdd-HHmmssfff}.db");
        BackupTo(safetyPath);

        // Build and validate a temporary database first; the live file is not replaced
        // until the restored copy passes integrity checks.
        var tempPath = Path.Combine(Path.GetDirectoryName(DbPath)!, $"restore-{Guid.NewGuid():N}.db");
        try
        {
            SqliteConnection.ClearAllPools();
            using (var source = new SqliteConnection($"Data Source={fullBackup};Mode=ReadOnly;Cache=Private"))
            using (var destination = new SqliteConnection($"Data Source={tempPath};Mode=ReadWriteCreate;Cache=Private"))
            {
                source.Open();
                destination.Open();
                source.BackupDatabase(destination);
                using var verify = destination.CreateCommand();
                verify.CommandText = "PRAGMA integrity_check;";
                var finalResult = Convert.ToString(verify.ExecuteScalar());
                if (!string.Equals(finalResult, "ok", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("اعتبارسنجی نسخه بازیابی‌شده ناموفق بود: " + finalResult);
            }

            SqliteConnection.ClearAllPools();
            var walPath = DbPath + "-wal";
            var shmPath = DbPath + "-shm";
            if (File.Exists(walPath)) File.Delete(walPath);
            if (File.Exists(shmPath)) File.Delete(shmPath);

            if (File.Exists(DbPath)) File.Replace(tempPath, DbPath, null);
            else File.Move(tempPath, DbPath);

            return safetyPath;
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }
}
