using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WallcretePM.Services;
namespace WallcretePM;
public sealed class JalaliDateField : UserControl
{
    private readonly TextBox _text=new(){Padding=new Thickness(7),VerticalContentAlignment=VerticalAlignment.Center,MinHeight=32};
    public string IsoValue {get=>JalaliDate.ToIso(_text.Text);set=>_text.Text=JalaliDate.FromIso(value);}
    public string DisplayValue=>_text.Text.Trim();
    public JalaliDateField(string? initialIso=null)
    {
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition{Width=42});
        _text.Text=JalaliDate.FromIso(initialIso);grid.Children.Add(_text);
        var b=new Button{Content="▦",ToolTip="انتخاب تاریخ از تقویم شمسی",Margin=new Thickness(3,0,0,0),Padding=new Thickness(4),Background=new SolidColorBrush(Color.FromRgb(234,241,251))};Grid.SetColumn(b,1);grid.Children.Add(b);
        b.Click+=(_,_)=>{var w=new JalaliCalendarWindow(IsoValue){Owner=Window.GetWindow(this)};if(w.ShowDialog()==true&&w.SelectedIsoDate is not null)_text.Text=JalaliDate.FromIso(w.SelectedIsoDate);};Content=grid;
    }
}
