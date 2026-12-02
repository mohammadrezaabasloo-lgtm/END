using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WallcretePM.Data;
using Microsoft.Data.Sqlite;
namespace WallcretePM;
public sealed class UserDialog : Window
{
 readonly TextBox full=new(), user=new(), mobile=new(); readonly PasswordBox pass=new(); readonly ComboBox role=new(), active=new(); readonly long? id;
 public string FullName=>full.Text.Trim(); public string UserName=>user.Text.Trim(); public string Mobile=>mobile.Text.Trim(); public string Password=>pass.Password; public string Role=>role.SelectedItem?.ToString()??"مشاهده‌گر"; public bool IsUserActive=>active.SelectedIndex==0;
 public UserDialog(long? userId=null){id=userId; Title=userId.HasValue?"ویرایش کاربر":"افزودن کاربر"; Width=440;Height=520;WindowStartupLocation=WindowStartupLocation.CenterOwner;ResizeMode=ResizeMode.NoResize;FlowDirection=FlowDirection.RightToLeft;Background=Brushes.White;
  var p=new StackPanel{Margin=new Thickness(22)}; AddField(p,"نام و نام خانوادگی",full); AddField(p,"نام کاربری",user); AddField(p,"شماره همراه",mobile); p.Children.Add(new TextBlock{Text="رمز عبور "+(userId.HasValue?"(برای تغییر وارد کنید)":"(الزامی)"),Margin=new Thickness(2,9,2,4),Foreground=Brushes.SlateGray}); pass.Height=34;p.Children.Add(pass);
  p.Children.Add(new TextBlock{Text="نقش کاربر",Margin=new Thickness(2,9,2,4),Foreground=Brushes.SlateGray}); role.Items.Add("مدیر");role.Items.Add("تکنسین");role.Items.Add("مشاهده‌گر");role.SelectedIndex=2;p.Children.Add(role);
  p.Children.Add(new TextBlock{Text="وضعیت حساب",Margin=new Thickness(2,9,2,4),Foreground=Brushes.SlateGray});active.Items.Add("فعال");active.Items.Add("غیرفعال");active.SelectedIndex=0;p.Children.Add(active);
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,20,0,0)};var save=new Button{Content="ذخیره",Width=100,Background=new SolidColorBrush(Color.FromRgb(37,99,235)),Foreground=Brushes.White};save.Click+=(_,_)=>{if(string.IsNullOrWhiteSpace(FullName)||string.IsNullOrWhiteSpace(UserName)||(!id.HasValue&&string.IsNullOrWhiteSpace(Password))){MessageBox.Show("نام، نام کاربری و رمز عبور الزامی است.");return;}if(!string.IsNullOrEmpty(Password)&&Password.Length<8){MessageBox.Show("رمز عبور باید حداقل ۸ نویسه باشد.");return;}DialogResult=true;};var cancel=new Button{Content="انصراف",Width=100};cancel.Click+=(_,_)=>DialogResult=false;buttons.Children.Add(save);buttons.Children.Add(cancel);p.Children.Add(buttons);Content=p;
  if(id.HasValue) LoadUser(id.Value);
 }
 static void AddField(Panel p,string label,TextBox box){p.Children.Add(new TextBlock{Text=label,Margin=new Thickness(2,9,2,4),Foreground=Brushes.SlateGray});box.Height=34;box.Padding=new Thickness(8,5,8,5);p.Children.Add(box);}
 void LoadUser(long key){using var c=Database.Open();using var q=c.CreateCommand();q.CommandText="SELECT FullName,UserName,Mobile,Role,IsActive FROM Users WHERE Id=$id";q.Parameters.AddWithValue("$id",key);using var r=q.ExecuteReader();if(r.Read()){full.Text=r.GetString(0);user.Text=r.GetString(1);mobile.Text=r.IsDBNull(2)?"":r.GetString(2);role.SelectedItem=r.IsDBNull(3)?"مشاهده‌گر":r.GetString(3);active.SelectedIndex=r.GetInt32(4)==1?0:1;}}
}
