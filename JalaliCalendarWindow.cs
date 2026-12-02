using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using WallcretePM.Services;
namespace WallcretePM;
public sealed class JalaliCalendarWindow : Window
{
    private readonly ComboBox _month=new(){Width=125,Margin=new Thickness(4)};
    private readonly ComboBox _year=new(){Width=95,Margin=new Thickness(4)};
    private readonly UniformGrid _days=new(){Columns=7};
    public string? SelectedIsoDate {get;private set;}
    public JalaliCalendarWindow(string? currentIso=null)
    {
        Title="انتخاب تاریخ شمسی"; Width=360; Height=390; ResizeMode=ResizeMode.NoResize; WindowStartupLocation=WindowStartupLocation.CenterOwner; FlowDirection=FlowDirection.RightToLeft; Background=Brushes.White;
        var today=JalaliDate.TodayParts; int y=today.Year,m=today.Month;
        var root=new DockPanel{Margin=new Thickness(12)};
        var top=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
        _month.ItemsSource=new[]{"فروردین","اردیبهشت","خرداد","تیر","مرداد","شهریور","مهر","آبان","آذر","دی","بهمن","اسفند"};
        _year.ItemsSource=Enumerable.Range(today.Year-80,today.Year+21-(today.Year-80)).ToArray();
        if(DateTime.TryParseExact(currentIso,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var dt)){var pc=new System.Globalization.PersianCalendar();y=pc.GetYear(dt);m=pc.GetMonth(dt);}
        _month.SelectedIndex=m-1;_year.SelectedItem=y;
        var prev=new Button{Content="‹",Width=32};var next=new Button{Content="›",Width=32};prev.Click+=(_,_)=>Move(-1);next.Click+=(_,_)=>Move(1);
        top.Children.Add(prev);top.Children.Add(_month);top.Children.Add(_year);top.Children.Add(next);DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var names=new[]{"شنبه","یکشنبه","دوشنبه","سه‌شنبه","چهارشنبه","پنجشنبه","جمعه"};var header=new UniformGrid{Columns=7,Margin=new Thickness(0,12,0,4)};foreach(var n in names)header.Children.Add(new TextBlock{Text=n,FontSize=10,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center});DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        _month.SelectionChanged+=(_,_)=>Render();_year.SelectionChanged+=(_,_)=>Render();root.Children.Add(_days);Content=root;Render();
    }
    private void Move(int delta){int m=_month.SelectedIndex+1+(int)delta,y=(int)(_year.SelectedItem??JalaliDate.TodayParts.Year);if(m<1){m=12;y--;}if(m>12){m=1;y++;}if(_year.Items.Contains(y))_year.SelectedItem=y;_month.SelectedIndex=m-1;Render();}
    private void Render(){if(_month.SelectedIndex<0||_year.SelectedItem is null)return;_days.Children.Clear();int y=(int)_year.SelectedItem,m=_month.SelectedIndex+1;for(int i=0;i<JalaliDate.FirstDayOfWeek(y,m);i++)_days.Children.Add(new Border());for(int d=1;d<=JalaliDate.DaysInMonth(y,m);d++){int day=d;var b=new Button{Content=d.ToString(),Margin=new Thickness(2),Padding=new Thickness(4),Background=new SolidColorBrush(Color.FromRgb(238,243,250)),BorderBrush=new SolidColorBrush(Color.FromRgb(215,224,235))};b.Click+=(_,_)=>{SelectedIsoDate=JalaliDate.ToIso(y,m,day);DialogResult=true;};_days.Children.Add(b);}}
}
