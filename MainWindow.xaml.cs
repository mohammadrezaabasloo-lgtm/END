using Microsoft.Data.Sqlite;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using WallcretePM.Data;
using WallcretePM.Services;

namespace WallcretePM;
public partial class MainWindow : Window
{
    private string _page = "Dashboard";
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
        ["Settings"]=("تنظیمات و پشتیبان‌گیری","Settings","تنظیمات شرکت و تهیه نسخه پشتیبان از پایگاه داده")
    };
    public MainWindow()
    {
        InitializeComponent();
        DateText.Text = JalaliDate.Today;
        ShowPage("Dashboard");
    }
    private void Nav_Click(object sender,RoutedEventArgs e) => ShowPage((string)((Button)sender).Tag);
    private void ShowPage(string page)
    {
        _page=page; var p=_pages[page]; PageTitle.Text=p.Title; PageDescription.Text=p.Description;
        bool dataPage = page is "Equipment" or "Plans" or "WorkOrders" or "Parts" or "Users";
        AddButtonVisibility(dataPage);
        LoadData();
    }
    private void AddButtonVisibility(bool visible)
    {
        foreach(var b in ((StackPanel)Navigation).Children.OfType<Button>())
            if(b.Content?.ToString()=="افزودن" || b.Content?.ToString()=="ویرایش" || b.Content?.ToString()=="حذف")
                b.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
    }
    private void LoadData()
    {
        using var c=Database.Open(); using var cmd=c.CreateCommand();
        if(_page=="Dashboard")
        {
            cmd.CommandText="""
            SELECT 'تعداد تجهیزات' AS عنوان, COUNT(*) AS مقدار FROM Equipment
            UNION ALL SELECT 'دستورکارهای باز', COUNT(*) FROM WorkOrders WHERE Status NOT IN ('تکمیل‌شده','لغوشده')
            UNION ALL SELECT 'دستورکارهای معوق', COUNT(*) FROM WorkOrders WHERE DueDate < date('now') AND Status NOT IN ('تکمیل‌شده','لغوشده')
            UNION ALL SELECT 'قطعات زیر حداقل موجودی', COUNT(*) FROM SpareParts WHERE Stock < MinStock;
            """;
        }
        else if(_page=="Calendar")
        {
            cmd.CommandText="SELECT Number AS شماره,Type AS نوع,Status AS وضعیت,DueDate AS سررسید,Assignee AS مسئول,Description AS شرح FROM WorkOrders ORDER BY DueDate";
        }
        else if(_page=="Reports")
        {
            cmd.CommandText="SELECT Number AS شماره,Type AS نوع,Status AS وضعیت,Cost AS هزینه,DowntimeHours AS [ساعت توقف],CompletedDate AS [تاریخ تکمیل] FROM WorkOrders ORDER BY Id DESC";
        }
        else if(_page=="Settings")
        {
            cmd.CommandText="SELECT 'مسیر پایگاه داده' AS عنوان, $path AS مقدار UNION ALL SELECT 'نسخه', '1.0.0' UNION ALL SELECT 'تاریخ شمسی', $date";
            cmd.Parameters.AddWithValue("$path",Database.DbPath); cmd.Parameters.AddWithValue("$date",JalaliDate.Today);
        }
        else
        {
            string table=_pages[_page].Table;
            cmd.CommandText=$"SELECT * FROM {table} ORDER BY Id DESC";
        }
        using var reader=cmd.ExecuteReader(); var dt=new DataTable(); dt.Load(reader); MainGrid.ItemsSource=dt.DefaultView;
    }
    private void Refresh_Click(object s,RoutedEventArgs e)=>LoadData();
    private void Add_Click(object s,RoutedEventArgs e)
    {
        if(_page=="Equipment") EditRecord(null);
        else MessageBox.Show("فرم اختصاصی این بخش در مرحله بعد تکمیل می‌شود. ساختار پایگاه داده این بخش ایجاد شده است.","والکریت PM");
    }
    private void Edit_Click(object s,RoutedEventArgs e)
    {
        if(MainGrid.SelectedItem is not DataRowView row){MessageBox.Show("ابتدا یک ردیف انتخاب کنید.");return;}
        if(_page=="Equipment") EditRecord(Convert.ToInt64(row["Id"]));
        else MessageBox.Show("ویرایش این بخش در مرحله تکمیل فرم‌های اختصاصی انجام می‌شود.");
    }
    private void Delete_Click(object s,RoutedEventArgs e)
    {
        if(_page!="Equipment" || MainGrid.SelectedItem is not DataRowView row){MessageBox.Show("برای حذف، یک تجهیز را انتخاب کنید.");return;}
        if(MessageBox.Show("آیا از حذف تجهیز انتخاب‌شده مطمئن هستید؟","تأیید حذف",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        using var c=Database.Open(); using var cmd=c.CreateCommand(); cmd.CommandText="DELETE FROM Equipment WHERE Id=$id";cmd.Parameters.AddWithValue("$id",row["Id"]);cmd.ExecuteNonQuery();LoadData();
    }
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
