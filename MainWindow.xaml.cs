using Microsoft.Data.Sqlite;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using ClosedXML.Excel;
using System.Globalization;
using System.Windows.Threading;
using WallcretePM.Data;
using WallcretePM.Services;

namespace WallcretePM;
public partial class MainWindow : Window
{
    private string _page = "Dashboard";
    private readonly AuthenticatedUser _currentUser;
    private DataTable? _reportTable;
    private JalaliDateField _reportFrom = null!;
    private JalaliDateField _reportTo = null!;
    private readonly DispatcherTimer _pmAutomationTimer = new() { Interval = TimeSpan.FromHours(6) };
    private bool _pmAutomationRunning;
    private readonly Dictionary<string,(string Title,string Table,string Description)> _pages = new()
    {
        ["Dashboard"]=("داشبورد","Dashboard","نمای کلی وضعیت تجهیزات، دستورکارها و برنامه‌های نگهداری"),
        ["Equipment"]=("تجهیزات","Equipment","ثبت و مدیریت شناسنامه تجهیزات و ماشین‌آلات"),
        ["Plans"]=("برنامه‌های PM","PMPlans","تعریف دوره‌های سرویس و چک‌لیست‌های نگهداری"),
        ["WorkOrders"]=("دستورکارها","WorkOrders","ثبت، پیگیری و تکمیل دستورکارهای PM و تعمیرات"),
        ["Parts"]=("قطعات یدکی","SpareParts","کنترل موجودی، حداقل موجودی و اطلاعات قطعات"),
        ["Calendar"]=("تقویم و هشدارها","Calendar","موارد سررسیدشده و برنامه‌های آتی"),
        ["Reports"]=("گزارش‌ها","Reports","گزارش سوابق سرویس، هزینه‌ها و توقف تجهیزات"),
        ["Users"]=("کاربران و پیامک","Users","مدیریت کاربران و نقش‌های دسترسی"),
        ["Settings"]=("تنظیمات و پشتیبان‌گیری","Settings","تنظیمات شرکت و تهیه نسخه پشتیبان از پایگاه داده"),
        ["Sms"]=("پیامک قاصدک","Sms","تنظیم اتصال، ارسال اعلان‌ها و مشاهده سوابق پیامک")
    };
    public MainWindow(AuthenticatedUser currentUser)
    {
        _currentUser=currentUser;
        InitializeComponent();
        DateText.Text = JalaliDate.Today;
        _reportFrom=new JalaliDateField(); _reportTo=new JalaliDateField();
        ReportFromHost.Children.Add(_reportFrom); ReportToHost.Children.Add(_reportTo);
        UserStatusText.Text = $"{_currentUser.FullName}  |  {_currentUser.Role}";
        ApplyRolePermissions();
        ShowPage("Dashboard");
        _pmAutomationTimer.Tick += async (_, _) => await RunAutomaticPmGenerationAsync(false);
        _pmAutomationTimer.Start();
        Loaded += async (_, _) => await RunAutomaticPmGenerationAsync(true);
        Closed += (_, _) => _pmAutomationTimer.Stop();
    }
    private async Task RunAutomaticPmGenerationAsync(bool showStartupNotice)
    {
        if (_pmAutomationRunning) return;
        _pmAutomationRunning = true;
        try
        {
            var result = await Task.Run(() => PmAutomationService.GenerateDueWorkOrders());
            var stamp = JalaliDate.Today + " " + DateTime.Now.ToString("HH:mm");
            if (result.Created > 0)
            {
                AutomationStatusText.Text = $"زمان‌بندی PM | {result.Created} دستورکار خودکار ایجاد شد | آخرین بررسی: {stamp}";
                if (_page == "WorkOrders" || _page == "Dashboard" || _page == "Calendar") LoadData();
                if (showStartupNotice)
                    MessageBox.Show($"{result.Created} دستورکار PM بر اساس برنامه‌های سررسیدشده به‌صورت خودکار ایجاد شد.", "زمان‌بندی خودکار والکریت PM", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
                AutomationStatusText.Text = $"زمان‌بندی خودکار PM فعال است | آخرین بررسی: {stamp}";
            if (result.InvalidPlans > 0)
                AutomationStatusText.Text += $" | تاریخ نامعتبر: {result.InvalidPlans}";
        }
        catch (Exception ex)
        {
            AutomationStatusText.Text = "خطا در اجرای زمان‌بندی PM: " + ex.Message;
        }
        finally { _pmAutomationRunning = false; }
    }

    private void Nav_Click(object sender,RoutedEventArgs e) => ShowPage((string)((Button)sender).Tag);
    private void ShowPage(string page)
    {
        if (!CanOpenPage(page)) { MessageBox.Show("دسترسی لازم برای مشاهده این بخش را ندارید.","محدودیت دسترسی"); return; }
        _page=page; var p=_pages[page]; PageTitle.Text=p.Title; PageDescription.Text=p.Description;
        bool dataPage = page is "Equipment" or "Plans" or "WorkOrders" or "Parts" or "Users";
        AddButtonVisibility(dataPage);
        GenerateButton.Visibility = page == "Plans" ? Visibility.Visible : Visibility.Collapsed;
        MovementButton.Visibility = page == "Parts" ? Visibility.Visible : Visibility.Collapsed;
        HistoryButton.Visibility = page == "Parts" ? Visibility.Visible : Visibility.Collapsed;
        ReportTools.Visibility = page == "Reports" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = page == "Settings" ? Visibility.Visible : Visibility.Collapsed;
        SmsPanel.Visibility = page == "Sms" ? Visibility.Visible : Visibility.Collapsed;
        MainGrid.Visibility = page is "Settings" or "Sms" or "Dashboard" ? Visibility.Collapsed : Visibility.Visible;
        DashboardPanel.Visibility = page == "Dashboard" ? Visibility.Visible : Visibility.Collapsed;
        if (page == "Settings") { DatabasePathText.Text = Database.DbPath; BackupStatusText.Text = "وضعیت: آماده تهیه یا بازیابی نسخه پشتیبان."; }
        if (page == "Sms") LoadSmsSettings();
        ApplyRolePermissions();
        UpdateNavigationSelection(page);
        LoadData();
    }
    private void UpdateNavigationSelection(string page)
    {
        foreach (var button in FindVisualChildren<Button>(this).Where(x => x.Tag is string))
        {
            bool selected = string.Equals(button.Tag?.ToString(), page, StringComparison.Ordinal);
            button.Background = selected
                ? new SolidColorBrush(Color.FromRgb(54, 84, 119))
                : Brushes.Transparent;
            button.Foreground = Brushes.White;
            button.BorderBrush = selected
                ? new SolidColorBrush(Color.FromRgb(85, 114, 148))
                : Brushes.Transparent;
        }
    }
    private bool IsManager => _currentUser.Role == "مدیر";
    private bool CanOpenPage(string page) => IsManager || ( _currentUser.Role == "تکنسین" ? page is "Dashboard" or "Equipment" or "Plans" or "WorkOrders" or "Parts" or "Calendar" : page is "Dashboard" or "Calendar" or "Reports");
    private bool CanWrite(string page) => IsManager || (_currentUser.Role == "تکنسین" && page == "WorkOrders");
    private void ApplyRolePermissions()
    {
        foreach (var b in FindVisualChildren<Button>(this).Where(x => x.Tag is string))
            if (b.Tag is string page && !CanOpenPage(page)) b.Visibility=Visibility.Collapsed;
        if (!IsManager) { foreach (var b in FindVisualChildren<Button>(this).Where(x => x.Tag is string)) if (b.Tag is string page && CanOpenPage(page)) b.Visibility=Visibility.Visible; }
        if (!CanWrite(_page)) { AddButton.Visibility=Visibility.Collapsed; EditButton.Visibility=Visibility.Collapsed; DeleteButton.Visibility=Visibility.Collapsed; }
        else if (_page=="WorkOrders" && !IsManager) { AddButton.Visibility=Visibility.Visible; EditButton.Visibility=Visibility.Visible; DeleteButton.Visibility=Visibility.Collapsed; }
    }
    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject dep) where T:DependencyObject { if(dep==null)yield break; for(int i=0;i<VisualTreeHelper.GetChildrenCount(dep);i++){var child=VisualTreeHelper.GetChild(dep,i);if(child is T t)yield return t;foreach(var nested in FindVisualChildren<T>(child))yield return nested;} }
    private void AddButtonVisibility(bool visible)
    {
        AddButton.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        EditButton.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        DeleteButton.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }
    private void LoadData()
    {
        using var c=Database.Open(); using var cmd=c.CreateCommand();
        if(_page=="Dashboard")
        {
            LoadDashboard();
            return;
        }
        else if(_page=="Calendar")
        {
            cmd.CommandText="""
            SELECT 'دستورکار' AS [نوع رکورد],w.Number AS [شماره/عنوان],e.Code AS [کد تجهیز],e.Name AS [تجهیز],w.DueDate AS [سررسید],w.Status AS [وضعیت],w.Assignee AS [مسئول],w.Description AS [شرح]
            FROM WorkOrders w LEFT JOIN Equipment e ON e.Id=w.EquipmentId WHERE w.Status NOT IN ('تکمیل‌شده','لغوشده')
            UNION ALL
            SELECT 'برنامه PM',p.Title,e.Code,e.Name,p.NextDue,CASE WHEN p.NextDue < date('now') THEN 'معوق' ELSE 'فعال' END,p.Assignee,p.Instructions
            FROM PMPlans p LEFT JOIN Equipment e ON e.Id=p.EquipmentId WHERE p.IsActive=1
            ORDER BY 5;
            """;
        }
        else if(_page=="Users")
        {
            cmd.CommandText="SELECT Id,FullName AS [نام و نام خانوادگی],UserName AS [نام کاربری],Mobile AS [همراه],Role AS [نقش],CASE IsActive WHEN 1 THEN 'فعال' ELSE 'غیرفعال' END AS [وضعیت] FROM Users ORDER BY Id";
        }
        else if(_page=="Reports")
        {
            LoadReportData();
            return;
        }
        else if(_page=="Sms")
        {
            cmd.CommandText="SELECT Id,CreatedAt AS [تاریخ],Receptor AS [گیرنده],Message AS [متن پیام],Category AS [نوع],Status AS [وضعیت],ProviderMessageId AS [شناسه قاصدک] FROM SmsLog ORDER BY Id DESC LIMIT 300";
        }
        else if(_page=="Settings")
        {
            cmd.CommandText="SELECT 'مسیر پایگاه داده' AS عنوان, $path AS مقدار UNION ALL SELECT 'نسخه', '2.2.0' UNION ALL SELECT 'تاریخ شمسی', $date";
            cmd.Parameters.AddWithValue("$path",Database.DbPath); cmd.Parameters.AddWithValue("$date",JalaliDate.Today);
        }
        else if(_page=="Plans")
        {
            cmd.CommandText="SELECT p.Id AS Id,e.Code AS [کد تجهیز],e.Name AS [تجهیز],p.Title AS [عنوان برنامه],p.IntervalType AS [تناوب],p.IntervalDays AS [فاصله روز],p.Assignee AS [مسئول],p.LastDone AS [آخرین انجام],p.NextDue AS [سررسید بعدی],CASE p.IsActive WHEN 1 THEN 'فعال' ELSE 'غیرفعال' END AS [وضعیت] FROM PMPlans p LEFT JOIN Equipment e ON e.Id=p.EquipmentId ORDER BY p.Id DESC";
        }
        else if(_page=="Parts")
        {
            cmd.CommandText="SELECT p.Id AS Id,p.Code AS [کد قطعه],p.Name AS [نام قطعه],p.Unit AS [واحد],p.Stock AS [موجودی],p.MinStock AS [حداقل موجودی],p.UnitPrice AS [قیمت واحد],p.Location AS [محل نگهداری],CASE WHEN p.Stock<=p.MinStock THEN 'نیازمند تأمین' ELSE 'موجودی کافی' END AS [وضعیت موجودی] FROM SpareParts p ORDER BY p.Name";
        }
        else if(_page=="WorkOrders")
        {
            cmd.CommandText="SELECT w.Id AS Id,w.Number AS [شماره دستورکار],e.Code AS [کد تجهیز],e.Name AS [تجهیز],w.Type AS [نوع],w.Priority AS [اولویت],w.Status AS [وضعیت],w.Assignee AS [مسئول],w.DueDate AS [سررسید],w.CompletedDate AS [تاریخ تکمیل],w.Cost AS [هزینه],w.DowntimeHours AS [ساعت توقف],w.Description AS [شرح] FROM WorkOrders w LEFT JOIN Equipment e ON e.Id=w.EquipmentId ORDER BY w.Id DESC";
        }
        else
        {
            string table=_pages[_page].Table;
            cmd.CommandText=$"SELECT * FROM {table} ORDER BY Id DESC";
        }
        using var reader=cmd.ExecuteReader(); var dt=new DataTable(); dt.Load(reader); MainGrid.ItemsSource=dt.DefaultView;
    }

    private void LoadDashboard()
    {
        using var c = Database.Open();
        long equipment = ScalarLong(c, "SELECT COUNT(*) FROM Equipment");
        long activeEquipment = ScalarLong(c, "SELECT COUNT(*) FROM Equipment WHERE COALESCE(Status,'') NOT IN ('غیرفعال','اسقاط‌شده','اسقاط شده')");
        long openOrders = ScalarLong(c, "SELECT COUNT(*) FROM WorkOrders WHERE Status NOT IN ('تکمیل‌شده','لغوشده')");
        long overdueOrders = ScalarLong(c, "SELECT COUNT(*) FROM WorkOrders WHERE date(DueDate)<date('now') AND Status NOT IN ('تکمیل‌شده','لغوشده')");
        long lowParts = ScalarLong(c, "SELECT COUNT(*) FROM SpareParts WHERE Stock<=MinStock");
        long totalOrders = ScalarLong(c, "SELECT COUNT(*) FROM WorkOrders");
        long completedOrders = ScalarLong(c, "SELECT COUNT(*) FROM WorkOrders WHERE Status='تکمیل‌شده'");
        double completionRate = totalOrders == 0 ? 0 : completedOrders * 100.0 / totalOrders;
        double monthCost = ScalarDouble(c, "SELECT COALESCE(SUM(Cost),0) FROM WorkOrders WHERE strftime('%Y-%m',COALESCE(CompletedDate,CreatedAt))=strftime('%Y-%m','now')");
        double monthDowntime = ScalarDouble(c, "SELECT COALESCE(SUM(DowntimeHours),0) FROM WorkOrders WHERE strftime('%Y-%m',COALESCE(CompletedDate,CreatedAt))=strftime('%Y-%m','now')");

        DashboardKpiHost.Children.Clear();
        AddKpi("کل تجهیزات", equipment.ToString("N0"), $"{activeEquipment:N0} تجهیز فعال", "#4472C4");
        AddKpi("دستورکارهای باز", openOrders.ToString("N0"), $"{overdueOrders:N0} مورد معوق", "#D18B36");
        AddKpi("نرخ تکمیل دستورکار", completionRate.ToString("N1") + "%", $"{completedOrders:N0} تکمیل از {totalOrders:N0}", "#2D8A68");
        AddKpi("قطعات نیازمند تأمین", lowParts.ToString("N0"), "موجودی برابر یا کمتر از حداقل", "#B65C5C");
        AddKpi("هزینه ماه جاری", monthCost.ToString("N0"), "واحد پول مطابق اطلاعات ثبت‌شده", "#6C70A8");
        AddKpi("توقف ماه جاری", monthDowntime.ToString("N1") + " ساعت", "بر اساس دستورکارهای ثبت‌شده", "#718096");

        var monthlyOrders = new List<(string Label,double Value)>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT strftime('%Y-%m',COALESCE(CompletedDate,CreatedAt)) AS M,COUNT(*) FROM WorkOrders WHERE date(COALESCE(CompletedDate,CreatedAt))>=date('now','start of month','-5 months') GROUP BY M ORDER BY M";
            using var r = cmd.ExecuteReader();
            while (r.Read()) monthlyOrders.Add((ToJalaliMonth(r.GetString(0)), Convert.ToDouble(r.GetInt64(1))));
        }
        FillLineChart(MonthlyWorkOrdersHost, monthlyOrders, "مورد", "#5B86C5");

        var statuses = new List<(string Label,double Value)>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT COALESCE(NULLIF(Status,''),'نامشخص'),COUNT(*) FROM WorkOrders GROUP BY Status ORDER BY COUNT(*) DESC";
            using var r = cmd.ExecuteReader();
            while (r.Read()) statuses.Add((r.GetString(0), Convert.ToDouble(r.GetInt64(1))));
        }
        FillBarChart(WorkOrderStatusHost, statuses, "دستورکار", "#2D8A68", false);

        var monthlyCosts = new List<(string Label,double Value)>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT strftime('%Y-%m',COALESCE(CompletedDate,CreatedAt)) AS M,COALESCE(SUM(Cost),0) FROM WorkOrders WHERE date(COALESCE(CompletedDate,CreatedAt))>=date('now','start of month','-5 months') GROUP BY M ORDER BY M";
            using var r = cmd.ExecuteReader();
            while (r.Read()) monthlyCosts.Add((ToJalaliMonth(r.GetString(0)), r.GetDouble(1)));
        }
        FillLineChart(MonthlyCostHost, monthlyCosts, "", "#8B78B8");

        var downtime = new List<(string Label,double Value)>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT COALESCE(e.Code || ' - ' || e.Name,'بدون تجهیز'),COALESCE(SUM(w.DowntimeHours),0) AS D FROM WorkOrders w LEFT JOIN Equipment e ON e.Id=w.EquipmentId GROUP BY w.EquipmentId ORDER BY D DESC LIMIT 6";
            using var r = cmd.ExecuteReader();
            while (r.Read()) downtime.Add((r.GetString(0), r.GetDouble(1)));
        }
        FillBarChart(TopDowntimeHost, downtime, "ساعت", "#D18B36", false);
        DashboardUpdatedText.Text = "آخرین به‌روزرسانی: " + JalaliDate.Today + " | " + DateTime.Now.ToString("HH:mm");
    }

    private static long ScalarLong(SqliteConnection c, string sql)
    {
        using var cmd = c.CreateCommand(); cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0);
    }

    private static double ScalarDouble(SqliteConnection c, string sql)
    {
        using var cmd = c.CreateCommand(); cmd.CommandText = sql;
        return Convert.ToDouble(cmd.ExecuteScalar() ?? 0, CultureInfo.InvariantCulture);
    }

    private static string ToJalaliMonth(string isoMonth)
    {
        if (DateTime.TryParseExact(isoMonth + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return JalaliDate.Format(date).Substring(0, 7);
        return isoMonth;
    }

    private void AddKpi(string title, string value, string detail, string accent)
    {
        var card = new Border { Width = 205, MinHeight = 105, Margin = new Thickness(4), Padding = new Thickness(13), Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(217,224,232)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6) };
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = title, Foreground = new SolidColorBrush(Color.FromRgb(100,116,139)), FontSize = 12 });
        stack.Children.Add(new TextBlock { Text = value, Foreground = (Brush)(new BrushConverter().ConvertFromString(accent) ?? Brushes.SteelBlue), FontSize = 25, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,5,0,2) });
        stack.Children.Add(new TextBlock { Text = detail, Foreground = new SolidColorBrush(Color.FromRgb(113,128,150)), FontSize = 10, TextWrapping = TextWrapping.Wrap });
        card.Child = stack; DashboardKpiHost.Children.Add(card);
    }

    private static void FillLineChart(Panel host, List<(string Label,double Value)> items, string suffix, string color)
    {
        host.Children.Clear();
        if (items.Count == 0)
        {
            host.Children.Add(new TextBlock { Text = "هنوز داده‌ای برای نمایش ثبت نشده است.", Foreground = new SolidColorBrush(Color.FromRgb(113,128,150)), Margin = new Thickness(2,8,2,8) });
            return;
        }

        var chart = new Canvas { Height = 224, MinWidth = 390, HorizontalAlignment = HorizontalAlignment.Stretch, ClipToBounds = true };
        host.Children.Add(chart);
        void RenderChart()
        {
            chart.Children.Clear();
            double width = Math.Max(390, chart.ActualWidth);
            if (double.IsNaN(width) || double.IsInfinity(width)) width = 520;
            chart.Width = width;
            const double height = 224, left = 58, right = 18, top = 14, bottom = 42;
            double plotWidth = Math.Max(100, width-left-right), plotHeight = height-top-bottom;
            double maxValue = Math.Max(1, items.Max(x => x.Value));
            double axisMax = maxValue <= 5 ? Math.Ceiling(maxValue) : Math.Ceiling(maxValue / 5.0) * 5.0;
            if (axisMax <= 0) axisMax = 1;
            var axisBrush = new SolidColorBrush(Color.FromRgb(126,140,158));
            var gridBrush = new SolidColorBrush(Color.FromRgb(229,235,243));
            var lineBrush = (Brush)(new BrushConverter().ConvertFromString(color) ?? Brushes.SteelBlue);

            void AddLine(double x1,double y1,double x2,double y2,Brush brush,double thickness=1)
            {
                chart.Children.Add(new System.Windows.Shapes.Line { X1=x1,Y1=y1,X2=x2,Y2=y2,Stroke=brush,StrokeThickness=thickness });
            }
            void AddText(string text,double x,double y,double w,double h,HorizontalAlignment align=HorizontalAlignment.Center)
            {
                var tb = new TextBlock { Text=text, Width=w, Height=h, FontSize=10, Foreground=new SolidColorBrush(Color.FromRgb(91,106,126)), TextAlignment=align==HorizontalAlignment.Left?TextAlignment.Left:align==HorizontalAlignment.Right?TextAlignment.Right:TextAlignment.Center, TextTrimming=TextTrimming.CharacterEllipsis, FlowDirection=FlowDirection.RightToLeft };
                Canvas.SetLeft(tb,x); Canvas.SetTop(tb,y); chart.Children.Add(tb);
            }

            // Excel-like plot area, numeric vertical scale and category/time horizontal scale.
            for (int tick=0; tick<=5; tick++)
            {
                double value = axisMax * tick / 5.0;
                double y = top + plotHeight - plotHeight * tick / 5.0;
                AddLine(left,y,width-right,y,gridBrush,1);
                AddText(value.ToString("N0") + (string.IsNullOrEmpty(suffix)?"":" "+suffix),2,y-8,left-10,16,HorizontalAlignment.Left);
            }
            AddLine(left,top,left,top+plotHeight,axisBrush,1.2);
            AddLine(left,top+plotHeight,width-right,top+plotHeight,axisBrush,1.2);

            var points = new PointCollection();
            for (int i=0;i<items.Count;i++)
            {
                double x = items.Count==1 ? left+plotWidth/2 : left + plotWidth*i/(items.Count-1.0);
                double y = top + plotHeight - plotHeight*Math.Max(0,items[i].Value)/axisMax;
                points.Add(new Point(x,y));
                AddLine(x,top,x,top+plotHeight,new SolidColorBrush(Color.FromArgb(65,180,190,204)),0.7);
                AddText(items[i].Label,x-35,top+plotHeight+7,70,25);
            }
            if (points.Count > 1)
                chart.Children.Add(new System.Windows.Shapes.Polyline { Points=points, Stroke=lineBrush, StrokeThickness=2.8, StrokeLineJoin=PenLineJoin.Round, StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round });
            for (int i=0;i<points.Count;i++)
            {
                var marker = new System.Windows.Shapes.Ellipse { Width=9,Height=9,Fill=Brushes.White,Stroke=lineBrush,StrokeThickness=2.2,ToolTip=$"{items[i].Label}: {items[i].Value:N1} {suffix}" };
                Canvas.SetLeft(marker,points[i].X-4.5); Canvas.SetTop(marker,points[i].Y-4.5); chart.Children.Add(marker);
                AddText(items[i].Value.ToString("N0"),points[i].X-25,Math.Max(0,points[i].Y-23),50,16);
            }
        }
        chart.Loaded += (_,_) => RenderChart();
        chart.SizeChanged += (_,_) => RenderChart();
    }

    private static void FillBarChart(Panel host, List<(string Label,double Value)> items, string suffix, string color, bool showZeroMonths)
    {
        host.Children.Clear();
        if (items.Count == 0)
        {
            host.Children.Add(new TextBlock { Text = "هنوز داده‌ای برای نمایش ثبت نشده است.", Foreground = new SolidColorBrush(Color.FromRgb(113,128,150)), Margin = new Thickness(2,8,2,8) });
            return;
        }
        double max = Math.Max(1, items.Max(x => x.Value));
        foreach (var item in items)
        {
            var row = new Grid { Margin = new Thickness(0,6,0,6), MinHeight=24 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
            var label = new TextBlock { Text = item.Label, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(71,85,105)), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(label,0); row.Children.Add(label);
            var bar = new ProgressBar { Minimum = 0, Maximum = max, Value = Math.Max(0,item.Value), Height = 15, Margin = new Thickness(6,0,6,0), VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)(new BrushConverter().ConvertFromString(color) ?? Brushes.SteelBlue), Background = new SolidColorBrush(Color.FromRgb(235,239,244)) };
            Grid.SetColumn(bar,1); row.Children.Add(bar);
            var val = new TextBlock { Text = item.Value.ToString("N1") + (string.IsNullOrEmpty(suffix) ? "" : " " + suffix), FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(71,85,105)), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            Grid.SetColumn(val,2); row.Children.Add(val);
            host.Children.Add(row);
        }
    }

    private void LoadReportData()
    {
        using var c = Database.Open(); using var cmd = c.CreateCommand();
        string from, to;
        try { from=_reportFrom.IsoValue; to=_reportTo.IsoValue; }
        catch(Exception ex) { MessageBox.Show("قالب تاریخ معتبر نیست: "+ex.Message,"فیلتر گزارش"); return; }
        if ((!string.IsNullOrWhiteSpace(_reportFrom.DisplayValue) && string.IsNullOrWhiteSpace(from)) || (!string.IsNullOrWhiteSpace(_reportTo.DisplayValue) && string.IsNullOrWhiteSpace(to)))
        { MessageBox.Show("تاریخ‌ها را به صورت شمسی مانند ۱۴۰۵/۰۹/۱۱ وارد کنید.", "فیلتر گزارش"); return; }
        if (!string.IsNullOrWhiteSpace(from) && !string.IsNullOrWhiteSpace(to) && string.CompareOrdinal(from, to) > 0)
        { MessageBox.Show("تاریخ شروع نمی‌تواند بعد از تاریخ پایان باشد.", "فیلتر گزارش"); return; }
        cmd.CommandText = """
        SELECT w.Number AS [شماره دستورکار], e.Code AS [کد تجهیز], e.Name AS [نام تجهیز],
               w.Type AS [نوع کار], w.Priority AS [اولویت], w.Status AS [وضعیت],
               w.Assignee AS [مسئول], w.DueDate AS [تاریخ سررسید],
               w.CompletedDate AS [تاریخ تکمیل], w.Cost AS [هزینه],
               w.DowntimeHours AS [ساعت توقف], w.Description AS [شرح]
        FROM WorkOrders w LEFT JOIN Equipment e ON e.Id = w.EquipmentId
        WHERE ($from = '' OR date(COALESCE(w.CompletedDate,w.DueDate,w.CreatedAt)) >= date($from))
          AND ($to = '' OR date(COALESCE(w.CompletedDate,w.DueDate,w.CreatedAt)) <= date($to))
        ORDER BY COALESCE(w.CompletedDate,w.DueDate,w.CreatedAt) DESC, w.Id DESC;
        """;
        cmd.Parameters.AddWithValue("$from", from); cmd.Parameters.AddWithValue("$to", to);
        using var reader = cmd.ExecuteReader(); var dt = new DataTable(); dt.Load(reader);
        _reportTable = dt; MainGrid.ItemsSource = dt.DefaultView;
        PageDescription.Text = $"گزارش دستورکارها | تعداد: {dt.Rows.Count:N0} | مجموع هزینه: {dt.AsEnumerable().Sum(r => r.Field<double?>("هزینه") ?? 0):N2} | مجموع توقف: {dt.AsEnumerable().Sum(r => r.Field<double?>("ساعت توقف") ?? 0):N2} ساعت";
    }

    private static bool ValidOptionalIsoDate(string value) => string.IsNullOrWhiteSpace(value) ||
        (DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _));

    private void ApplyReportFilter_Click(object sender, RoutedEventArgs e) => LoadReportData();

    private void ExportReport_Click(object sender, RoutedEventArgs e)
    {
        if (_reportTable is null) LoadReportData();
        if (_reportTable is null || _reportTable.Rows.Count == 0)
        { MessageBox.Show("داده‌ای برای خروجی گرفتن وجود ندارد.", "خروجی Excel"); return; }
        var dialog = new SaveFileDialog { Title = "ذخیره گزارش والکریت PM", Filter = "Excel Workbook (*.xlsx)|*.xlsx", FileName = $"WallcretePM-Report-{DateTime.Now:yyyyMMdd-HHmm}.xlsx", DefaultExt = ".xlsx" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("گزارش دستورکارها");
            ws.RightToLeft = true;
            ws.Cell(1,1).Value = "گزارش نگهداری و تعمیرات والکریت PM";
            ws.Range(1,1,1,_reportTable.Columns.Count).Merge();
            ws.Cell(1,1).Style.Font.Bold = true; ws.Cell(1,1).Style.Font.FontSize = 16;
            ws.Cell(2,1).Value = $"تاریخ تهیه: {JalaliDate.Today}";
            ws.Range(2,1,2,_reportTable.Columns.Count).Merge();
            for (int col=0; col<_reportTable.Columns.Count; col++)
            {
                ws.Cell(4,col+1).Value = _reportTable.Columns[col].ColumnName;
                ws.Cell(4,col+1).Style.Font.Bold = true;
                ws.Cell(4,col+1).Style.Fill.BackgroundColor = XLColor.LightBlue;
            }
            for (int row=0; row<_reportTable.Rows.Count; row++)
                for (int col=0; col<_reportTable.Columns.Count; col++)
                {
                    var value = _reportTable.Rows[row][col];
                    if (value == DBNull.Value) continue;
                    ws.Cell(row+5,col+1).Value = XLCellValue.FromObject(value);
                }
            int lastRow = _reportTable.Rows.Count + 4;
            ws.SheetView.FreezeRows(4);
            ws.Range(4,1,Math.Max(4,lastRow),_reportTable.Columns.Count).SetAutoFilter();
            ws.Columns().AdjustToContents();
            int costCol = _reportTable.Columns.IndexOf("هزینه") + 1;
            int downCol = _reportTable.Columns.IndexOf("ساعت توقف") + 1;
            int summaryRow = lastRow + 2;
            ws.Cell(summaryRow,1).Value = "جمع کل";
            if(costCol>0) ws.Cell(summaryRow,costCol).FormulaA1 = $"SUM({ws.Cell(5,costCol).Address}:{ws.Cell(lastRow,costCol).Address})";
            if(downCol>0) ws.Cell(summaryRow,downCol).FormulaA1 = $"SUM({ws.Cell(5,downCol).Address}:{ws.Cell(lastRow,downCol).Address})";
            ws.Row(summaryRow).Style.Font.Bold = true;
            workbook.SaveAs(dialog.FileName);
            MessageBox.Show("گزارش Excel با موفقیت ذخیره شد.", "والکریت PM", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch(Exception ex) { MessageBox.Show("ساخت فایل Excel ناموفق بود: " + ex.Message, "خطا"); }
    }

    private void LoadSmsSettings()
    {
        var cfg = GhasedakSmsService.LoadSettings();
        SmsSenderBox.Text = cfg.Sender;
        SmsAdminMobileBox.Text = cfg.AdminMobile;
        SmsLeadDaysBox.Text = cfg.LeadDays.ToString();
        SmsEnabledCheck.IsChecked = cfg.Enabled;
        SmsApiKeyBox.Password = "";
        SmsStatusText.Text = string.IsNullOrWhiteSpace(cfg.ApiKey)
            ? "وضعیت: کلید API ثبت نشده است."
            : "وضعیت: کلید API به‌صورت رمزنگاری‌شده ذخیره شده است؛ برای جایگزینی، کلید جدید را وارد کنید.";
        LoadSmsLog();
    }

    private void LoadSmsLog()
    {
        using var c = Database.Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT Id,CreatedAt AS [تاریخ],Receptor AS [گیرنده],Message AS [متن پیام],Category AS [نوع],Status AS [وضعیت],ProviderMessageId AS [شناسه قاصدک] FROM SmsLog ORDER BY Id DESC LIMIT 300";
        using var r = cmd.ExecuteReader(); var dt = new DataTable(); dt.Load(r); SmsLogGrid.ItemsSource = dt.DefaultView;
    }

    private bool SaveSmsConfiguration()
    {
        if (!IsManager) { MessageBox.Show("فقط مدیر سامانه مجاز به تنظیم پیامک است."); return false; }
        if (!int.TryParse(SmsLeadDaysBox.Text.Trim(), out int lead) || lead < 0 || lead > 30)
        { MessageBox.Show("تعداد روزهای یادآوری باید عددی بین صفر تا ۳۰ باشد."); return false; }
        var mobile = GhasedakSmsService.NormalizeMobile(SmsAdminMobileBox.Text);
        if (!string.IsNullOrWhiteSpace(mobile) && (mobile.Length != 11 || !mobile.StartsWith("09")))
        { MessageBox.Show("شماره همراه مدیر باید با قالب 09xxxxxxxxx وارد شود."); return false; }
        try
        {
            GhasedakSmsService.SaveSettings(SmsApiKeyBox.Password, SmsSenderBox.Text, mobile, lead, SmsEnabledCheck.IsChecked == true);
            SmsApiKeyBox.Password = "";
            SmsStatusText.Text = "تنظیمات پیامک ذخیره شد.";
            return true;
        }
        catch (Exception ex) { MessageBox.Show("ذخیره تنظیمات انجام نشد:\n" + ex.Message); return false; }
    }

    private void SaveSmsSettings_Click(object sender, RoutedEventArgs e)
    {
        if (SaveSmsConfiguration()) MessageBox.Show("تنظیمات قاصدک ذخیره شد.", "والکریت PM", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void CheckSmsAccount_Click(object sender, RoutedEventArgs e)
    {
        if (!SaveSmsConfiguration()) return;
        try
        {
            SmsStatusText.Text = "در حال ارتباط با قاصدک...";
            var info = await GhasedakSmsService.GetAccountInformationAsync();
            SmsStatusText.Text = "اتصال موفق | " + info;
            MessageBox.Show(info, "وضعیت حساب قاصدک", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { SmsStatusText.Text = "خطا در اتصال: " + ex.Message; MessageBox.Show(ex.Message, "خطای قاصدک"); }
    }

    private async void SendSmsTest_Click(object sender, RoutedEventArgs e)
    {
        if (!SaveSmsConfiguration()) return;
        var cfg = GhasedakSmsService.LoadSettings();
        if (string.IsNullOrWhiteSpace(cfg.AdminMobile)) { MessageBox.Show("ابتدا شماره همراه مدیر را وارد کنید."); return; }
        try
        {
            SmsStatusText.Text = "در حال ارسال پیامک آزمایشی...";
            var result = await GhasedakSmsService.SendAsync(cfg.AdminMobile, "پیام آزمایشی سامانه نگهداری و تعمیرات والکریت؛ اتصال قاصدک برقرار است.", "آزمایشی");
            SmsStatusText.Text = result.Message;
            LoadSmsLog();
            MessageBox.Show(result.Message, result.Success ? "ارسال پذیرفته شد" : "ارسال ناموفق", MessageBoxButton.OK, result.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex) { SmsStatusText.Text = ex.Message; MessageBox.Show(ex.Message, "خطای ارسال پیامک"); }
    }

    private async void SendOperationalAlerts_Click(object sender, RoutedEventArgs e)
    {
        if (!IsManager) { MessageBox.Show("فقط مدیر سامانه مجاز به ارسال اعلان‌ها است."); return; }
        if (!SaveSmsConfiguration()) return;
        var cfg = GhasedakSmsService.LoadSettings();
        if (!cfg.Enabled) { MessageBox.Show("ابتدا گزینه فعال‌سازی اعلان‌های پیامکی را فعال کنید."); return; }
        if (string.IsNullOrWhiteSpace(cfg.AdminMobile)) { MessageBox.Show("شماره همراه مدیر در تنظیمات ثبت نشده است."); return; }
        int sent = 0, skipped = 0, failed = 0;
        var today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var until = DateTime.Today.AddDays(cfg.LeadDays).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        try
        {
            using var c = Database.Open(); using var cmd = c.CreateCommand();
            cmd.CommandText = "SELECT p.Id,p.Title,e.Name,p.NextDue FROM PMPlans p LEFT JOIN Equipment e ON e.Id=p.EquipmentId WHERE p.IsActive=1 AND p.NextDue IS NOT NULL AND trim(p.NextDue)<>'' AND p.NextDue<=$until ORDER BY p.NextDue";
            cmd.Parameters.AddWithValue("$until", until);
            var plans = new List<(long Id,string Title,string Equipment,string Due)>();
            using (var r = cmd.ExecuteReader()) while (r.Read()) plans.Add((r.GetInt64(0),r.GetString(1),r.IsDBNull(2)?"بدون تجهیز":r.GetString(2),r.GetString(3)));
            foreach (var p in plans)
            {
                var key = $"PM:{p.Id}:{today}:{cfg.AdminMobile}";
                if (GhasedakSmsService.HasReference(key)) { skipped++; continue; }
                var message = $"والکریت PM\nیادآوری سرویس: {p.Title}\nتجهیز: {p.Equipment}\nسررسید: {p.Due}";
                try { var result = await GhasedakSmsService.SendAsync(cfg.AdminMobile,message,"سررسید PM",key); if(result.Success) sent++; else failed++; }
                catch { failed++; }
            }
            using var urgent = Database.Open(); using var urgentCmd = urgent.CreateCommand();
            urgentCmd.CommandText = "SELECT Id,Number,Description,DueDate FROM WorkOrders WHERE Status NOT IN ('تکمیل‌شده','لغوشده') AND (Type IN ('اضطراری','Emergency') OR Priority IN ('بحرانی','فوری')) ORDER BY Id DESC";
            var orders = new List<(long Id,string Number,string Description,string Due)>();
            using (var r = urgentCmd.ExecuteReader()) while (r.Read()) orders.Add((r.GetInt64(0),r.GetString(1),r.IsDBNull(2)?"":r.GetString(2),r.IsDBNull(3)?"":r.GetString(3)));
            foreach (var w in orders)
            {
                var key = $"WO:{w.Id}:{today}:{cfg.AdminMobile}";
                if (GhasedakSmsService.HasReference(key)) { skipped++; continue; }
                var message = $"والکریت PM | دستورکار فوری\nشماره: {w.Number}\nسررسید: {w.Due}\nشرح: {w.Description}";
                try { var result = await GhasedakSmsService.SendAsync(cfg.AdminMobile,message,"دستورکار اضطراری",key); if(result.Success) sent++; else failed++; }
                catch { failed++; }
            }
            SmsStatusText.Text = $"پایان عملیات | پذیرفته‌شده: {sent} | تکراری/صرف‌نظرشده: {skipped} | ناموفق: {failed}";
            LoadSmsLog();
            MessageBox.Show(SmsStatusText.Text,"گزارش ارسال اعلان‌ها",MessageBoxButton.OK,failed>0?MessageBoxImage.Warning:MessageBoxImage.Information);
        }
        catch (Exception ex) { SmsStatusText.Text = "خطا: " + ex.Message; MessageBox.Show(ex.Message,"خطا در اعلان‌ها"); }
    }

    private void RefreshSmsLog_Click(object sender, RoutedEventArgs e) => LoadSmsLog();

    private void ExportFullExcel_Click(object sender, RoutedEventArgs e)
    {
        if (!IsManager) { MessageBox.Show("فقط مدیر سامانه مجاز به خروجی جامع اطلاعات است."); return; }
        var dialog = new SaveFileDialog { Title = "ذخیره خروجی جامع والکریت PM", Filter = "Excel Workbook (*.xlsx)|*.xlsx", DefaultExt = ".xlsx", AddExtension = true, FileName = $"WallcretePM-Data-{DateTime.Now:yyyyMMdd-HHmm}.xlsx" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            ExcelDataExchangeService.ExportFullWorkbook(dialog.FileName);
            BackupStatusText.Text = "خروجی جامع Excel ایجاد شد: " + dialog.FileName;
            MessageBox.Show("فایل Excel چندبرگی با موفقیت ایجاد شد. این فایل برای گزارش‌گیری است؛ برای بازیابی کامل از فایل پشتیبان DB استفاده کنید.", "خروجی جامع Excel", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show("تهیه خروجی Excel ناموفق بود:\n" + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void DownloadEquipmentTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (!IsManager) { MessageBox.Show("فقط مدیر سامانه مجاز به دریافت قالب ورود تجهیزات است."); return; }
        var dialog = new SaveFileDialog { Title = "ذخیره قالب ورود گروهی تجهیزات", Filter = "Excel Workbook (*.xlsx)|*.xlsx", DefaultExt = ".xlsx", AddExtension = true, FileName = "WallcretePM-Equipment-Import-Template.xlsx" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            ExcelDataExchangeService.CreateEquipmentTemplate(dialog.FileName);
            BackupStatusText.Text = "قالب ورود تجهیزات ذخیره شد: " + dialog.FileName;
            MessageBox.Show("قالب Excel تجهیزات ایجاد شد. اطلاعات را در برگه «تجهیزات» و زیر عنوان ستون‌ها وارد کنید.", "قالب ورود تجهیزات", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show("ایجاد قالب ناموفق بود:\n" + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ImportEquipmentExcel_Click(object sender, RoutedEventArgs e)
    {
        if (!IsManager) { MessageBox.Show("فقط مدیر سامانه مجاز به ورود گروهی تجهیزات است."); return; }
        var dialog = new OpenFileDialog { Title = "انتخاب فایل Excel تجهیزات", Filter = "Excel Workbook (*.xlsx)|*.xlsx", CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;
        if (MessageBox.Show("تجهیزات جدید از فایل وارد می‌شوند. کدهای تکراری یا ردیف‌های نامعتبر نادیده گرفته خواهند شد و اطلاعات موجود ویرایش یا حذف نمی‌شوند. ادامه می‌دهید؟", "تأیید ورود گروهی", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            var result = ExcelDataExchangeService.ImportEquipment(dialog.FileName);
            LoadData();
            var details = result.Errors.Count == 0 ? "" : "\n\nموارد ردشده:\n" + string.Join("\n", result.Errors.Take(10)) + (result.Errors.Count > 10 ? $"\nو {result.Errors.Count - 10} مورد دیگر..." : "");
            BackupStatusText.Text = $"ورود تجهیزات پایان یافت | ثبت‌شده: {result.Imported} | ردشده: {result.Skipped}";
            MessageBox.Show($"عملیات ورود تجهیزات پایان یافت.\nثبت‌شده: {result.Imported}\nردشده: {result.Skipped}{details}", "گزارش ورود تجهیزات", MessageBoxButton.OK, result.Skipped > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show("ورود اطلاعات از Excel انجام نشد:\n" + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }


    private void DownloadPlanTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (!IsManager) { MessageBox.Show("فقط مدیر سامانه مجاز به دریافت قالب ورود برنامه‌های PM است."); return; }
        var dialog = new SaveFileDialog { Title = "ذخیره قالب ورود برنامه‌های PM", Filter = "Excel Workbook (*.xlsx)|*.xlsx", DefaultExt = ".xlsx", AddExtension = true, FileName = "WallcretePM-PMPlans-Import-Template.xlsx" };
        if (dialog.ShowDialog(this) != true) return;
        try { ExcelDataExchangeService.CreatePlanTemplate(dialog.FileName); BackupStatusText.Text = "قالب ورود برنامه‌های PM ذخیره شد: " + dialog.FileName; MessageBox.Show("قالب برنامه‌های PM ایجاد شد. ابتدا کد تجهیز را از تجهیزات ثبت‌شده انتخاب و سپس اطلاعات را تکمیل کنید.", "قالب ورود PM", MessageBoxButton.OK, MessageBoxImage.Information); }
        catch (Exception ex) { MessageBox.Show("ایجاد قالب ناموفق بود:\n" + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void DownloadPartTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (!IsManager) { MessageBox.Show("فقط مدیر سامانه مجاز به دریافت قالب ورود قطعات است."); return; }
        var dialog = new SaveFileDialog { Title = "ذخیره قالب ورود قطعات یدکی", Filter = "Excel Workbook (*.xlsx)|*.xlsx", DefaultExt = ".xlsx", AddExtension = true, FileName = "WallcretePM-SpareParts-Import-Template.xlsx" };
        if (dialog.ShowDialog(this) != true) return;
        try { ExcelDataExchangeService.CreatePartTemplate(dialog.FileName); BackupStatusText.Text = "قالب ورود قطعات یدکی ذخیره شد: " + dialog.FileName; MessageBox.Show("قالب قطعات یدکی ایجاد شد. موجودی اولیه در صورت ورود، به‌صورت گردش انبار ثبت می‌شود.", "قالب ورود قطعات", MessageBoxButton.OK, MessageBoxImage.Information); }
        catch (Exception ex) { MessageBox.Show("ایجاد قالب ناموفق بود:\n" + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ImportPlansExcel_Click(object sender, RoutedEventArgs e)
    {
        if (!IsManager) { MessageBox.Show("فقط مدیر سامانه مجاز به ورود گروهی برنامه‌های PM است."); return; }
        var dialog = new OpenFileDialog { Title = "انتخاب فایل Excel برنامه‌های PM", Filter = "Excel Workbook (*.xlsx)|*.xlsx", CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;
        if (MessageBox.Show("برنامه‌های جدید به تجهیزات موجود متصل می‌شوند. برنامه‌های تکراری یا ردیف‌های نامعتبر رد می‌شوند و اطلاعات قبلی تغییر نمی‌کند. ادامه می‌دهید؟", "تأیید ورود برنامه‌های PM", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            var result = ExcelDataExchangeService.ImportPlans(dialog.FileName); LoadData();
            var details = result.Errors.Count == 0 ? "" : "\n\nموارد ردشده:\n" + string.Join("\n", result.Errors.Take(10)) + (result.Errors.Count > 10 ? $"\nو {result.Errors.Count - 10} مورد دیگر..." : "");
            BackupStatusText.Text = $"ورود برنامه‌های PM | ثبت‌شده: {result.Imported} | ردشده: {result.Skipped}";
            MessageBox.Show($"عملیات ورود برنامه‌های PM پایان یافت.\nثبت‌شده: {result.Imported}\nردشده: {result.Skipped}{details}", "گزارش ورود PM", MessageBoxButton.OK, result.Skipped > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show("ورود برنامه‌های PM انجام نشد:\n" + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ImportPartsExcel_Click(object sender, RoutedEventArgs e)
    {
        if (!IsManager) { MessageBox.Show("فقط مدیر سامانه مجاز به ورود گروهی قطعات یدکی است."); return; }
        var dialog = new OpenFileDialog { Title = "انتخاب فایل Excel قطعات یدکی", Filter = "Excel Workbook (*.xlsx)|*.xlsx", CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;
        if (MessageBox.Show("قطعات جدید وارد می‌شوند. کدهای تکراری رد می‌شوند و موجودی اولیه به‌صورت گردش ورود در سوابق انبار ثبت خواهد شد. اطلاعات قطعات موجود تغییر نمی‌کند. ادامه می‌دهید؟", "تأیید ورود قطعات", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            var result = ExcelDataExchangeService.ImportParts(dialog.FileName); LoadData();
            var details = result.Errors.Count == 0 ? "" : "\n\nموارد ردشده:\n" + string.Join("\n", result.Errors.Take(10)) + (result.Errors.Count > 10 ? $"\nو {result.Errors.Count - 10} مورد دیگر..." : "");
            BackupStatusText.Text = $"ورود قطعات یدکی | ثبت‌شده: {result.Imported} | ردشده: {result.Skipped}";
            MessageBox.Show($"عملیات ورود قطعات پایان یافت.\nثبت‌شده: {result.Imported}\nردشده: {result.Skipped}{details}", "گزارش ورود قطعات", MessageBoxButton.OK, result.Skipped > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show("ورود قطعات یدکی انجام نشد:\n" + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void BackupDatabase_Click(object sender, RoutedEventArgs e)
    {
        if (!IsManager) { MessageBox.Show("فقط مدیر سامانه مجاز به تهیه نسخه پشتیبان است."); return; }
        var dialog = new SaveFileDialog
        {
            Title = "ذخیره نسخه پشتیبان والکریت PM",
            Filter = "SQLite Database (*.db)|*.db",
            DefaultExt = ".db",
            AddExtension = true,
            FileName = $"WallcretePM-Backup-{DateTime.Now:yyyyMMdd-HHmmss}.db"
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            Database.BackupTo(dialog.FileName);
            BackupStatusText.Text = $"آخرین پشتیبان با موفقیت ایجاد شد: {dialog.FileName}";
            MessageBox.Show("نسخه پشتیبان با موفقیت تهیه و سلامت فایل بررسی شد.", "پشتیبان‌گیری", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("تهیه نسخه پشتیبان انجام نشد:\n" + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RestoreDatabase_Click(object sender, RoutedEventArgs e)
    {
        if (!IsManager) { MessageBox.Show("فقط مدیر سامانه مجاز به بازیابی نسخه پشتیبان است."); return; }
        var dialog = new OpenFileDialog
        {
            Title = "انتخاب فایل پشتیبان والکریت PM",
            Filter = "SQLite Database (*.db)|*.db|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;
        var confirm = MessageBox.Show(
            "با ادامه عملیات، اطلاعات فعلی سامانه با اطلاعات فایل پشتیبان جایگزین خواهد شد.\n" +
            "پیش از جایگزینی، یک نسخه ایمنی از اطلاعات فعلی ساخته می‌شود.\n\nآیا از ادامه مطمئن هستید؟",
            "تأیید بازیابی اطلاعات", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;
        try
        {
            var safetyPath = Database.RestoreFrom(dialog.FileName);
            BackupStatusText.Text = $"بازیابی انجام شد. نسخه ایمنی اطلاعات قبلی: {safetyPath}";
            MessageBox.Show(
                "بازیابی با موفقیت انجام شد.\nبرای بارگذاری کامل اطلاعات بازیابی‌شده، برنامه را ببندید و دوباره اجرا کنید.\n\nنسخه ایمنی اطلاعات قبلی در مسیر زیر ذخیره شد:\n" + safetyPath,
                "بازیابی موفق", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("بازیابی انجام نشد:\n" + ex.Message,
                "خطا در بازیابی", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Refresh_Click(object s,RoutedEventArgs e) { if (_page == "Parts") ShowPage("Parts"); else LoadData(); }
    private void Add_Click(object s,RoutedEventArgs e)
    {
        if(!CanWrite(_page)){MessageBox.Show("سطح دسترسی شما اجازه افزودن در این بخش را نمی‌دهد.");return;}
        if(_page=="Equipment") EditRecord(null);
        else if(_page=="Plans") EditPlan(null);
        else if(_page=="WorkOrders") EditWorkOrder(null);
        else if(_page=="Parts") EditPart(null);
        else if(_page=="Users" && IsManager) EditUser(null);
        else MessageBox.Show("فرم این بخش در مرحله بعد تکمیل می‌شود.","والکریت PM");
    }
    private void Edit_Click(object s,RoutedEventArgs e)
    {
        if(!CanWrite(_page)){MessageBox.Show("سطح دسترسی شما اجازه ویرایش این بخش را نمی‌دهد.");return;}
        if(MainGrid.SelectedItem is not DataRowView row){MessageBox.Show("ابتدا یک ردیف انتخاب کنید.");return;}
        if(_page=="Equipment") EditRecord(Convert.ToInt64(row["Id"]));
        else if(_page=="Plans") EditPlan(Convert.ToInt64(row["Id"]));
        else if(_page=="WorkOrders") EditWorkOrder(Convert.ToInt64(row["Id"]));
        else if(_page=="Parts") EditPart(Convert.ToInt64(row["Id"]));
        else if(_page=="Users" && IsManager) EditUser(Convert.ToInt64(row["Id"]));
        else MessageBox.Show("ویرایش این بخش در مرحله بعد تکمیل می‌شود.");
    }
    private void Delete_Click(object s,RoutedEventArgs e)
    {
        if(!IsManager){MessageBox.Show("فقط مدیر سامانه مجاز به حذف اطلاعات است.");return;}
        if(MainGrid.SelectedItem is not DataRowView row || !_pages.ContainsKey(_page) || !(_page is "Equipment" or "Plans" or "WorkOrders" or "Parts" or "Users")) { MessageBox.Show("ابتدا یک ردیف قابل حذف انتخاب کنید."); return; }
        if(MessageBox.Show("آیا از حذف رکورد انتخاب‌شده مطمئن هستید؟","تأیید حذف",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        using var c=Database.Open();
        if(_page=="Users") { var targetId=Convert.ToInt64(row["Id"]); if(targetId==_currentUser.Id){MessageBox.Show("امکان حذف حساب کاربری فعال وجود ندارد.");return;} using var roleCheck=c.CreateCommand(); roleCheck.CommandText="SELECT Role,IsActive FROM Users WHERE Id=$id"; roleCheck.Parameters.AddWithValue("$id",targetId); using var rr=roleCheck.ExecuteReader(); string targetRole=""; bool targetActive=false; if(rr.Read()){targetRole=rr.IsDBNull(0)?"":rr.GetString(0);targetActive=rr.GetInt32(1)==1;} rr.Close(); if(targetRole=="مدیر"&&targetActive){using var count=c.CreateCommand();count.CommandText="SELECT COUNT(*) FROM Users WHERE Role='مدیر' AND IsActive=1";if(Convert.ToInt32(count.ExecuteScalar())<=1){MessageBox.Show("حداقل یک حساب مدیر فعال باید در سامانه باقی بماند.");return;}} using var uq=c.CreateCommand(); uq.CommandText="DELETE FROM Users WHERE Id=$id"; uq.Parameters.AddWithValue("$id",targetId); uq.ExecuteNonQuery(); LoadData(); return; }
        using var cmd=c.CreateCommand();
        cmd.CommandText=_page switch { "Equipment"=>"DELETE FROM Equipment WHERE Id=$id", "Plans"=>"DELETE FROM PMPlans WHERE Id=$id", "WorkOrders"=>"DELETE FROM WorkOrders WHERE Id=$id", _=>"DELETE FROM SpareParts WHERE Id=$id" };
        cmd.Parameters.AddWithValue("$id",row["Id"]); try { cmd.ExecuteNonQuery(); } catch(SqliteException ex) { MessageBox.Show("این رکورد به سوابق دیگر متصل است و حذف نشد.\n"+ex.Message); } LoadData();
    }
    private void EditUser(long? id)
    {
        if(!IsManager){MessageBox.Show("فقط مدیر سامانه مجاز به مدیریت کاربران است.");return;}
        var dlg=new UserDialog(id){Owner=this}; if(dlg.ShowDialog()!=true)return;
        if(id==_currentUser.Id && (!dlg.IsUserActive || dlg.Role!="مدیر")){MessageBox.Show("حساب مدیرِ واردشده نمی‌تواند غیرفعال یا از نقش مدیریت خارج شود.");return;}
        using var c=Database.Open();
        if(id.HasValue){using var check=c.CreateCommand();check.CommandText="SELECT Role,IsActive FROM Users WHERE Id=$id";check.Parameters.AddWithValue("$id",id.Value);using var rr=check.ExecuteReader();string oldRole="";bool oldActive=false;if(rr.Read()){oldRole=rr.IsDBNull(0)?"":rr.GetString(0);oldActive=rr.GetInt32(1)==1;}rr.Close();if(oldRole=="مدیر"&&oldActive&&(dlg.Role!="مدیر"||!dlg.IsUserActive)){using var count=c.CreateCommand();count.CommandText="SELECT COUNT(*) FROM Users WHERE Role='مدیر' AND IsActive=1";if(Convert.ToInt32(count.ExecuteScalar())<=1){MessageBox.Show("حداقل یک حساب مدیر فعال باید در سامانه باقی بماند.");return;}}}
        using var cmd=c.CreateCommand();
        if(id is null) { cmd.CommandText="INSERT INTO Users(FullName,UserName,PasswordHash,Mobile,Role,IsActive) VALUES($n,$u,$p,$m,$r,$a)"; cmd.Parameters.AddWithValue("$p",Security.PasswordHash(dlg.Password)); }
        else { cmd.CommandText=string.IsNullOrEmpty(dlg.Password)?"UPDATE Users SET FullName=$n,UserName=$u,Mobile=$m,Role=$r,IsActive=$a WHERE Id=$id":"UPDATE Users SET FullName=$n,UserName=$u,PasswordHash=$p,Mobile=$m,Role=$r,IsActive=$a WHERE Id=$id"; if(!string.IsNullOrEmpty(dlg.Password))cmd.Parameters.AddWithValue("$p",Security.PasswordHash(dlg.Password)); cmd.Parameters.AddWithValue("$id",id.Value); }
        cmd.Parameters.AddWithValue("$n",dlg.FullName);cmd.Parameters.AddWithValue("$u",dlg.UserName);cmd.Parameters.AddWithValue("$m",dlg.Mobile);cmd.Parameters.AddWithValue("$r",dlg.Role);cmd.Parameters.AddWithValue("$a",dlg.IsUserActive?1:0);
        try {cmd.ExecuteNonQuery(); using var log=c.CreateCommand();log.CommandText="INSERT INTO AuditLog(UserName,Action,Entity,EntityId,At) VALUES($u,$a,'کاربر',$id,datetime('now'))";log.Parameters.AddWithValue("$u",_currentUser.UserName);log.Parameters.AddWithValue("$a",id is null?"ایجاد کاربر":"ویرایش کاربر");log.Parameters.AddWithValue("$id",id.HasValue?id.Value:DBNull.Value);log.ExecuteNonQuery();LoadData();}
        catch(SqliteException ex){MessageBox.Show("ذخیره کاربر انجام نشد؛ نام کاربری ممکن است تکراری باشد.\n"+ex.Message);}
    }

    private void EditPart(long? id)
    {
        var dlg = new PartDialog(id) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        if (string.IsNullOrWhiteSpace(dlg.Code) || string.IsNullOrWhiteSpace(dlg.PartName))
        { MessageBox.Show("کد و نام قطعه الزامی است."); return; }
        if (!double.TryParse(dlg.Stock, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var stock) || stock < 0 ||
            !double.TryParse(dlg.MinStock, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var min) || min < 0 ||
            !double.TryParse(dlg.UnitPrice, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var price) || price < 0)
        { MessageBox.Show("موجودی، حداقل موجودی و قیمت باید عدد معتبر و غیرمنفی باشند."); return; }
        using var c = Database.Open(); using var cmd = c.CreateCommand();
        if (id is null)
        {
            cmd.CommandText = "INSERT INTO SpareParts(Code,Name,Unit,Stock,MinStock,UnitPrice,Location) VALUES($code,$name,$unit,$stock,$min,$price,$loc)";
            Bind(cmd,"$stock",0d); // افتتاح موجودی فقط از طریق گردش انبار ثبت می‌شود.
        }
        else
        {
            cmd.CommandText = "UPDATE SpareParts SET Code=$code,Name=$name,Unit=$unit,MinStock=$min,UnitPrice=$price,Location=$loc WHERE Id=$id";
            Bind(cmd,"$id",id.Value);
        }
        Bind(cmd,"$code",dlg.Code); Bind(cmd,"$name",dlg.PartName); Bind(cmd,"$unit",dlg.Unit);
        Bind(cmd,"$min",min); Bind(cmd,"$price",price); Bind(cmd,"$loc",dlg.Location);
        try
        {
            cmd.ExecuteNonQuery();
            if (id is null && stock > 0)
            {
                using var q = c.CreateCommand(); q.CommandText = "SELECT last_insert_rowid()";
                var newId = Convert.ToInt64(q.ExecuteScalar()); ApplyStockMovement(newId, null, "ورود", stock, "موجودی اولیه");
            }
            LoadData();
        }
        catch (Exception ex) { MessageBox.Show("ذخیره قطعه انجام نشد. احتمالاً کد قطعه تکراری است یا ثبت گردش اولیه با مشکل مواجه شده است.\n" + ex.Message); }
    }

    private void Movement_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new PartMovementDialog { Owner = this };
        if (dlg.ShowDialog() != true) return;
        if (dlg.PartId <= 0 || !double.TryParse(dlg.Quantity, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var qty) || qty <= 0)
        { MessageBox.Show("انتخاب قطعه و مقدار مثبت معتبر الزامی است."); return; }
        if (dlg.MovementType == "مصرف" && dlg.WorkOrderId is null)
        { MessageBox.Show("برای ثبت مصرف، انتخاب دستورکار الزامی است."); return; }
        try { ApplyStockMovement(dlg.PartId, dlg.WorkOrderId, dlg.MovementType, qty, dlg.Note); ShowPage("Parts"); MessageBox.Show("گردش انبار با موفقیت ثبت شد."); }
        catch (Exception ex) { MessageBox.Show("ثبت گردش انبار انجام نشد: " + ex.Message); }
    }

    private static void ApplyStockMovement(long partId, long? workOrderId, string type, double quantity, string note)
    {
        using var c = Database.Open(); using var tx = c.BeginTransaction();
        using var check = c.CreateCommand(); check.Transaction = tx; check.CommandText = "SELECT Stock FROM SpareParts WHERE Id=$id"; check.Parameters.AddWithValue("$id", partId);
        var currentObj = check.ExecuteScalar(); if (currentObj is null || currentObj == DBNull.Value) throw new InvalidOperationException("قطعه انتخاب‌شده یافت نشد.");
        var current = Convert.ToDouble(currentObj, System.Globalization.CultureInfo.InvariantCulture);
        if (type == "مصرف" && quantity > current) throw new InvalidOperationException("موجودی کافی نیست؛ مقدار مصرف از موجودی فعلی بیشتر است.");
        using var update = c.CreateCommand(); update.Transaction = tx; update.CommandText = "UPDATE SpareParts SET Stock=Stock + $delta WHERE Id=$id";
        update.Parameters.AddWithValue("$delta", type == "ورود" ? quantity : -quantity); update.Parameters.AddWithValue("$id", partId); update.ExecuteNonQuery();
        using var insert = c.CreateCommand(); insert.Transaction = tx;
        insert.CommandText = "INSERT INTO PartTransactions(PartId,WorkOrderId,Quantity,Type,Date,Note) VALUES($part,$wo,$qty,$type,$date,$note)";
        insert.Parameters.AddWithValue("$part", partId); insert.Parameters.AddWithValue("$wo", workOrderId.HasValue ? workOrderId.Value : DBNull.Value);
        insert.Parameters.AddWithValue("$qty", quantity); insert.Parameters.AddWithValue("$type", type);
        insert.Parameters.AddWithValue("$date", DateTime.Now.ToString("s")); insert.Parameters.AddWithValue("$note", note ?? ""); insert.ExecuteNonQuery();
        tx.Commit();
    }

    private void History_Click(object sender, RoutedEventArgs e)
    {
        using var c = Database.Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT t.Id AS Id,p.Code AS [کد قطعه],p.Name AS [قطعه],t.Type AS [نوع گردش],t.Quantity AS [مقدار],t.Date AS [تاریخ],w.Number AS [شماره دستورکار],t.Note AS [توضیحات] FROM PartTransactions t JOIN SpareParts p ON p.Id=t.PartId LEFT JOIN WorkOrders w ON w.Id=t.WorkOrderId ORDER BY t.Id DESC";
        using var reader = cmd.ExecuteReader(); var dt = new DataTable(); dt.Load(reader); MainGrid.ItemsSource = dt.DefaultView;
        PageTitle.Text = "گردش انبار"; PageDescription.Text = "سوابق ورود و مصرف قطعات یدکی";
        AddButtonVisibility(false); MovementButton.Visibility = Visibility.Visible; HistoryButton.Visibility = Visibility.Collapsed;
    }

    private void EditPlan(long? id)
    {
        var dlg=new RecordDialog("Plan",id){Owner=this}; if(dlg.ShowDialog()!=true)return;
        var v=dlg.Values; if(dlg.EquipmentId<=0 || string.IsNullOrWhiteSpace(v.GetValueOrDefault("Title"))) { MessageBox.Show("انتخاب تجهیز و واردکردن عنوان برنامه الزامی است."); return; }
        if(!int.TryParse(v.GetValueOrDefault("IntervalDays"),out var days) || days<1) { MessageBox.Show("فاصله دوره باید عدد صحیح مثبت باشد."); return; }
        using var c=Database.Open(); using var cmd=c.CreateCommand();
        cmd.CommandText=id is null ? "INSERT INTO PMPlans(EquipmentId,Title,IntervalType,IntervalDays,Assignee,LastDone,NextDue,Instructions,Checklist,IsActive) VALUES($eq,$title,$type,$days,$assignee,$last,$next,$instructions,$checklist,$active)" : "UPDATE PMPlans SET EquipmentId=$eq,Title=$title,IntervalType=$type,IntervalDays=$days,Assignee=$assignee,LastDone=$last,NextDue=$next,Instructions=$instructions,Checklist=$checklist,IsActive=$active WHERE Id=$id";
        Bind(cmd,"$eq",dlg.EquipmentId); Bind(cmd,"$title",v.GetValueOrDefault("Title")); Bind(cmd,"$type",v.GetValueOrDefault("IntervalType")); Bind(cmd,"$days",days); Bind(cmd,"$assignee",v.GetValueOrDefault("Assignee")); Bind(cmd,"$last",v.GetValueOrDefault("LastDone")); Bind(cmd,"$next",v.GetValueOrDefault("NextDue")); Bind(cmd,"$instructions",v.GetValueOrDefault("Instructions")); Bind(cmd,"$checklist",v.GetValueOrDefault("Checklist")); Bind(cmd,"$active",v.GetValueOrDefault("IsActive")=="فعال"?1:0); if(id.HasValue)Bind(cmd,"$id",id.Value);
        try { cmd.ExecuteNonQuery(); LoadData(); } catch(Exception ex) { MessageBox.Show("ذخیره برنامه انجام نشد: "+ex.Message); }
    }
    private void EditWorkOrder(long? id)
    {
        var dlg=new RecordDialog("WorkOrder",id){Owner=this}; if(dlg.ShowDialog()!=true)return;
        var v=dlg.Values; if(dlg.EquipmentId<=0) { MessageBox.Show("انتخاب تجهیز الزامی است."); return; }
        if(!double.TryParse(v.GetValueOrDefault("Cost"),System.Globalization.NumberStyles.Any,System.Globalization.CultureInfo.InvariantCulture,out var cost) || cost<0 || !double.TryParse(v.GetValueOrDefault("DowntimeHours"),System.Globalization.NumberStyles.Any,System.Globalization.CultureInfo.InvariantCulture,out var downtime) || downtime<0) { MessageBox.Show("هزینه و مدت توقف باید عدد معتبر و غیرمنفی باشند."); return; }
        using var c=Database.Open(); using var cmd=c.CreateCommand();
        if(id is null) { cmd.CommandText="INSERT INTO WorkOrders(Number,EquipmentId,Type,Priority,Status,Assignee,DueDate,Cost,DowntimeHours,Description,CreatedAt) VALUES($number,$eq,$type,$priority,$status,$assignee,$due,$cost,$down,$desc,$created)"; Bind(cmd,"$number","WO-"+DateTime.Now.ToString("yyyyMMddHHmmssfff")); Bind(cmd,"$created",DateTime.Now.ToString("s")); }
        else { cmd.CommandText="UPDATE WorkOrders SET EquipmentId=$eq,Type=$type,Priority=$priority,Status=$status,Assignee=$assignee,DueDate=$due,Cost=$cost,DowntimeHours=$down,Description=$desc,CompletedDate=CASE WHEN $status='تکمیل‌شده' THEN date('now') ELSE NULL END WHERE Id=$id"; Bind(cmd,"$id",id.Value); }
        Bind(cmd,"$eq",dlg.EquipmentId); Bind(cmd,"$type",v.GetValueOrDefault("Type")); Bind(cmd,"$priority",v.GetValueOrDefault("Priority")); Bind(cmd,"$status",v.GetValueOrDefault("Status")); Bind(cmd,"$assignee",v.GetValueOrDefault("Assignee")); Bind(cmd,"$due",v.GetValueOrDefault("DueDate")); Bind(cmd,"$cost",cost); Bind(cmd,"$down",downtime); Bind(cmd,"$desc",v.GetValueOrDefault("Description"));
        try { cmd.ExecuteNonQuery(); if(v.GetValueOrDefault("Status")=="تکمیل‌شده") { long completedId=id ?? Convert.ToInt64(new SqliteCommand("SELECT last_insert_rowid()",c).ExecuteScalar()); CompleteLinkedPlan(c,completedId); } LoadData(); } catch(Exception ex) { MessageBox.Show("ذخیره دستورکار انجام نشد: "+ex.Message); }
    }
    private void Generate_Click(object sender,RoutedEventArgs e)
    {
        if(MainGrid.SelectedItem is not DataRowView row) { MessageBox.Show("ابتدا برنامه PM موردنظر را انتخاب کنید."); return; }
        long planId=Convert.ToInt64(row["Id"]); using var c=Database.Open(); using var cmd=c.CreateCommand(); cmd.CommandText="SELECT EquipmentId,Title,Assignee,NextDue,Instructions,Checklist,IsActive FROM PMPlans WHERE Id=$id"; cmd.Parameters.AddWithValue("$id",planId);
        using var r=cmd.ExecuteReader(); if(!r.Read())return; if(Convert.ToInt32(r["IsActive"])==0){MessageBox.Show("این برنامه غیرفعال است.");return;}
        var eq=Convert.ToInt64(r["EquipmentId"]); var title=r["Title"].ToString()??"سرویس دوره‌ای"; var assignee=r["Assignee"].ToString()??""; var due=r["NextDue"].ToString()??DateTime.Today.ToString("yyyy-MM-dd"); var desc=(r["Instructions"].ToString()??"")+"\\n"+(r["Checklist"].ToString()??""); r.Close();
        using var ins=c.CreateCommand(); ins.CommandText="INSERT INTO WorkOrders(Number,EquipmentId,PlanId,Type,Priority,Status,Assignee,DueDate,Description,CreatedAt) VALUES($number,$eq,$plan,'PM','متوسط','جدید',$assignee,$due,$desc,$created)";
        Bind(ins,"$number","WO-"+DateTime.Now.ToString("yyyyMMddHHmmssfff")); Bind(ins,"$eq",eq); Bind(ins,"$plan",planId); Bind(ins,"$assignee",assignee); Bind(ins,"$due",due); Bind(ins,"$desc",desc); Bind(ins,"$created",DateTime.Now.ToString("s")); ins.ExecuteNonQuery();
        MessageBox.Show("دستورکار با موفقیت ایجاد شد."); ShowPage("WorkOrders");
    }
    private static void CompleteLinkedPlan(SqliteConnection c,long? workOrderId)
    {
        if(!workOrderId.HasValue)return; using var q=c.CreateCommand(); q.CommandText="SELECT PlanId,CompletedDate FROM WorkOrders WHERE Id=$id"; q.Parameters.AddWithValue("$id",workOrderId.Value); using var r=q.ExecuteReader(); if(!r.Read() || r.IsDBNull(0))return; var planId=r.GetInt64(0); var completed=r.IsDBNull(1)?DateTime.Today.ToString("yyyy-MM-dd"):r.GetString(1); r.Close();
        using var u=c.CreateCommand(); u.CommandText="UPDATE PMPlans SET LastDone=$done,NextDue=date($done,'+' || IntervalDays || ' days') WHERE Id=$id"; Bind(u,"$done",completed); Bind(u,"$id",planId); u.ExecuteNonQuery();
    }
    private static void Bind(SqliteCommand cmd,string name,object? value)=>cmd.Parameters.AddWithValue(name,value??"");
    private void EditRecord(long? id)
    {
        var dlg=new EquipmentDialog(id); dlg.Owner=this;
        if(dlg.ShowDialog()==true)
        {
            using var c=Database.Open(); using var cmd=c.CreateCommand();
            if(id is null) cmd.CommandText="INSERT INTO Equipment(Code,Name,Category,Location,Criticality,Status,InstallDate,Model,SerialNumber,Description,CreatedAt) VALUES($code,$name,$cat,$loc,$crit,$status,$date,$model,$serial,$desc,$created)";
            else cmd.CommandText="UPDATE Equipment SET Code=$code,Name=$name,Category=$cat,Location=$loc,Criticality=$crit,Status=$status,InstallDate=$date,Model=$model,SerialNumber=$serial,Description=$desc WHERE Id=$id";
            cmd.Parameters.AddWithValue("$code",dlg.Code);cmd.Parameters.AddWithValue("$name",dlg.EquipmentName);
            cmd.Parameters.AddWithValue("$cat",dlg.Category);cmd.Parameters.AddWithValue("$loc",dlg.Location);
            cmd.Parameters.AddWithValue("$crit",dlg.Criticality);cmd.Parameters.AddWithValue("$status",dlg.Status);
            cmd.Parameters.AddWithValue("$date",dlg.InstallDate);cmd.Parameters.AddWithValue("$model",dlg.Model);
            cmd.Parameters.AddWithValue("$serial",dlg.Serial);cmd.Parameters.AddWithValue("$desc",dlg.Description);
            if(id is null)cmd.Parameters.AddWithValue("$created",DateTime.Now.ToString("s"));else cmd.Parameters.AddWithValue("$id",id);
            cmd.ExecuteNonQuery();LoadData();
        }
    }
}
