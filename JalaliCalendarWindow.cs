using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using WallcretePM.Services;
namespace WallcretePM;
public sealed class JalaliCalendarWindow : Window
{
    private readonly ComboBox _month=new(),_year=new(); private readonly UniformGrid _days=new(){Columns=7};
    private int _y,_m; public string SelectedIso {get;private set;}="";
    private static readonly string[] Months={"فروردین","اردیبهشت","خرداد","تیر","مرداد","شهریور","مهر","آبان","آذر","دی","بهمن","اسفند"};
    public JalaliCalendarWindow(string? initialIso=null)
    {
        Title="انتخاب تاریخ شمسی"; Width=390; Height=440; ResizeMode=ResizeMode.NoResize; WindowStartupLocation=WindowStartupLocation.CenterOwner; FlowDirection=FlowDirection.RightToLeft; Background=Brushes.White;
        var today=JalaliDate.TodayParts; _y=today.Year; _m=today.Month;
        if(!string.IsNullOrWhiteSpace(initialIso) && DateTime.TryParseExact(initialIso,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var dt)) { var pc=new System.Globalization.PersianCalendar(); _y=pc.GetYear(dt); _m=pc.GetMonth(dt); }
        var root=new DockPanel{Margin=new Thickness(14)};
        var top=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,10)};
        var prev=new Button{Content="‹",Width=35}; prev.Click+=(_,_)=>Move(-1);
        _month.Width=125; _month.ItemsSource=Months; _month.SelectedIndex=_m-1; _month.SelectionChanged+=(_,_)=>{if(_month.SelectedIndex>=0){_m=_month.SelectedIndex+1;RenderDays();}};
        _year.Width=90; _year.Margin=new Thickness(8,0,8,0); _year.ItemsSource=Enumerable.Range(today.Year-80,101).ToArray(); _year.SelectedItem=_y; _year.SelectionChanged+=(_,_)=>{if(_year.SelectedItem is int v){_y=v;RenderDays();}};
        var next=new Button{Content="›",Width=35}; next.Click+=(_,_)=>Move(1);
        top.Children.Add(prev); top.Children.Add(_month); top.Children.Add(_year); top.Children.Add(next); DockPanel.SetDock(top,Dock.Top); root.Children.Add(top);
        var weekdays=new UniformGrid{Columns=7,Margin=new Thickness(0,0,0,4)};
        foreach(var d in new[]{"ش","ی","د","س","چ","پ","ج"}) weekdays.Children.Add(new TextBlock{Text=d,FontWeight=FontWeights.Bold,TextAlignment=TextAlignment.Center,Foreground=new SolidColorBrush(Color.FromRgb(65,90,125)),Margin=new Thickness(2)});
        DockPanel.SetDock(weekdays,Dock.Top); root.Children.Add(weekdays);
        _days.Rows=6; root.Children.Add(_days);
        var bottom=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,12,0,0)};
        var todayBtn=new Button{Content="امروز",Margin=new Thickness(3),Padding=new Thickness(12,5,12,5)}; todayBtn.Click+=(_,_)=>{_y=today.Year;_m=today.Month;_year.SelectedItem=_y;_month.SelectedIndex=_m-1;RenderDays();};
        var cancel=new Button{Content="انصراف",Margin=new Thickness(3),Padding=new Thickness(12,5,12,5)}; cancel.Click+=(_,_)=>{DialogResult=false;};
        bottom.Children.Add(todayBtn); bottom.Children.Add(cancel); DockPanel.SetDock(bottom,Dock.Bottom); root.Children.Add(bottom); Content=root; RenderDays();
    }
    private void Move(int delta){_m+=delta;if(_m<1){_m=12;_y--;}if(_m>12){_m=1;_y++;}_year.SelectedItem=_y;_month.SelectedIndex=_m-1;RenderDays();}
    private void RenderDays()
    {
        if(_days is null)return; _days.Children.Clear(); int offset=JalaliDate.FirstDayOfWeek(_y,_m), count=JalaliDate.DaysInMonth(_y,_m);
        for(int i=0;i<42;i++)
        {
            int day=i-offset+1;
            if(day<1||day>count){_days.Children.Add(new Border{Margin=new Thickness(2)});continue;}
            var b=new Button{Content=day.ToString(),Margin=new Thickness(2),Padding=new Thickness(3),Background=Brushes.White,BorderBrush=new SolidColorBrush(Color.FromRgb(220,228,238))};
            b.Click+=(_,_)=>{SelectedIso=JalaliDate.ToIso(_y,_m,day);DialogResult=true;}; _days.Children.Add(b);
        }
    }
}
