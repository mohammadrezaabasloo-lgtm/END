using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WallcretePM.Services;

namespace WallcretePM;

public sealed class JalaliDateField : UserControl
{
    private readonly TextBox _text;

    public string IsoValue
    {
        get => JalaliDate.ToIso(_text.Text);
        set => _text.Text = JalaliDate.FromIso(value);
    }

    public string DisplayValue => _text.Text;

    public JalaliDateField(string? isoValue = null)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _text = new TextBox
        {
            Height = 34,
            Padding = new Thickness(8, 5, 8, 5),
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = "تاریخ شمسی مانند ۱۴۰۵/۰۹/۱۱"
        };

        if (!string.IsNullOrWhiteSpace(isoValue))
            _text.Text = JalaliDate.FromIso(isoValue);

        var btn = new Button
        {
            Content = "▦",
            Width = 40,
            Height = 34,
            Margin = new Thickness(4, 0, 0, 0),
            Padding = new Thickness(5, 0, 5, 0),
            ToolTip = "انتخاب تاریخ از تقویم شمسی"
        };

        btn.Click += (_, _) =>
        {
            var initial = JalaliDate.Today;
            try
            {
                if (!string.IsNullOrWhiteSpace(_text.Text))
                    initial = JalaliDate.FromIso(JalaliDate.ToIso(_text.Text));
            }
            catch
            {
                // در صورت نامعتبر بودن متن، تقویم با تاریخ امروز باز می‌شود.
            }

            var dlg = new JalaliCalendarWindow(initial)
            {
                Owner = Window.GetWindow(this)
            };

            if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.SelectedIso))
                _text.Text = JalaliDate.FromIso(dlg.SelectedIso);
        };

        Grid.SetColumn(btn, 1);
        grid.Children.Add(_text);
        grid.Children.Add(btn);
        Content = grid;
    }
}
