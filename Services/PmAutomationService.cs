using Microsoft.Data.Sqlite;
using WallcretePM.Data;

namespace WallcretePM.Services;

public sealed record PmAutomationResult(int Created, int AlreadyProcessed, int InvalidPlans);

/// <summary>Creates one PM work order for each plan/due-date pair, without duplicates.</summary>
public static class PmAutomationService
{
    public static PmAutomationResult GenerateDueWorkOrders(DateTime? localToday = null)
    {
        var today = (localToday ?? DateTime.Today).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        using var c = Database.Open();
        using var tx = c.BeginTransaction();

        var plans = new List<(long Id, long EquipmentId, string Title, string Assignee, string Due, string Instructions, string Checklist)>();
        using (var q = c.CreateCommand())
        {
            q.Transaction = tx;
            q.CommandText = "SELECT Id,EquipmentId,Title,COALESCE(Assignee,''),NextDue,COALESCE(Instructions,''),COALESCE(Checklist,'') FROM PMPlans WHERE IsActive=1 AND EquipmentId IS NOT NULL AND NextDue IS NOT NULL AND trim(NextDue)<>'' AND NextDue<=$today ORDER BY NextDue,Id";
            q.Parameters.AddWithValue("$today", today);
            using var r = q.ExecuteReader();
            while (r.Read())
                plans.Add((r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6)));
        }

        int created = 0, processed = 0, invalid = 0;
        foreach (var p in plans)
        {
            if (!DateTime.TryParseExact(p.Due, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _))
            { invalid++; continue; }

            using (var exists = c.CreateCommand())
            {
                exists.Transaction = tx;
                exists.CommandText = "SELECT EXISTS(SELECT 1 FROM PMGenerationLog WHERE PlanId=$plan AND DueDate=$due) OR EXISTS(SELECT 1 FROM WorkOrders WHERE PlanId=$plan AND DueDate=$due AND Status NOT IN ('لغوشده'))";
                exists.Parameters.AddWithValue("$plan", p.Id);
                exists.Parameters.AddWithValue("$due", p.Due);
                if (Convert.ToInt32(exists.ExecuteScalar()) == 1)
                {
                    // Backfill the generation log for pre-existing manually generated work orders.
                    using var backfill = c.CreateCommand();
                    backfill.Transaction = tx;
                    backfill.CommandText = "INSERT OR IGNORE INTO PMGenerationLog(PlanId,DueDate,WorkOrderId,GeneratedAt) SELECT $plan,$due,Id,$at FROM WorkOrders WHERE PlanId=$plan AND DueDate=$due AND Status NOT IN ('لغوشده') ORDER BY Id DESC LIMIT 1";
                    backfill.Parameters.AddWithValue("$plan", p.Id); backfill.Parameters.AddWithValue("$due", p.Due); backfill.Parameters.AddWithValue("$at", DateTime.Now.ToString("s"));
                    backfill.ExecuteNonQuery();
                    processed++;
                    continue;
                }
            }

            var number = "PM-" + DateTime.Now.ToString("yyyyMMddHHmmssfff") + "-" + p.Id;
            long workOrderId;
            using (var insert = c.CreateCommand())
            {
                insert.Transaction = tx;
                insert.CommandText = "INSERT INTO WorkOrders(Number,EquipmentId,PlanId,Type,Priority,Status,Assignee,DueDate,Description,CreatedAt) VALUES($number,$equipment,$plan,'PM','متوسط','جدید',$assignee,$due,$description,$created); SELECT last_insert_rowid();";
                insert.Parameters.AddWithValue("$number", number);
                insert.Parameters.AddWithValue("$equipment", p.EquipmentId);
                insert.Parameters.AddWithValue("$plan", p.Id);
                insert.Parameters.AddWithValue("$assignee", p.Assignee);
                insert.Parameters.AddWithValue("$due", p.Due);
                insert.Parameters.AddWithValue("$description", (p.Instructions + Environment.NewLine + p.Checklist).Trim());
                insert.Parameters.AddWithValue("$created", DateTime.Now.ToString("s"));
                workOrderId = Convert.ToInt64(insert.ExecuteScalar());
            }
            using (var log = c.CreateCommand())
            {
                log.Transaction = tx;
                log.CommandText = "INSERT INTO PMGenerationLog(PlanId,DueDate,WorkOrderId,GeneratedAt) VALUES($plan,$due,$wo,$at)";
                log.Parameters.AddWithValue("$plan", p.Id); log.Parameters.AddWithValue("$due", p.Due); log.Parameters.AddWithValue("$wo", workOrderId); log.Parameters.AddWithValue("$at", DateTime.Now.ToString("s"));
                log.ExecuteNonQuery();
            }
            created++;
        }
        tx.Commit();
        return new PmAutomationResult(created, processed, invalid);
    }
}
