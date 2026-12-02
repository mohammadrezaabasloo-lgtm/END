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
}
