using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using System.Data;
using System.IO;
using WallcretePM.Data;

namespace WallcretePM.Services;

public static class ExcelDataExchangeService
{
    private static readonly string[] EquipmentHeaders =
    ["کد تجهیز", "نام تجهیز", "دسته‌بندی", "محل استقرار", "بحرانیّت", "وضعیت", "تاریخ نصب", "مدل", "شماره سریال", "توضیحات"];

    public static void ExportFullWorkbook(string path)
    {
        using var c = Database.Open();
        using var wb = new XLWorkbook();
        AddQuerySheet(c, wb, "تجهیزات", "SELECT Id,Code AS [کد تجهیز],Name AS [نام تجهیز],Category AS [دسته‌بندی],Location AS [محل استقرار],Criticality AS [بحرانیّت],Status AS [وضعیت],InstallDate AS [تاریخ نصب],Model AS [مدل],SerialNumber AS [شماره سریال],Description AS [توضیحات],CreatedAt AS [تاریخ ثبت] FROM Equipment ORDER BY Id");
        AddQuerySheet(c, wb, "برنامه های PM", "SELECT p.Id,e.Code AS [کد تجهیز],e.Name AS [نام تجهیز],p.Title AS [عنوان برنامه],p.IntervalType AS [تناوب],p.IntervalDays AS [فاصله روز],p.Assignee AS [مسئول],p.LastDone AS [آخرین انجام],p.NextDue AS [سررسید بعدی],p.Instructions AS [دستورالعمل],p.Checklist AS [چک لیست],p.IsActive AS [فعال] FROM PMPlans p LEFT JOIN Equipment e ON e.Id=p.EquipmentId ORDER BY p.Id");
        AddQuerySheet(c, wb, "دستورکارها", "SELECT w.Id,w.Number AS [شماره دستورکار],e.Code AS [کد تجهیز],e.Name AS [نام تجهیز],w.Type AS [نوع],w.Priority AS [اولویت],w.Status AS [وضعیت],w.Assignee AS [مسئول],w.DueDate AS [سررسید],w.CompletedDate AS [تاریخ تکمیل],w.Cost AS [هزینه],w.DowntimeHours AS [ساعت توقف],w.Description AS [شرح],w.PartsUsed AS [قطعات مصرفی],w.CreatedAt AS [تاریخ ایجاد] FROM WorkOrders w LEFT JOIN Equipment e ON e.Id=w.EquipmentId ORDER BY w.Id");
        AddQuerySheet(c, wb, "قطعات یدکی", "SELECT Id,Code AS [کد قطعه],Name AS [نام قطعه],Unit AS [واحد],Stock AS [موجودی],MinStock AS [حداقل موجودی],UnitPrice AS [قیمت واحد],Location AS [محل نگهداری] FROM SpareParts ORDER BY Id");
        AddQuerySheet(c, wb, "گردش قطعات", "SELECT t.Id,p.Code AS [کد قطعه],p.Name AS [نام قطعه],w.Number AS [شماره دستورکار],t.Quantity AS [مقدار],t.Type AS [نوع گردش],t.Date AS [تاریخ],t.Note AS [یادداشت] FROM PartTransactions t LEFT JOIN SpareParts p ON p.Id=t.PartId LEFT JOIN WorkOrders w ON w.Id=t.WorkOrderId ORDER BY t.Id");
        AddQuerySheet(c, wb, "کاربران", "SELECT Id,FullName AS [نام و نام خانوادگی],UserName AS [نام کاربری],Mobile AS [همراه],Role AS [نقش],IsActive AS [فعال] FROM Users ORDER BY Id");
        AddQuerySheet(c, wb, "سوابق پیامک", "SELECT Id,CreatedAt AS [تاریخ],Receptor AS [گیرنده],Message AS [پیام],Category AS [دسته],Status AS [وضعیت],ProviderMessageId AS [شناسه سرویس],ProviderResponse AS [پاسخ سرویس] FROM SmsLog ORDER BY Id");
        AddQuerySheet(c, wb, "سوابق تغییرات", "SELECT Id,UserName AS [کاربر],Action AS [عملیات],Entity AS [بخش],EntityId AS [شناسه],At AS [زمان] FROM AuditLog ORDER BY Id");
        AddQuerySheet(c, wb, "تولید خودکار PM", "SELECT Id,PlanId AS [شناسه برنامه],DueDate AS [سررسید],WorkOrderId AS [شناسه دستورکار],GeneratedAt AS [زمان تولید] FROM PMGenerationLog ORDER BY Id");
        AddQuerySheet(c, wb, "تنظیمات", "SELECT Key AS [کلید],CASE WHEN lower(Key) LIKE '%api%' OR lower(Key) LIKE '%token%' OR lower(Key) LIKE '%password%' THEN '[محافظت‌شده]' ELSE Value END AS [مقدار] FROM AppSettings ORDER BY Key");
        var info = wb.Worksheets.Add("راهنما"); info.RightToLeft = true;
        info.Cell(1,1).Value = "گزارش جامع اطلاعات والکریت PM";
        info.Cell(2,1).Value = "تاریخ تهیه شمسی: " + JalaliDate.Today;
        info.Cell(3,1).Value = "این فایل برای مشاهده و تحلیل اطلاعات است؛ برای بازیابی کامل و بدون تغییر شناسه‌ها از نسخه پشتیبان SQLite با پسوند DB استفاده کنید.";
        info.Cell(4,1).Value = "هش رمز عبور کاربران و مقادیر محرمانه تنظیمات در این فایل درج نشده‌اند.";
        info.Column(1).Width = 110; info.Range(1,1,4,1).Style.Alignment.WrapText = true;
        info.Cell(1,1).Style.Font.Bold = true; info.Cell(1,1).Style.Font.FontSize = 16;
        wb.SaveAs(path);
    }

    public static void CreateEquipmentTemplate(string path)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("تجهیزات"); ws.RightToLeft = true;
        for (int i=0;i<EquipmentHeaders.Length;i++) ws.Cell(1,i+1).Value = EquipmentHeaders[i];
        StyleHeader(ws, EquipmentHeaders.Length);
        ws.SheetView.FreezeRows(1); ws.Range(1,1,2,EquipmentHeaders.Length).SetAutoFilter();
        ws.Columns().AdjustToContents();
        var help = wb.Worksheets.Add("راهنمای ورود"); help.RightToLeft = true;
        string[] lines = ["راهنمای ورود گروهی تجهیزات به والکریت PM", "ردیف اول و عنوان ستون‌ها را تغییر ندهید.", "کد تجهیز و نام تجهیز الزامی است و کد تجهیز باید یکتا باشد.", "در صورت تکراری بودن کد تجهیز در فایل یا سامانه، آن ردیف وارد نمی‌شود.", "تاریخ نصب را به‌صورت شمسی مانند ۱۴۰۵/۰۹/۱۱ یا میلادی به‌صورت 2026-12-02 وارد کنید.", "پس از تکمیل، فایل را با فرمت XLSX ذخیره و از گزینه ورود تجهیزات استفاده کنید."];
        for(int i=0;i<lines.Length;i++) help.Cell(i+1,1).Value=lines[i];
        help.Column(1).Width=105; help.Range(1,1,lines.Length,1).Style.Alignment.WrapText=true;
        help.Cell(1,1).Style.Font.Bold=true; help.Cell(1,1).Style.Font.FontSize=15;
        wb.SaveAs(path);
    }

    public static (int Imported, int Skipped, List<string> Errors) ImportEquipment(string path)
    {
        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheets.FirstOrDefault(x => x.Name == "تجهیزات") ?? wb.Worksheet(1);
        var headerMap = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        var lastCol = ws.Row(1).LastCellUsed()?.Address.ColumnNumber ?? 0;
        for(int col=1;col<=lastCol;col++)
        {
            var name=Normalize(ws.Cell(1,col).GetString());
            if(!string.IsNullOrWhiteSpace(name)) headerMap[name]=col;
        }
        string[] required = [Normalize("کد تجهیز"),Normalize("نام تجهیز")];
        foreach(var h in required) if(!headerMap.ContainsKey(h)) throw new InvalidDataException($"ستون الزامی «{h}» در فایل وجود ندارد.");
        var imported=0; var skipped=0; var errors=new List<string>();
        using var c=Database.Open(); using var tx=c.BeginTransaction();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lastRow=ws.LastRowUsed()?.RowNumber() ?? 1;
        for(int row=2;row<=lastRow;row++)
        {
            string Get(string header) => headerMap.TryGetValue(Normalize(header),out var col) ? ws.Cell(row,col).GetFormattedString().Trim() : "";
            var code=Get("کد تجهیز"); var name=Get("نام تجهیز");
            if(string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(name)) continue;
            if(string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) { skipped++; errors.Add($"ردیف {row}: کد و نام تجهیز باید تکمیل شوند."); continue; }
            if(!seen.Add(code)) { skipped++; errors.Add($"ردیف {row}: کد تجهیز «{code}» در همین فایل تکراری است."); continue; }
            using var exists=c.CreateCommand(); exists.Transaction=tx; exists.CommandText="SELECT 1 FROM Equipment WHERE Code=$code COLLATE NOCASE LIMIT 1"; exists.Parameters.AddWithValue("$code",code);
            if(exists.ExecuteScalar()!=null) { skipped++; errors.Add($"ردیف {row}: کد تجهیز «{code}» از قبل در سامانه ثبت شده است."); continue; }
            string install="";
            try { var raw=Get("تاریخ نصب"); if(!string.IsNullOrWhiteSpace(raw)) { var dateCol=headerMap.GetValueOrDefault(Normalize("تاریخ نصب")); if(dateCol>0 && ws.Cell(row,dateCol).TryGetValue<DateTime>(out var excelDate)) install=excelDate.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture); else install=JalaliDate.ToIso(raw); } }
            catch(Exception ex) { skipped++; errors.Add($"ردیف {row}: تاریخ نصب معتبر نیست ({ex.Message})."); continue; }
            using var cmd=c.CreateCommand(); cmd.Transaction=tx;
            cmd.CommandText="INSERT INTO Equipment(Code,Name,Category,Location,Criticality,Status,InstallDate,Model,SerialNumber,Description,CreatedAt) VALUES($code,$name,$category,$location,$criticality,$status,$date,$model,$serial,$description,$created)";
            cmd.Parameters.AddWithValue("$code",code); cmd.Parameters.AddWithValue("$name",name);
            cmd.Parameters.AddWithValue("$category",Get("دسته‌بندی")); cmd.Parameters.AddWithValue("$location",Get("محل استقرار"));
            cmd.Parameters.AddWithValue("$criticality",Get("بحرانیّت")); cmd.Parameters.AddWithValue("$status",string.IsNullOrWhiteSpace(Get("وضعیت"))?"فعال":Get("وضعیت"));
            cmd.Parameters.AddWithValue("$date",install); cmd.Parameters.AddWithValue("$model",Get("مدل"));
            cmd.Parameters.AddWithValue("$serial",Get("شماره سریال")); cmd.Parameters.AddWithValue("$description",Get("توضیحات"));
            cmd.Parameters.AddWithValue("$created",DateTime.Now.ToString("s")); cmd.ExecuteNonQuery(); imported++;
        }
        tx.Commit(); return (imported,skipped,errors);
    }


    private static readonly string[] PlanHeaders =
    ["کد تجهیز", "عنوان برنامه", "تناوب", "فاصله روز", "مسئول", "آخرین انجام", "سررسید بعدی", "دستورالعمل", "چک‌لیست", "وضعیت"];
    private static readonly string[] PartHeaders =
    ["کد قطعه", "نام قطعه", "واحد", "موجودی اولیه", "حداقل موجودی", "قیمت واحد", "محل نگهداری"];

    public static void CreatePlanTemplate(string path) => CreateImportTemplate(path, "برنامه های PM", PlanHeaders,
        ["قالب ورود گروهی برنامه‌های PM", "کد تجهیز باید دقیقاً با کد یکی از تجهیزات ثبت‌شده در سامانه مطابقت داشته باشد.", "کد تجهیز و عنوان برنامه الزامی هستند.", "فاصله روز باید عدد صحیح مثبت باشد؛ در صورت خالی بودن ۳۰ روز در نظر گرفته می‌شود.", "تاریخ‌ها را شمسی مانند ۱۴۰۵/۰۹/۱۱ یا میلادی مانند 2026-12-02 وارد کنید.", "وضعیت می‌تواند فعال یا غیرفعال باشد. برنامه تکراری برای یک تجهیز و عنوان وارد نمی‌شود."]);

    public static void CreatePartTemplate(string path) => CreateImportTemplate(path, "قطعات یدکی", PartHeaders,
        ["قالب ورود گروهی قطعات یدکی", "کد قطعه و نام قطعه الزامی و کد باید یکتا باشد.", "موجودی اولیه، حداقل موجودی و قیمت واحد باید عدد غیرمنفی باشند.", "ثبت موجودی اولیه به‌صورت گردش ورود در سوابق انبار نیز ثبت می‌شود.", "در صورت تکراری بودن کد قطعه در فایل یا سامانه، آن ردیف وارد نمی‌شود."]);

    private static void CreateImportTemplate(string path, string sheetName, string[] headers, string[] helpLines)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetName); ws.RightToLeft = true;
        for (int i = 0; i < headers.Length; i++) ws.Cell(1, i + 1).Value = headers[i];
        StyleHeader(ws, headers.Length); ws.SheetView.FreezeRows(1);
        ws.Range(1, 1, 2, headers.Length).SetAutoFilter(); ws.Columns().AdjustToContents();
        var help = wb.Worksheets.Add("راهنمای ورود"); help.RightToLeft = true;
        for (int i = 0; i < helpLines.Length; i++) help.Cell(i + 1, 1).Value = helpLines[i];
        help.Column(1).Width = 110; help.Range(1, 1, helpLines.Length, 1).Style.Alignment.WrapText = true;
        help.Cell(1, 1).Style.Font.Bold = true; help.Cell(1, 1).Style.Font.FontSize = 15;
        wb.SaveAs(path);
    }

    public static (int Imported, int Skipped, List<string> Errors) ImportPlans(string path)
    {
        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheets.FirstOrDefault(x => x.Name == "برنامه های PM") ?? wb.Worksheet(1);
        var map = ReadHeaders(ws);
        RequireHeaders(map, "کد تجهیز", "عنوان برنامه");
        var imported = 0; var skipped = 0; var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var c = Database.Open(); using var tx = c.BeginTransaction();
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
        for (int row = 2; row <= lastRow; row++)
        {
            string Get(string h) => GetCell(ws, map, row, h);
            var code = Get("کد تجهیز"); var title = Get("عنوان برنامه");
            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(title)) continue;
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(title)) { Skip($"ردیف {row}: کد تجهیز و عنوان برنامه الزامی است."); continue; }
            var key = code.Trim() + "|" + title.Trim();
            if (!seen.Add(key)) { Skip($"ردیف {row}: این برنامه در فایل تکراری است."); continue; }
            long equipmentId;
            using (var eq = c.CreateCommand())
            {
                eq.Transaction = tx; eq.CommandText = "SELECT Id FROM Equipment WHERE Code=$code COLLATE NOCASE LIMIT 1";
                eq.Parameters.AddWithValue("$code", code.Trim()); var value = eq.ExecuteScalar();
                if (value is null) { Skip($"ردیف {row}: تجهیز با کد «{code}» در سامانه پیدا نشد."); continue; }
                equipmentId = Convert.ToInt64(value);
            }
            using (var exists = c.CreateCommand())
            {
                exists.Transaction = tx; exists.CommandText = "SELECT 1 FROM PMPlans WHERE EquipmentId=$eq AND Title=$title COLLATE NOCASE LIMIT 1";
                exists.Parameters.AddWithValue("$eq", equipmentId); exists.Parameters.AddWithValue("$title", title.Trim());
                if (exists.ExecuteScalar() is not null) { Skip($"ردیف {row}: برنامه «{title}» برای این تجهیز قبلاً ثبت شده است."); continue; }
            }
            var intervalText = NormalizeDigits(Get("فاصله روز"));
            var days = 30;
            if (!string.IsNullOrWhiteSpace(intervalText) && !int.TryParse(intervalText, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out days))
            { Skip($"ردیف {row}: فاصله روز باید عدد صحیح مثبت باشد."); continue; }
            if (days < 1) { Skip($"ردیف {row}: فاصله روز باید عدد صحیح مثبت باشد."); continue; }
            string lastDone, nextDue;
            try { lastDone = ParseOptionalDate(ws, map, row, "آخرین انجام"); nextDue = ParseOptionalDate(ws, map, row, "سررسید بعدی"); }
            catch (Exception ex) { Skip($"ردیف {row}: تاریخ نامعتبر است؛ {ex.Message}"); continue; }
            var active = ParseActive(Get("وضعیت"));
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO PMPlans(EquipmentId,Title,IntervalType,IntervalDays,Assignee,LastDone,NextDue,Instructions,Checklist,IsActive) VALUES($eq,$title,$type,$days,$assignee,$last,$next,$instructions,$checklist,$active)";
            cmd.Parameters.AddWithValue("$eq", equipmentId); cmd.Parameters.AddWithValue("$title", title.Trim());
            cmd.Parameters.AddWithValue("$type", string.IsNullOrWhiteSpace(Get("تناوب")) ? "دوره دلخواه" : Get("تناوب"));
            cmd.Parameters.AddWithValue("$days", days); cmd.Parameters.AddWithValue("$assignee", Get("مسئول"));
            cmd.Parameters.AddWithValue("$last", lastDone); cmd.Parameters.AddWithValue("$next", nextDue);
            cmd.Parameters.AddWithValue("$instructions", Get("دستورالعمل")); cmd.Parameters.AddWithValue("$checklist", Get("چک‌لیست"));
            cmd.Parameters.AddWithValue("$active", active); cmd.ExecuteNonQuery(); imported++;
        }
        tx.Commit(); return (imported, skipped, errors);
        void Skip(string message) { skipped++; errors.Add(message); }
    }

    public static (int Imported, int Skipped, List<string> Errors) ImportParts(string path)
    {
        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheets.FirstOrDefault(x => x.Name == "قطعات یدکی") ?? wb.Worksheet(1);
        var map = ReadHeaders(ws); RequireHeaders(map, "کد قطعه", "نام قطعه");
        var imported = 0; var skipped = 0; var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var c = Database.Open(); using var tx = c.BeginTransaction();
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
        for (int row = 2; row <= lastRow; row++)
        {
            string Get(string h) => GetCell(ws, map, row, h);
            var code = Get("کد قطعه"); var name = Get("نام قطعه");
            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(name)) continue;
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) { Skip($"ردیف {row}: کد و نام قطعه الزامی است."); continue; }
            if (!seen.Add(code.Trim())) { Skip($"ردیف {row}: کد قطعه در فایل تکراری است."); continue; }
            if (!TryNonNegative(Get("موجودی اولیه"), out var stock) || !TryNonNegative(Get("حداقل موجودی"), out var minStock) || !TryNonNegative(Get("قیمت واحد"), out var price))
            { Skip($"ردیف {row}: موجودی، حداقل موجودی و قیمت باید عدد غیرمنفی باشند."); continue; }
            using (var exists = c.CreateCommand())
            {
                exists.Transaction = tx; exists.CommandText = "SELECT 1 FROM SpareParts WHERE Code=$code COLLATE NOCASE LIMIT 1";
                exists.Parameters.AddWithValue("$code", code.Trim());
                if (exists.ExecuteScalar() is not null) { Skip($"ردیف {row}: کد قطعه «{code}» قبلاً ثبت شده است."); continue; }
            }
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO SpareParts(Code,Name,Unit,Stock,MinStock,UnitPrice,Location) VALUES($code,$name,$unit,$stock,$min,$price,$loc)";
            cmd.Parameters.AddWithValue("$code", code.Trim()); cmd.Parameters.AddWithValue("$name", name.Trim());
            cmd.Parameters.AddWithValue("$unit", string.IsNullOrWhiteSpace(Get("واحد")) ? "عدد" : Get("واحد"));
            cmd.Parameters.AddWithValue("$stock", stock); cmd.Parameters.AddWithValue("$min", minStock); cmd.Parameters.AddWithValue("$price", price);
            cmd.Parameters.AddWithValue("$loc", Get("محل نگهداری")); cmd.ExecuteNonQuery();
            using var idCommand = c.CreateCommand(); idCommand.Transaction = tx; idCommand.CommandText = "SELECT last_insert_rowid()";
            var partId = Convert.ToInt64(idCommand.ExecuteScalar());
            if (stock > 0)
            {
                using var movement = c.CreateCommand(); movement.Transaction = tx;
                movement.CommandText = "INSERT INTO PartTransactions(PartId,Quantity,Type,Date,Note) VALUES($part,$qty,'ورود',$date,'موجودی اولیه از ورود گروهی Excel')";
                movement.Parameters.AddWithValue("$part", partId); movement.Parameters.AddWithValue("$qty", stock);
                movement.Parameters.AddWithValue("$date", DateTime.Now.ToString("s")); movement.ExecuteNonQuery();
            }
            imported++;
        }
        tx.Commit(); return (imported, skipped, errors);
        void Skip(string message) { skipped++; errors.Add(message); }
    }

    private static Dictionary<string, int> ReadHeaders(IXLWorksheet ws)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var lastCol = ws.Row(1).LastCellUsed()?.Address.ColumnNumber ?? 0;
        for (int col = 1; col <= lastCol; col++) { var header = Normalize(ws.Cell(1, col).GetString()); if (!string.IsNullOrWhiteSpace(header)) map[header] = col; }
        return map;
    }
    private static void RequireHeaders(Dictionary<string, int> map, params string[] required)
    { foreach (var header in required) if (!map.ContainsKey(Normalize(header))) throw new InvalidDataException($"ستون الزامی «{header}» در فایل وجود ندارد."); }
    private static string GetCell(IXLWorksheet ws, Dictionary<string, int> map, int row, string header)
        => map.TryGetValue(Normalize(header), out var col) ? ws.Cell(row, col).GetFormattedString().Trim() : "";
    private static string ParseOptionalDate(IXLWorksheet ws, Dictionary<string, int> map, int row, string header)
    {
        if (!map.TryGetValue(Normalize(header), out var col)) return "";
        var cell = ws.Cell(row, col); if (cell.IsEmpty()) return "";
        if (cell.TryGetValue<DateTime>(out var date)) return date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        return JalaliDate.ToIso(cell.GetFormattedString());
    }
    private static bool ParseActive(string value)
    {
        var v = Normalize(value);
        return !(v is "غیرفعال" or "0" or "false" or "no" or "خیر");
    }
    private static string NormalizeDigits(string value)
    {
        var b = new System.Text.StringBuilder(value.Length);
        foreach (var ch in value) b.Append(ch switch { >= '\u06F0' and <= '\u06F9' => (char)('0' + ch - '\u06F0'), >= '\u0660' and <= '\u0669' => (char)('0' + ch - '\u0660'), _ => ch });
        return b.ToString().Trim();
    }
    private static bool TryNonNegative(string value, out double result)
    {
        value = NormalizeDigits(value).Replace(",", "");
        if (string.IsNullOrWhiteSpace(value)) { result = 0; return true; }
        return double.TryParse(value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out result) && result >= 0 && double.IsFinite(result);
    }

    private static string Normalize(string value) => value.Trim().Replace('ي','ی').Replace('ك','ک').Replace(" ","").Replace("‌","");
    private static void AddQuerySheet(SqliteConnection c, XLWorkbook wb, string name, string sql)
    {
        using var cmd=c.CreateCommand(); cmd.CommandText=sql; using var reader=cmd.ExecuteReader();
        var table=new DataTable(); table.Load(reader);
        var ws=wb.Worksheets.Add(name); ws.RightToLeft=true;
        ws.Cell(1,1).Value=name+" | والکریت PM"; ws.Range(1,1,1,Math.Max(1,table.Columns.Count)).Merge();
        ws.Cell(1,1).Style.Font.Bold=true; ws.Cell(1,1).Style.Font.FontSize=15;
        ws.Cell(2,1).Value="تاریخ تهیه: "+JalaliDate.Today; ws.Range(2,1,2,Math.Max(1,table.Columns.Count)).Merge();
        for(int col=0;col<table.Columns.Count;col++) ws.Cell(4,col+1).Value=table.Columns[col].ColumnName;
        StyleHeader(ws,table.Columns.Count,4);
        for(int row=0;row<table.Rows.Count;row++) for(int col=0;col<table.Columns.Count;col++)
        {
            var value=table.Rows[row][col]; if(value==DBNull.Value) continue;
            ws.Cell(row+5,col+1).Value=XLCellValue.FromObject(value);
        }
        ws.SheetView.FreezeRows(4);
        if(table.Columns.Count>0) ws.Range(4,1,Math.Max(4,table.Rows.Count+4),table.Columns.Count).SetAutoFilter();
        ws.Columns().AdjustToContents();
    }
    private static void StyleHeader(IXLWorksheet ws,int columns,int headerRow=1)
    {
        if(columns<=0)return;
        var header=ws.Range(headerRow,1,headerRow,columns); header.Style.Font.Bold=true;
        header.Style.Font.FontColor=XLColor.White; header.Style.Fill.BackgroundColor=XLColor.FromHtml("#243B5A");
        header.Style.Alignment.Horizontal=XLAlignmentHorizontalValues.Center;
    }
}
