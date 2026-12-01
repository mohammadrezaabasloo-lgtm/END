using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;
namespace PMPaydar;

public static class Database
{
    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PaydarPM");
    public static string DatabasePath => Path.Combine(Folder, "pm-paydar.db");
    private static string ConnectionString => $"Data Source={DatabasePath};Foreign Keys=True;";
    private static SqliteConnection Open() { var c = new SqliteConnection(ConnectionString); c.Open(); return c; }

    public static void Init()
    {
        Directory.CreateDirectory(Folder);
        using var c = Open();
        // Upgrade the original v1 database without discarding its device or service history.
        if (TableExists(c, "Records") && !ColumnExists(c, "Records", "DeviceId") && !TableExists(c, "Records_Legacy"))
        {
            using var rename = c.CreateCommand(); rename.CommandText = "ALTER TABLE Records RENAME TO Records_Legacy"; rename.ExecuteNonQuery();
        }
        if (TableExists(c, "Devices"))
        {
            AddColumnIfMissing(c, "Devices", "Manufacturer", "TEXT NOT NULL DEFAULT ''");
            AddColumnIfMissing(c, "Devices", "Model", "TEXT NOT NULL DEFAULT ''");
            AddColumnIfMissing(c, "Devices", "Notes", "TEXT NOT NULL DEFAULT ''");
            AddColumnIfMissing(c, "Devices", "Code", "TEXT NOT NULL DEFAULT ''");
            AddColumnIfMissing(c, "Devices", "Location", "TEXT NOT NULL DEFAULT ''");
        }
        using (var q = c.CreateCommand())
        {
            q.CommandText = @"
CREATE TABLE IF NOT EXISTS Devices(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,Code TEXT NOT NULL DEFAULT '',Location TEXT NOT NULL DEFAULT '',Manufacturer TEXT NOT NULL DEFAULT '',Model TEXT NOT NULL DEFAULT '',Notes TEXT NOT NULL DEFAULT '');
CREATE TABLE IF NOT EXISTS Activities(Id INTEGER PRIMARY KEY AUTOINCREMENT,DeviceId INTEGER NOT NULL,Title TEXT NOT NULL,IntervalDays INTEGER NOT NULL,Instructions TEXT NOT NULL DEFAULT '',IsActive INTEGER NOT NULL DEFAULT 1,FOREIGN KEY(DeviceId) REFERENCES Devices(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS Records(Id INTEGER PRIMARY KEY AUTOINCREMENT,DeviceId INTEGER NOT NULL,ActivityId INTEGER NOT NULL,DateIso TEXT NOT NULL,Technician TEXT NOT NULL DEFAULT '',Description TEXT NOT NULL DEFAULT '',Result TEXT NOT NULL DEFAULT '',FOREIGN KEY(DeviceId) REFERENCES Devices(Id) ON DELETE CASCADE,FOREIGN KEY(ActivityId) REFERENCES Activities(Id) ON DELETE CASCADE);
CREATE INDEX IF NOT EXISTS IX_Records_Activity_Date ON Records(ActivityId,DateIso);
"; q.ExecuteNonQuery();
        }
        if (TableExists(c, "Records_Legacy")) MigrateLegacyRecords(c);
    }

    private static bool TableExists(SqliteConnection c,string table)
    {
        using var q=c.CreateCommand();q.CommandText="SELECT 1 FROM sqlite_master WHERE type='table' AND name=$n";q.Parameters.AddWithValue("$n",table);return q.ExecuteScalar()!=null;
    }
    private static bool ColumnExists(SqliteConnection c,string table,string column)
    {
        using var q=c.CreateCommand();q.CommandText=$"PRAGMA table_info({table})";using var r=q.ExecuteReader();while(r.Read())if(r.GetString(1)==column)return true;return false;
    }
    private static void AddColumnIfMissing(SqliteConnection c,string table,string column,string definition)
    {
        if(!ColumnExists(c,table,column)){using var q=c.CreateCommand();q.CommandText=$"ALTER TABLE {table} ADD COLUMN {column} {definition}";q.ExecuteNonQuery();}
    }
    private static void MigrateLegacyRecords(SqliteConnection c)
    {
        using var read=c.CreateCommand();read.CommandText="SELECT DeviceName,Activity,Date,Technician,Description FROM Records_Legacy ORDER BY Id";
        using var r=read.ExecuteReader();var legacy=new List<(string Device,string Activity,string Date,string Tech,string Description)>();
        while(r.Read())legacy.Add((r.IsDBNull(0)?"":r.GetString(0),r.IsDBNull(1)?"فعالیت قدیمی":r.GetString(1),r.IsDBNull(2)?"":r.GetString(2),r.IsDBNull(3)?"":r.GetString(3),r.IsDBNull(4)?"":r.GetString(4)));
        r.Close();
        foreach(var item in legacy)
        {
            long deviceId;
            using (var q = c.CreateCommand())
            {
                q.CommandText = "SELECT Id FROM Devices WHERE Name=$n LIMIT 1";
                q.Parameters.AddWithValue("$n", item.Device);
                var value = q.ExecuteScalar();
                if (value is null || value is DBNull)
                    continue;

                deviceId = Convert.ToInt64(value, CultureInfo.InvariantCulture);
            }

            long activityId;
            using (var q = c.CreateCommand())
            {
                q.CommandText = "SELECT Id FROM Activities WHERE DeviceId=$d AND Title=$t LIMIT 1";
                q.Parameters.AddWithValue("$d", deviceId);
                q.Parameters.AddWithValue("$t", item.Activity);

                var value = q.ExecuteScalar();
                if (value is null || value is DBNull)
                {
                    q.CommandText = @"INSERT INTO Activities
(DeviceId,Title,IntervalDays,Instructions,IsActive)
VALUES($d,$t,30,'فعالیت منتقل‌شده از نسخه قبلی؛ فاصله واقعی سرویس را تعیین و فعالیت را فعال کنید.',0);
SELECT last_insert_rowid();";
                    value = q.ExecuteScalar();
                }

                if (value is null || value is DBNull)
                    throw new InvalidOperationException("شناسه فعالیت منتقل‌شده از پایگاه داده دریافت نشد.");

                activityId = Convert.ToInt64(value, CultureInfo.InvariantCulture);
            }
            var validDate=DateTime.TryParseExact(item.Date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var greg) || PersianDate.TryParse(item.Date,out greg);
            var iso=PersianDate.ToIso(validDate?greg:DateTime.Today);
            var description=item.Description+(validDate?"":$" | تاریخ واردشده در نسخه قبلی قابل تبدیل نبود: {item.Date}");
            using var insert=c.CreateCommand();insert.CommandText="INSERT INTO Records(DeviceId,ActivityId,DateIso,Technician,Description,Result) VALUES($d,$a,$dt,$t,$x,'منتقل‌شده از نسخه قبلی')";insert.Parameters.AddWithValue("$d",deviceId);insert.Parameters.AddWithValue("$a",activityId);insert.Parameters.AddWithValue("$dt",iso);insert.Parameters.AddWithValue("$t",item.Tech);insert.Parameters.AddWithValue("$x",description);insert.ExecuteNonQuery();
        }
        using var mark=c.CreateCommand();mark.CommandText="ALTER TABLE Records_Legacy RENAME TO Records_Legacy_Archived";mark.ExecuteNonQuery();
    }

    public static List<Device> Devices()
    {
        using var c=Open(); using var q=c.CreateCommand(); q.CommandText="SELECT Id,Name,Code,Location,Manufacturer,Model,Notes FROM Devices ORDER BY Name";
        using var r=q.ExecuteReader(); var a=new List<Device>(); while(r.Read()) a.Add(new(){Id=r.GetInt64(0),Name=r.GetString(1),Code=r.IsDBNull(2)?"":r.GetString(2),Location=r.IsDBNull(3)?"":r.GetString(3),Manufacturer=r.IsDBNull(4)?"":r.GetString(4),Model=r.IsDBNull(5)?"":r.GetString(5),Notes=r.IsDBNull(6)?"":r.GetString(6)}); return a;
    }
    public static void SaveDevice(Device d)
    {
        using var c=Open(); using var q=c.CreateCommand();
        if(d.Id==0) q.CommandText="INSERT INTO Devices(Name,Code,Location,Manufacturer,Model,Notes) VALUES($n,$c,$l,$m,$mo,$no)";
        else { q.CommandText="UPDATE Devices SET Name=$n,Code=$c,Location=$l,Manufacturer=$m,Model=$mo,Notes=$no WHERE Id=$id"; q.Parameters.AddWithValue("$id",d.Id); }
        q.Parameters.AddWithValue("$n",d.Name);q.Parameters.AddWithValue("$c",d.Code);q.Parameters.AddWithValue("$l",d.Location);q.Parameters.AddWithValue("$m",d.Manufacturer);q.Parameters.AddWithValue("$mo",d.Model);q.Parameters.AddWithValue("$no",d.Notes);q.ExecuteNonQuery();
    }
    public static void DeleteDevice(long id){using var c=Open();using var q=c.CreateCommand();q.CommandText="DELETE FROM Devices WHERE Id=$id";q.Parameters.AddWithValue("$id",id);q.ExecuteNonQuery();}
    public static List<ActivityDefinition> Activities(long? deviceId=null)
    {
        using var c=Open();using var q=c.CreateCommand();q.CommandText="SELECT a.Id,a.DeviceId,d.Name,a.Title,a.IntervalDays,a.Instructions,a.IsActive FROM Activities a JOIN Devices d ON d.Id=a.DeviceId WHERE ($id IS NULL OR a.DeviceId=$id) ORDER BY d.Name,a.Title";q.Parameters.AddWithValue("$id",(object?)deviceId??DBNull.Value);
        using var r=q.ExecuteReader();var a=new List<ActivityDefinition>();while(r.Read())a.Add(new(){Id=r.GetInt64(0),DeviceId=r.GetInt64(1),DeviceName=r.GetString(2),Title=r.GetString(3),IntervalDays=r.GetInt32(4),Instructions=r.GetString(5),IsActive=r.GetInt64(6)==1});return a;
    }
    public static void SaveActivity(ActivityDefinition a)
    {
        using var c=Open();using var q=c.CreateCommand();
        if(a.Id==0)q.CommandText="INSERT INTO Activities(DeviceId,Title,IntervalDays,Instructions,IsActive) VALUES($d,$t,$i,$n,$a)";
        else{q.CommandText="UPDATE Activities SET DeviceId=$d,Title=$t,IntervalDays=$i,Instructions=$n,IsActive=$a WHERE Id=$id";q.Parameters.AddWithValue("$id",a.Id);}
        q.Parameters.AddWithValue("$d",a.DeviceId);q.Parameters.AddWithValue("$t",a.Title);q.Parameters.AddWithValue("$i",a.IntervalDays);q.Parameters.AddWithValue("$n",a.Instructions);q.Parameters.AddWithValue("$a",a.IsActive?1:0);q.ExecuteNonQuery();
    }
    public static void DeleteActivity(long id){using var c=Open();using var q=c.CreateCommand();q.CommandText="DELETE FROM Activities WHERE Id=$id";q.Parameters.AddWithValue("$id",id);q.ExecuteNonQuery();}
    public static List<MaintenanceRecord> Records(string? search=null)
    {
        using var c=Open();using var q=c.CreateCommand();q.CommandText=@"SELECT r.Id,r.DeviceId,r.ActivityId,d.Name,a.Title,r.DateIso,r.Technician,r.Description,r.Result FROM Records r JOIN Devices d ON d.Id=r.DeviceId JOIN Activities a ON a.Id=r.ActivityId WHERE ($s='' OR d.Name LIKE $like OR a.Title LIKE $like OR r.Technician LIKE $like OR r.Description LIKE $like) ORDER BY r.DateIso DESC,r.Id DESC";q.Parameters.AddWithValue("$s",search??"");q.Parameters.AddWithValue("$like",$"%{search??""}%");
        using var r=q.ExecuteReader();var a=new List<MaintenanceRecord>();while(r.Read())a.Add(new(){Id=r.GetInt64(0),DeviceId=r.GetInt64(1),ActivityId=r.GetInt64(2),DeviceName=r.GetString(3),ActivityName=r.GetString(4),DateIso=r.GetString(5),Technician=r.GetString(6),Description=r.GetString(7),Result=r.GetString(8)});return a;
    }
    public static void AddRecord(MaintenanceRecord r){using var c=Open();using var q=c.CreateCommand();q.CommandText="INSERT INTO Records(DeviceId,ActivityId,DateIso,Technician,Description,Result) VALUES($d,$a,$dt,$t,$x,$r)";q.Parameters.AddWithValue("$d",r.DeviceId);q.Parameters.AddWithValue("$a",r.ActivityId);q.Parameters.AddWithValue("$dt",r.DateIso);q.Parameters.AddWithValue("$t",r.Technician);q.Parameters.AddWithValue("$x",r.Description);q.Parameters.AddWithValue("$r",r.Result);q.ExecuteNonQuery();}
    public static void DeleteRecord(long id){using var c=Open();using var q=c.CreateCommand();q.CommandText="DELETE FROM Records WHERE Id=$id";q.Parameters.AddWithValue("$id",id);q.ExecuteNonQuery();}
    public static List<DueItem> DueItems()
    {
        var result=new List<DueItem>();
        using var c=Open();using var q=c.CreateCommand();q.CommandText=@"SELECT a.Id,a.DeviceId,d.Name,a.Title,a.IntervalDays,MAX(r.DateIso) FROM Activities a JOIN Devices d ON d.Id=a.DeviceId LEFT JOIN Records r ON r.ActivityId=a.Id AND r.Result='انجام شد' WHERE a.IsActive=1 GROUP BY a.Id,a.DeviceId,d.Name,a.Title,a.IntervalDays ORDER BY d.Name,a.Title";
        using var r=q.ExecuteReader();while(r.Read())
        {
            var last=r.IsDBNull(5)?(DateTime?)null:DateTime.ParseExact(r.GetString(5),"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            var due=(last??DateTime.Today).AddDays(last.HasValue?r.GetInt32(4):0);
            var remaining=(due.Date-DateTime.Today).Days;
            result.Add(new(){ActivityId=r.GetInt64(0),DeviceId=r.GetInt64(1),Device=r.GetString(2),Activity=r.GetString(3),LastService=last.HasValue?PersianDate.ToPersian(last.Value):"ثبت نشده",DueDate=PersianDate.ToPersian(due),DaysRemaining=remaining});
        }
        return result;
    }
    public static void Backup(string destination){using var c=Open();using var target=new SqliteConnection($"Data Source={destination}");target.Open();c.BackupDatabase(target);}
}
