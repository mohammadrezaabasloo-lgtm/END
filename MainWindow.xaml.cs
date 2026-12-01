using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ClosedXML.Excel;

namespace PMPaydar;

public partial class MainWindow : Window
{
    private long _selectedDeviceId;
    private long _selectedActivityId;
    public MainWindow()
    {
        InitializeComponent();
        RecordDate.Text = PersianDate.Today();
        RefreshAll();
    }

    private void RefreshAll()
    {
        var devices=Database.Devices();
        DeviceGrid.ItemsSource=devices;
        ActivityDevice.ItemsSource=devices;
        RecordDevice.ItemsSource=devices;
        if(ActivityDevice.SelectedItem is null && devices.Count>0) ActivityDevice.SelectedIndex=0;
        if(RecordDevice.SelectedItem is null && devices.Count>0) RecordDevice.SelectedIndex=0;
        ActivityGrid.ItemsSource=Database.Activities();
        RecordGrid.ItemsSource=Database.Records(SearchText?.Text);
        var due=Database.DueItems(); DueGrid.ItemsSource=due;
        DeviceCount.Text=devices.Count.ToString(); ActivityCount.Text=Database.Activities().Count.ToString(); RecordCount.Text=Database.Records().Count.ToString(); OverdueCount.Text=due.Count(x=>x.DaysRemaining<0).ToString();
    }

    private void SaveDevice_Click(object sender,RoutedEventArgs e)
    {
        if(string.IsNullOrWhiteSpace(DeviceName.Text)){MessageBox.Show("نام دستگاه را وارد کنید.");return;}
        Database.SaveDevice(new(){Id=_selectedDeviceId,Name=DeviceName.Text.Trim(),Code=DeviceCode.Text.Trim(),Location=DeviceLocation.Text.Trim(),Manufacturer=DeviceManufacturer.Text.Trim(),Model=DeviceModel.Text.Trim(),Notes=DeviceNotes.Text.Trim()});
        ClearDeviceForm();RefreshAll();
    }
    private void DeviceGrid_SelectionChanged(object sender,SelectionChangedEventArgs e)
    {
        if(DeviceGrid.SelectedItem is not Device d)return;_selectedDeviceId=d.Id;DeviceName.Text=d.Name;DeviceCode.Text=d.Code;DeviceLocation.Text=d.Location;DeviceManufacturer.Text=d.Manufacturer;DeviceModel.Text=d.Model;DeviceNotes.Text=d.Notes;
    }
    private void ClearDevice_Click(object sender,RoutedEventArgs e)=>ClearDeviceForm();
    private void ClearDeviceForm(){_selectedDeviceId=0;DeviceName.Clear();DeviceCode.Clear();DeviceLocation.Clear();DeviceManufacturer.Clear();DeviceModel.Clear();DeviceNotes.Clear();DeviceGrid.SelectedItem=null;}
    private void DeleteDevice_Click(object sender,RoutedEventArgs e)
    {
        if(DeviceGrid.SelectedItem is not Device d){MessageBox.Show("ابتدا دستگاهی را انتخاب کنید.");return;}
        if(MessageBox.Show("با حذف دستگاه، فعالیت‌ها و سوابق وابسته نیز حذف می‌شوند. ادامه می‌دهید؟","تأیید حذف",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes){Database.DeleteDevice(d.Id);ClearDeviceForm();RefreshAll();}
    }

    private void SaveActivity_Click(object sender,RoutedEventArgs e)
    {
        if(ActivityDevice.SelectedItem is not Device d || string.IsNullOrWhiteSpace(ActivityTitle.Text) || !int.TryParse(ActivityInterval.Text,out var days) || days<1){MessageBox.Show("دستگاه، عنوان فعالیت و فاصله تکرار معتبر (حداقل یک روز) را وارد کنید.");return;}
        Database.SaveActivity(new(){Id=_selectedActivityId,DeviceId=d.Id,Title=ActivityTitle.Text.Trim(),IntervalDays=days,Instructions=ActivityInstructions.Text.Trim(),IsActive=ActivityActive.IsChecked==true});ClearActivityForm();RefreshAll();
    }
    private void ActivityGrid_SelectionChanged(object sender,SelectionChangedEventArgs e)
    {
        if(ActivityGrid.SelectedItem is not ActivityDefinition a)return;_selectedActivityId=a.Id;ActivityDevice.SelectedItem=Database.Devices().FirstOrDefault(x=>x.Id==a.DeviceId);ActivityTitle.Text=a.Title;ActivityInterval.Text=a.IntervalDays.ToString();ActivityInstructions.Text=a.Instructions;ActivityActive.IsChecked=a.IsActive;
    }
    private void ClearActivity_Click(object sender,RoutedEventArgs e)=>ClearActivityForm();
    private void ClearActivityForm(){_selectedActivityId=0;ActivityTitle.Clear();ActivityInterval.Clear();ActivityInstructions.Clear();ActivityActive.IsChecked=true;ActivityGrid.SelectedItem=null;}
    private void DeleteActivity_Click(object sender,RoutedEventArgs e)
    {
        if(ActivityGrid.SelectedItem is not ActivityDefinition a){MessageBox.Show("ابتدا فعالیتی را انتخاب کنید.");return;}
        if(MessageBox.Show("با حذف فعالیت، سوابق مربوط به آن نیز حذف می‌شود. ادامه می‌دهید؟","تأیید حذف",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes){Database.DeleteActivity(a.Id);ClearActivityForm();RefreshAll();}
    }

    private void RecordDevice_SelectionChanged(object sender,SelectionChangedEventArgs e)
    {
        if(RecordActivity is null)return;
        if(RecordDevice.SelectedItem is Device d){RecordActivity.ItemsSource=Database.Activities(d.Id).Where(x=>x.IsActive).ToList();if(RecordActivity.Items.Count>0)RecordActivity.SelectedIndex=0;}
    }
    private void SaveRecord_Click(object sender,RoutedEventArgs e)
    {
        if(RecordDevice.SelectedItem is not Device d || RecordActivity.SelectedItem is not ActivityDefinition a){MessageBox.Show("برای دستگاه انتخاب‌شده ابتدا فعالیت تعریف کنید.");return;}
        if(!PersianDate.TryParse(RecordDate.Text,out var date)){MessageBox.Show("تاریخ شمسی معتبر وارد کنید؛ مانند 1405/09/10.");return;}
        if(date.Date>DateTime.Today.AddDays(1)){MessageBox.Show("تاریخ ثبت نمی‌تواند بیش از یک روز در آینده باشد.");return;}
        var result=(RecordResult.SelectedItem as ComboBoxItem)?.Content?.ToString()??"انجام شد";
        Database.AddRecord(new(){DeviceId=d.Id,ActivityId=a.Id,DateIso=PersianDate.ToIso(date),Technician=Technician.Text.Trim(),Description=RecordDescription.Text.Trim(),Result=result});
        Technician.Clear();RecordDescription.Clear();RecordDate.Text=PersianDate.Today();RefreshAll();MessageBox.Show("سابقه سرویس با موفقیت ثبت شد.");
    }

    private void Search_Click(object sender,RoutedEventArgs e)=>RecordGrid.ItemsSource=Database.Records(SearchText.Text.Trim());
    private void Refresh_Click(object sender,RoutedEventArgs e){SearchText.Clear();RefreshAll();}
    private void DeleteRecord_Click(object sender,RoutedEventArgs e)
    {
        if(RecordGrid.SelectedItem is not MaintenanceRecord r){MessageBox.Show("ابتدا یک سابقه را انتخاب کنید.");return;}
        if(MessageBox.Show("سابقه انتخاب‌شده حذف شود؟","تأیید",MessageBoxButton.YesNo)==MessageBoxResult.Yes){Database.DeleteRecord(r.Id);RefreshAll();}
    }
    private void Export_Click(object sender,RoutedEventArgs e)
    {
        var dialog=new SaveFileDialog{Filter="Excel Workbook (*.xlsx)|*.xlsx",FileName=$"PM-Paydar-{PersianDate.Today().Replace('/','-')}.xlsx"};
        if(dialog.ShowDialog()!=true)return;
        try
        {
            using var book=new XLWorkbook();
            var records=Database.Records();var sheet=book.Worksheets.Add("سوابق سرویس");
            string[] headers={"ردیف","دستگاه","فعالیت","تاریخ شمسی","تکنسین","نتیجه","شرح عملیات"};
            for(int i=0;i<headers.Length;i++)sheet.Cell(1,i+1).Value=headers[i];
            var row=2;foreach(var r in records){sheet.Cell(row,1).Value=row-1;sheet.Cell(row,2).Value=r.DeviceName;sheet.Cell(row,3).Value=r.ActivityName;sheet.Cell(row,4).Value=r.DatePersian;sheet.Cell(row,5).Value=r.Technician;sheet.Cell(row,6).Value=r.Result;sheet.Cell(row,7).Value=r.Description;row++;}
            StyleSheet(sheet,headers.Length);
            var activities=Database.Activities();var plan=book.Worksheets.Add("برنامه سرویس");string[] h2={"دستگاه","فعالیت","فاصله (روز)","آخرین سرویس","موعد بعدی","وضعیت"};for(int i=0;i<h2.Length;i++)plan.Cell(1,i+1).Value=h2[i];
            row=2;foreach(var x in Database.DueItems()){plan.Cell(row,1).Value=x.Device;plan.Cell(row,2).Value=x.Activity;plan.Cell(row,3).Value=activities.FirstOrDefault(a=>a.Id==x.ActivityId)?.IntervalDays??0;plan.Cell(row,4).Value=x.LastService;plan.Cell(row,5).Value=x.DueDate;plan.Cell(row,6).Value=x.Status;row++;}StyleSheet(plan,h2.Length);
            book.SaveAs(dialog.FileName);MessageBox.Show("فایل Excel شامل سوابق و برنامه سرویس ایجاد شد.");
        }
        catch(Exception ex){MessageBox.Show(ex.Message,"خطا در خروجی Excel");}
    }
    private static void StyleSheet(IXLWorksheet s,int columns){s.RightToLeft=true;s.Row(1).Style.Font.Bold=true;s.Row(1).Style.Fill.BackgroundColor=XLColor.FromHtml("#D6A84F");s.SheetView.FreezeRows(1);s.Columns(1,columns).AdjustToContents();}
    private void Backup_Click(object sender,RoutedEventArgs e)
    {
        var dialog=new SaveFileDialog{Filter="SQLite Database (*.db)|*.db",FileName=$"PM-Paydar-Backup-{PersianDate.Today().Replace('/','-')}.db"};if(dialog.ShowDialog()!=true)return;
        try{Database.Backup(dialog.FileName);MessageBox.Show("نسخه پشتیبان با موفقیت ذخیره شد.");}catch(Exception ex){MessageBox.Show(ex.Message,"خطا در پشتیبان‌گیری");}
    }
}
