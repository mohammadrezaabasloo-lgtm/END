using System.Windows;
using System.Windows.Controls;
using WallcretePM.Data;
namespace WallcretePM;
public partial class EquipmentDialog : Window
{
 public string Code=>CodeBox.Text.Trim(); public string EquipmentName=>NameBox.Text.Trim();
 public string Category=>CategoryBox.Text; public string Location=>LocationBox.Text;
 public string Criticality=>(CriticalityBox.SelectedItem as ComboBoxItem)?.Content?.ToString()??"عادی";
 public string Status=>(StatusBox.SelectedItem as ComboBoxItem)?.Content?.ToString()??"فعال";
 private readonly JalaliDateField _installDate;
 public string InstallDate=>_installDate.IsoValue; public string Model=>ModelBox.Text; public string Serial=>SerialBox.Text; public string Description=>DescriptionBox.Text;
 public EquipmentDialog(long? id)
 {
  InitializeComponent();CriticalityBox.SelectedIndex=0;StatusBox.SelectedIndex=0;
  _installDate=new JalaliDateField(); DateHost.Children.Add(_installDate);
  if(id is null)return;
  using var c=Database.Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT * FROM Equipment WHERE Id=$id";cmd.Parameters.AddWithValue("$id",id);
  using var r=cmd.ExecuteReader();if(r.Read()){
   CodeBox.Text=V(r,"Code");NameBox.Text=V(r,"Name");CategoryBox.Text=V(r,"Category");LocationBox.Text=V(r,"Location");
   SetCombo(CriticalityBox,V(r,"Criticality"));SetCombo(StatusBox,V(r,"Status"));_installDate.IsoValue=V(r,"InstallDate");ModelBox.Text=V(r,"Model");SerialBox.Text=V(r,"SerialNumber");DescriptionBox.Text=V(r,"Description");
  }
 }
 static string V(Microsoft.Data.Sqlite.SqliteDataReader r,string n)=>r[n]?.ToString()??"";
 static void SetCombo(ComboBox c,string value){foreach(ComboBoxItem i in c.Items)if(i.Content?.ToString()==value)c.SelectedItem=i;}
 private void Save_Click(object s,RoutedEventArgs e)
 {
  if(string.IsNullOrWhiteSpace(Code)||string.IsNullOrWhiteSpace(EquipmentName)){MessageBox.Show("کد و نام تجهیز الزامی است.");return;}
  try { _=InstallDate; DialogResult=true; } catch(Exception ex) { MessageBox.Show("تاریخ نصب معتبر نیست. قالب شمسی مانند ۱۴۰۵/۰۹/۱۱ را وارد کنید.\n"+ex.Message); }
 }
 private void Cancel_Click(object s,RoutedEventArgs e)=>DialogResult=false;
}
