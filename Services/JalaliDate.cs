using System.Globalization;
namespace WallcretePM.Services;
public static class JalaliDate
{
    private static readonly PersianCalendar Pc = new();
    public static string Today => Format(DateTime.Today);
    public static string Format(DateTime? date) => date is null ? "" : $"{Pc.GetYear(date.Value):0000}/{Pc.GetMonth(date.Value):00}/{Pc.GetDayOfMonth(date.Value):00}";
    public static string ToIso(int year,int month,int day) => Pc.ToDateTime(year,month,day,0,0,0,0).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    public static string ToIso(string text)
    {
        if(string.IsNullOrWhiteSpace(text)) return "";
        if(DateTime.TryParseExact(text.Trim(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var iso)) return iso.ToString("yyyy-MM-dd");
        var p=text.Trim().Replace('-', '/').Split('/');
        if(p.Length==3 && int.TryParse(p[0],out int y) && int.TryParse(p[1],out int m) && int.TryParse(p[2],out int d)) return ToIso(y,m,d);
        return text.Trim();
    }
    public static string FromIso(string? text)
    {
        if(DateTime.TryParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var d)) return Format(d);
        return text??"";
    }
    public static (int Year,int Month,int Day) TodayParts => (Pc.GetYear(DateTime.Today),Pc.GetMonth(DateTime.Today),Pc.GetDayOfMonth(DateTime.Today));
    public static int DaysInMonth(int year,int month)=>Pc.GetDaysInMonth(year,month);
    public static int FirstDayOfWeek(int year,int month)=>((int)Pc.ToDateTime(year,month,1,0,0,0,0).DayOfWeek+1)%7;
}
