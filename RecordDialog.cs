using Microsoft.Data.Sqlite;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WallcretePM.Data;

namespace WallcretePM;

public sealed class RecordDialog : Window
{
    private readonly Dictionary<string, Control> _fields = new();
    private readonly string _kind;
    private readonly long? _id;
    public Dictionary<string, string> Values { get; } = new();

    public RecordDialog(string kind, long? id = null)
    {
        _kind = kind; _id = id;
        Title = kind == "Plan" ? "تعریف برنامه نگهداری دوره‌ای" : "ثبت دستورکار";
        Width = 620; Height = 760; MinHeight = 600; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft; Background = Brushes.White; ResizeMode = ResizeMode.CanResize;
        var root = new DockPanel { Margin = new Thickness(18) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
        var save = new Button { Content = "ذخیره", Width = 100, Margin = new Thickness(4), IsDefault = true };
        save.Click += (_, _) =>
        {
            try { foreach (var p in _fields) Values[p.Key] = GetValue(p.Value); DialogResult = true; }
            catch(Exception ex) { MessageBox.Show("تاریخ واردشده معتبر نیست. از قالب شمسی مانند ۱۴۰۵/۰۹/۱۱ استفاده کنید.\n"+ex.Message,"بررسی تاریخ",MessageBoxButton.OK,MessageBoxImage.Warning); }
        };
        var cancel = new Button { Content = "انصراف", Width = 100, Margin = new Thickness(4), IsCancel = true };
        buttons.Children.Add(save); buttons.Children.Add(cancel); DockPanel.SetDock(buttons, Dock.Bottom); root.Children.Add(buttons);
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var panel = new StackPanel(); scroll.Content = panel; root.Children.Add(scroll);
        AddCombo(panel, "EquipmentId", "تجهیز", GetEquipment(), "");
        if (kind == "Plan")
        {
            AddText(panel,"Title","عنوان برنامه *"); AddCombo(panel,"IntervalType","تناوب",new[]{"روزانه","هفتگی","ماهانه","فصلی","شش‌ماهه","سالانه","دوره دلخواه"},"ماهانه");
            AddText(panel,"IntervalDays","فاصله به روز", "30"); AddText(panel,"Assignee","مسئول اجرا"); AddDate(panel,"LastDone","آخرین انجام");
            AddDate(panel,"NextDue","سررسید بعدی",DateTime.Today.AddMonths(1).ToString("yyyy-MM-dd")); AddText(panel,"Instructions","دستورالعمل اجرا"); AddText(panel,"Checklist","چک‌لیست (هر مورد در یک خط)", multiline:true);
            AddCombo(panel,"IsActive","وضعیت",new[]{"فعال","غیرفعال"},"فعال");
        }
        else
        {
            AddCombo(panel,"Type","نوع دستورکار",new[]{"PM","تعمیراتی","اضطراری","بازرسی"},"PM"); AddCombo(panel,"Priority","اولویت",new[]{"عادی","متوسط","بالا","بحرانی"},"متوسط");
            AddCombo(panel,"Status","وضعیت",new[]{"جدید","در حال انجام","در انتظار قطعه","تکمیل‌شده","لغوشده"},"جدید");
            AddText(panel,"Assignee","مسئول اجرا"); AddDate(panel,"DueDate","تاریخ سررسید",DateTime.Today.ToString("yyyy-MM-dd"));
            AddText(panel,"Cost","هزینه", "0"); AddText(panel,"DowntimeHours","مدت توقف (ساعت)","0"); AddText(panel,"Description","شرح عملیات",multiline:true);
        }
        Content = root;
        if (id.HasValue) LoadExisting();
    }

    private static string[] GetEquipment()
    {
        using var c=Database.Open(); using var cmd=c.CreateCommand(); cmd.CommandText="SELECT Id || ' - ' || Code || ' - ' || Name FROM Equipment ORDER BY Name";
        var list=new List<string>(); using var r=cmd.ExecuteReader(); while(r.Read()) list.Add(r.GetString(0)); return list.ToArray();
    }
    private void AddText(Panel panel,string key,string label,string value="",bool multiline=false)
    {
        panel.Children.Add(new TextBlock{Text=label,Margin=new Thickness(2,8,2,3),Foreground=new SolidColorBrush(Color.FromRgb(45,62,82)),FontWeight=FontWeights.SemiBold});
        var t=new TextBox{Text=value,Padding=new Thickness(8),MinHeight=32,AcceptsReturn=multiline,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=multiline?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled,Height=multiline?85:32};
        panel.Children.Add(t); _fields[key]=t;
    }
    private void AddDate(Panel panel,string key,string label,string value="")
    {
        panel.Children.Add(new TextBlock{Text=label,Margin=new Thickness(2,8,2,3),Foreground=new SolidColorBrush(Color.FromRgb(45,62,82)),FontWeight=FontWeights.SemiBold});
        var date=new JalaliDateField(value); panel.Children.Add(date); _fields[key]=date;
    }
    private void AddCombo(Panel panel,string key,string label,IEnumerable<string> options,string selected)
    {
        panel.Children.Add(new TextBlock{Text=label,Margin=new Thickness(2,8,2,3),Foreground=new SolidColorBrush(Color.FromRgb(45,62,82)),FontWeight=FontWeights.SemiBold});
        var combo=new ComboBox{ItemsSource=options,Padding=new Thickness(6),MinHeight=32,SelectedItem=selected}; if(key=="EquipmentId" && combo.Items.Count>0) combo.SelectedIndex=0;
        panel.Children.Add(combo); _fields[key]=combo;
    }
    private static string GetValue(Control c) => c switch { TextBox t=>t.Text.Trim(), ComboBox b=>b.SelectedItem?.ToString()??"", JalaliDateField d=>d.IsoValue, _=>"" };
    private void LoadExisting()
    {
        using var c=Database.Open(); using var cmd=c.CreateCommand(); cmd.CommandText=_kind=="Plan"?"SELECT * FROM PMPlans WHERE Id=$id":"SELECT * FROM WorkOrders WHERE Id=$id"; cmd.Parameters.AddWithValue("$id",_id);
        using var r=cmd.ExecuteReader(); if(!r.Read()) return;
        foreach(var key in _fields.Keys)
        {
            string dbKey=key; string value="";
            if(key=="EquipmentId") { var eid=r[dbKey]?.ToString()??""; var item=GetEquipment().FirstOrDefault(x=>x.StartsWith(eid+" - ")); value=item??""; }
            else if(key=="IsActive") value=Convert.ToInt32(r[dbKey])==1?"فعال":"غیرفعال";
            else if(r.GetOrdinal(dbKey)>=0 && !r.IsDBNull(r.GetOrdinal(dbKey))) value=r[dbKey].ToString()??"";
            if(_fields[key] is TextBox t) t.Text=value;
            if(_fields[key] is JalaliDateField d) d.IsoValue=value;
            if(_fields[key] is ComboBox b && b.Items.Contains(value)) b.SelectedItem=value;
        }
    }
    public long EquipmentId
    {
        get { var raw=Values.GetValueOrDefault("EquipmentId",""); var first=raw.Split(' ',StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(); return long.TryParse(first,out var id)?id:0; }
    }
}
