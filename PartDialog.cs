using Microsoft.Data.Sqlite;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WallcretePM.Data;

namespace WallcretePM;

public sealed class PartDialog : Window
{
    private readonly TextBox _code = Field(), _name = Field(), _unit = Field("عدد"),
        _stock = Field("0"), _min = Field("0"), _price = Field("0"), _location = Field();
    public string Code => _code.Text.Trim();
    public string PartName => _name.Text.Trim();
    public string Unit => _unit.Text.Trim();
    public string Stock => _stock.Text.Trim();
    public string MinStock => _min.Text.Trim();
    public string UnitPrice => _price.Text.Trim();
    public string Location => _location.Text.Trim();

    public PartDialog(long? id = null)
    {
        Title = id.HasValue ? "ویرایش قطعه یدکی" : "ثبت قطعه یدکی جدید";
        Width = 520; Height = 620; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft; Background = Brushes.White; ResizeMode = ResizeMode.NoResize;
        var root = new DockPanel { Margin = new Thickness(20) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var save = new Button { Content = "ذخیره", Width = 100, Margin = new Thickness(4), IsDefault = true };
        save.Click += (_, _) => DialogResult = true;
        buttons.Children.Add(save); buttons.Children.Add(new Button { Content = "انصراف", Width = 100, Margin = new Thickness(4), IsCancel = true });
        DockPanel.SetDock(buttons, Dock.Bottom); root.Children.Add(buttons);
        var panel = new StackPanel(); root.Children.Add(new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Add(panel, "کد قطعه *", _code); Add(panel, "نام قطعه *", _name); Add(panel, "واحد", _unit);
        Add(panel, "موجودی اولیه", _stock); Add(panel, "حداقل موجودی", _min); Add(panel, "قیمت واحد", _price); Add(panel, "محل نگهداری", _location);
        panel.Children.Add(new TextBlock { Text = "توجه: موجودی پس از ثبت، از طریق گردش ورود و مصرف قابل اصلاح است.", Margin = new Thickness(2, 12, 2, 4), Foreground = Brushes.SlateGray, TextWrapping = TextWrapping.Wrap });
        Content = root;
        if (id.HasValue) Load(id.Value);
        else _stock.IsEnabled = true;
    }

    private void Load(long id)
    {
        using var c = Database.Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT Code,Name,Unit,Stock,MinStock,UnitPrice,Location FROM SpareParts WHERE Id=$id"; cmd.Parameters.AddWithValue("$id", id);
        using var r = cmd.ExecuteReader(); if (!r.Read()) return;
        _code.Text = r[0]?.ToString() ?? ""; _name.Text = r[1]?.ToString() ?? ""; _unit.Text = r[2]?.ToString() ?? "";
        _stock.Text = Convert.ToString(r[3], CultureInfo.InvariantCulture); _stock.IsEnabled = false;
        _min.Text = Convert.ToString(r[4], CultureInfo.InvariantCulture); _price.Text = Convert.ToString(r[5], CultureInfo.InvariantCulture); _location.Text = r[6]?.ToString() ?? "";
    }

    private static TextBox Field(string value = "") => new() { Text = value, Padding = new Thickness(8), Height = 34, VerticalContentAlignment = VerticalAlignment.Center };
    private static void Add(Panel p, string label, Control control)
    {
        p.Children.Add(new TextBlock { Text = label, Margin = new Thickness(2, 9, 2, 3), FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(45, 62, 82)) });
        p.Children.Add(control);
    }
}

public sealed class PartMovementDialog : Window
{
    private readonly ComboBox _part = new() { MinHeight = 34, Padding = new Thickness(6) };
    private readonly ComboBox _type = new() { MinHeight = 34, Padding = new Thickness(6), ItemsSource = new[] { "ورود", "مصرف" }, SelectedIndex = 0 };
    private readonly ComboBox _workOrder = new() { MinHeight = 34, Padding = new Thickness(6) };
    private readonly TextBox _quantity = new() { Text = "1", MinHeight = 34, Padding = new Thickness(8) };
    private readonly TextBox _note = new() { MinHeight = 75, Padding = new Thickness(8), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
    public long PartId => ParseId(_part.SelectedItem?.ToString());
    public long? WorkOrderId { get { var id = ParseId(_workOrder.SelectedItem?.ToString()); return id > 0 ? id : null; } }
    public string MovementType => _type.SelectedItem?.ToString() ?? "ورود";
    public string Quantity => _quantity.Text.Trim();
    public string Note => _note.Text.Trim();

    public PartMovementDialog()
    {
        Title = "ثبت گردش انبار"; Width = 540; Height = 510; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft; Background = Brushes.White; ResizeMode = ResizeMode.NoResize;
        using (var c = Database.Open())
        {
            using var parts = c.CreateCommand(); parts.CommandText = "SELECT Id || ' - ' || Code || ' - ' || Name FROM SpareParts ORDER BY Name";
            var items = new List<string>(); using var r = parts.ExecuteReader(); while (r.Read()) items.Add(r.GetString(0)); _part.ItemsSource = items; if (items.Count > 0) _part.SelectedIndex = 0;
            using var orders = c.CreateCommand(); orders.CommandText = "SELECT Id || ' - ' || Number || ' - ' || COALESCE(Description,'') FROM WorkOrders WHERE Status<>'لغوشده' ORDER BY Id DESC";
            var orderItems = new List<string> { "بدون دستورکار" }; using var wr = orders.ExecuteReader(); while (wr.Read()) orderItems.Add(wr.GetString(0)); _workOrder.ItemsSource = orderItems; _workOrder.SelectedIndex = 0;
        }
        _type.SelectionChanged += (_, _) => { _workOrder.IsEnabled = MovementType == "مصرف"; };
        var root = new DockPanel { Margin = new Thickness(20) }; var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var save = new Button { Content = "ثبت گردش", Width = 110, Margin = new Thickness(4), IsDefault = true }; save.Click += (_, _) => DialogResult = true;
        buttons.Children.Add(save); buttons.Children.Add(new Button { Content = "انصراف", Width = 100, Margin = new Thickness(4), IsCancel = true }); DockPanel.SetDock(buttons, Dock.Bottom); root.Children.Add(buttons);
        var panel = new StackPanel(); root.Children.Add(new ScrollViewer { Content = panel });
        Add(panel, "قطعه یدکی *", _part); Add(panel, "نوع گردش", _type); Add(panel, "دستورکار مرتبط (برای مصرف الزامی)", _workOrder); Add(panel, "مقدار *", _quantity); Add(panel, "توضیحات", _note);
        Content = root; _workOrder.IsEnabled = false;
    }
    private static void Add(Panel p, string label, Control control) { p.Children.Add(new TextBlock { Text = label, Margin = new Thickness(2, 9, 2, 3), FontWeight = FontWeights.SemiBold }); p.Children.Add(control); }
    private static long ParseId(string? value) { var first = (value ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(); return long.TryParse(first, out var id) ? id : 0; }
}
