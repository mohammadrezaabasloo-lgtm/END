using System.Globalization;
namespace WallcretePM.Services;
public static class JalaliDate
{
    private static readonly PersianCalendar Pc = new();
    public static string Today => Format(DateTime.Today);
    public static string Format(DateTime? date) => date is null ? "" : $"{Pc.GetYear(date.Value):0000}/{Pc.GetMonth(date.Value):00}/{Pc.GetDayOfMonth(date.Value):00}";
    public static string ToIso(int year,int month,int day)
    {
        var dt=Pc.ToDateTime(year,month,day,0,0,0,0);
        return dt.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    }
    public static string ToIso(string? text)
    {
        if(string.IsNullOrWhiteSpace(text)) return "";
        text=text.Trim();
        var normalized=new System.Text.StringBuilder(text.Length);
        foreach(char ch in text) normalized.Append(ch switch { >= '\u06F0' and <= '\u06F9' => (char)('0'+ch-'\u06F0'), >= '\u0660' and <= '\u0669' => (char)('0'+ch-'\u0660'), _=>ch });
        text=normalized.ToString();
        if(DateTime.TryParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var iso)) return iso.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        var p=text.Replace('-', '/').Split('/');
        if(p.Length!=3 || !int.TryParse(p[0],out var y) || !int.TryParse(p[1],out var m) || !int.TryParse(p[2],out var d)) throw new FormatException("تاریخ را به صورت شمسی ۱۴۰۵/۰۹/۱۱ وارد کنید.");
        return ToIso(y,m,d);
    }
    public static string FromIso(string? value)
    {
        if(string.IsNullOrWhiteSpace(value)) return "";
        if(!DateTime.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var dt)) return value;
        return Format(dt);
    }
    public static (int Year,int Month,int Day) TodayParts => (Pc.GetYear(DateTime.Today),Pc.GetMonth(DateTime.Today),Pc.GetDayOfMonth(DateTime.Today));
    public static int DaysInMonth(int year,int month)=>Pc.GetDaysInMonth(year,month);
    public static int FirstDayOfWeek(int year,int month)=>((int)Pc.ToDateTime(year,month,1,0,0,0,0).DayOfWeek+1)%7;
}
