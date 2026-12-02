using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using WallcretePM.Services;
namespace WallcretePM;
public sealed class JalaliCalendarWindow : Window
{
 private readonly ComboBox _month=new(),_year=new();
 private readonly UniformGrid _days=new(){Columns=7,Rows=6};
 private readonly TextBlock _selectedLabel=new();
 private int _y,_m,_selectedDay;
 private readonly (int Year,int Month,int Day) _today;
 public string SelectedIso {get;private set;}="";
 private static readonly string[] Months={"فروردین","اردیبهشت","خرداد","تیر","مرداد","شهریور","مهر","آبان","آذر","دی","بهمن","اسفند"};
 private static readonly string[] Weekdays={"شنبه","یکشنبه","دوشنبه","سه‌شنبه","چهارشنبه","پنجشنبه","جمعه"};
 private static readonly Brush Navy=new SolidColorBrush(Color.FromRgb(28,48,78));
 private static readonly Brush Blue=new SolidColorBrush(Color.FromRgb(37,99,235));
 private static readonly Brush Muted=new SolidColorBrush(Color.FromRgb(100,116,139));
 public JalaliCalendarWindow(string? initialIso=null)
 {
  Title="تقویم شمسی";Width=430;Height=520;ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterOwner;FlowDirection=FlowDirection.RightToLeft;Background=new SolidColorBrush(Color.FromRgb(241,245,249));
  _today=JalaliDate.TodayParts;_y=_today.Year;_m=_today.Month;_selectedDay=_today.Day;
  if(!string.IsNullOrWhiteSpace(initialIso)&&DateTime.TryParseExact(initialIso,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var dt)){var pc=new PersianCalendar();_y=pc.GetYear(dt);_m=pc.GetMonth(dt);_selectedDay=pc.GetDayOfMonth(dt);}
  var shell=new Border{Margin=new Thickness(14),Background=Brushes.White,CornerRadius=new CornerRadius(14),BorderBrush=new SolidColorBrush(Color.FromRgb(220,228,238)),BorderThickness=new Thickness(1),Effect=new DropShadowEffect{BlurRadius=18,ShadowDepth=3,Opacity=.14,Color=Colors.Black}};
  var root=new DockPanel();shell.Child=root;
  var header=new Border{Background=new LinearGradientBrush(Color.FromRgb(31,58,95),Color.FromRgb(43,83,137),45),CornerRadius=new CornerRadius(14,14,0,0),Padding=new Thickness(18,14,18,14)};
  var hstack=new StackPanel();hstack.Children.Add(new TextBlock{Text="انتخاب تاریخ",FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White});hstack.Children.Add(new TextBlock{Text="تقویم رسمی هجری شمسی",FontSize=11,Foreground=new SolidColorBrush(Color.FromRgb(207,220,239)),Margin=new Thickness(0,3,0,0)});header.Child=hstack;DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
  var content=new StackPanel{Margin=new Thickness(16,14,16,12)};
  var nav=new Grid{Margin=new Thickness(0,0,0,12)};nav.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});nav.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});nav.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var prev=NavButton("‹");prev.Click+=(_,_)=>Move(-1);Grid.SetColumn(prev,0);nav.Children.Add(prev);
  var selectors=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
  _month.Width=132;_month.Height=34;_month.ItemsSource=Months;_month.SelectedIndex=_m-1;_month.FontSize=13;_month.Margin=new Thickness(4,0,4,0);_month.SelectionChanged+=(_,_)=>{if(_month.SelectedIndex>=0){_m=_month.SelectedIndex+1;_selectedDay=Math.Min(_selectedDay,JalaliDate.DaysInMonth(_y,_m));RenderDays();}};
  _year.Width=88;_year.Height=34;_year.ItemsSource=Enumerable.Range(Math.Max(1,_today.Year-80),101).ToArray();_year.SelectedItem=_y;_year.FontSize=13;_year.Margin=new Thickness(4,0,4,0);_year.SelectionChanged+=(_,_)=>{if(_year.SelectedItem is int v){_y=v;_selectedDay=Math.Min(_selectedDay,JalaliDate.DaysInMonth(_y,_m));RenderDays();}};
  selectors.Children.Add(_month);selectors.Children.Add(_year);Grid.SetColumn(selectors,1);nav.Children.Add(selectors);
  var next=NavButton("›");next.Click+=(_,_)=>Move(1);Grid.SetColumn(next,2);nav.Children.Add(next);content.Children.Add(nav);
  var weekdays=new UniformGrid{Columns=7,Margin=new Thickness(0,0,0,6)};foreach(var d in Weekdays)weekdays.Children.Add(new TextBlock{Text=d,FontSize=10,FontWeight=FontWeights.SemiBold,Foreground=Muted,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,4,0,4)});content.Children.Add(weekdays);
  var calendarFrame=new Border{Background=new SolidColorBrush(Color.FromRgb(248,250,252)),CornerRadius=new CornerRadius(9),Padding=new Thickness(5)};calendarFrame.Child=_days;content.Children.Add(calendarFrame);
  _selectedLabel.Text=SelectedText();_selectedLabel.FontSize=12;_selectedLabel.Foreground=Navy;_selectedLabel.FontWeight=FontWeights.SemiBold;_selectedLabel.Margin=new Thickness(3,12,3,0);content.Children.Add(_selectedLabel);
  var footer=new Grid{Margin=new Thickness(0,14,0,0)};footer.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});footer.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});footer.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var today=ActionButton("امروز",false);today.Click+=(_,_)=>{_y=_today.Year;_m=_today.Month;_selectedDay=_today.Day;SyncSelectors();RenderDays();};Grid.SetColumn(today,0);footer.Children.Add(today);
  var cancel=ActionButton("انصراف",false);cancel.Click+=(_,_)=>{DialogResult=false;};Grid.SetColumn(cancel,1);cancel.HorizontalAlignment=HorizontalAlignment.Left;footer.Children.Add(cancel);
  var choose=ActionButton("انتخاب تاریخ",true);choose.Click+=(_,_)=>{SelectedIso=JalaliDate.ToIso(_y,_m,_selectedDay);DialogResult=true;};Grid.SetColumn(choose,2);footer.Children.Add(choose);
  content.Children.Add(footer);root.Children.Add(content);Content=shell;RenderDays();
 }
 private Button NavButton(string text)=>new(){Content=text,Width=34,Height=34,FontSize=21,Padding=new Thickness(0),Margin=new Thickness(2),Foreground=Navy,Background=new SolidColorBrush(Color.FromRgb(241,245,249)),BorderBrush=new SolidColorBrush(Color.FromRgb(226,232,240))};
 private Button ActionButton(string text,bool primary)=>new(){Content=text,Padding=new Thickness(14,7,14,7),Margin=new Thickness(3),FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=primary?Brushes.White:Navy,Background=primary?Blue:new SolidColorBrush(Color.FromRgb(241,245,249)),BorderBrush=primary?Blue:new SolidColorBrush(Color.FromRgb(226,232,240)),BorderThickness=new Thickness(1),Cursor=System.Windows.Input.Cursors.Hand};
 private void Move(int delta){_m+=delta;if(_m<1){_m=12;_y--;}if(_m>12){_m=1;_y++;}_selectedDay=Math.Min(_selectedDay,JalaliDate.DaysInMonth(_y,_m));SyncSelectors();RenderDays();}
 private void SyncSelectors(){_month.SelectedIndex=_m-1;_year.SelectedItem=_y;}
 private string SelectedText()=>$"تاریخ انتخابی: {PersianDigits(_selectedDay.ToString("00"))} {Months[_m-1]} {PersianDigits(_y.ToString())}";
 private static string PersianDigits(string s)=>s.Replace('0','۰').Replace('1','۱').Replace('2','۲').Replace('3','۳').Replace('4','۴').Replace('5','۵').Replace('6','۶').Replace('7','۷').Replace('8','۸').Replace('9','۹');
 private void RenderDays()
 {
  _days.Children.Clear();int offset=JalaliDate.FirstDayOfWeek(_y,_m),count=JalaliDate.DaysInMonth(_y,_m);
  for(int i=0;i<42;i++){int day=i-offset+1;if(day<1||day>count){_days.Children.Add(new Border{Margin=new Thickness(2)});continue;}
   bool selected=day==_selectedDay;bool isToday=_y==_today.Year&&_m==_today.Month&&day==_today.Day;
   var b=new Button{Content=PersianDigits(day.ToString()),Margin=new Thickness(2),Padding=new Thickness(2),MinHeight=38,FontSize=13,FontWeight=selected?FontWeights.Bold:FontWeights.Normal,Foreground=selected?Brushes.White:Navy,Background=selected?Blue:Brushes.White,BorderBrush=isToday&&!selected?Blue:new SolidColorBrush(Color.FromRgb(226,232,240)),BorderThickness=new Thickness(isToday&&!selected?1.5:1),Cursor=System.Windows.Input.Cursors.Hand};
   b.Click+=(_,_)=>{_selectedDay=day;RenderDays();};_days.Children.Add(b);
  }
  _selectedLabel.Text=SelectedText();
 }
}
