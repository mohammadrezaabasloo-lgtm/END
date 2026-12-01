using System.Globalization;
namespace PMPaydar;

public static class PersianDate
{
    private static readonly PersianCalendar Calendar = new();
    public static string Today() => ToPersian(DateTime.Today);
    public static string ToPersian(DateTime date) => $"{Calendar.GetYear(date):0000}/{Calendar.GetMonth(date):00}/{Calendar.GetDayOfMonth(date):00}";
    public static string FromIso(string iso) => DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? ToPersian(d) : iso;
    public static bool TryParse(string value, out DateTime date)
    {
        date = default;
        var normalized = new string(value.Trim().Select(ch =>
        {
            if (ch >= '۰' && ch <= '۹') return (char)('0' + ch - '۰');
            if (ch >= '٠' && ch <= '٩') return (char)('0' + ch - '٠');
            return ch;
        }).ToArray());
        var p = normalized.Replace('-', '/').Split('/');
        if (p.Length != 3 || !int.TryParse(p[0], out var y) || !int.TryParse(p[1], out var m) || !int.TryParse(p[2], out var d)) return false;
        try { date = Calendar.ToDateTime(y, m, d, 0, 0, 0, 0); return true; } catch { return false; }
    }
    public static string ToIso(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
