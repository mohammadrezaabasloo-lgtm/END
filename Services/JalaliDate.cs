using System.Globalization;
namespace WallcretePM.Services;
public static class JalaliDate
{
    private static readonly PersianCalendar Pc = new();
    public static string Today => Format(DateTime.Today);
    public static string Format(DateTime? date) => date is null ? "" : $"{Pc.GetYear(date.Value):0000}/{Pc.GetMonth(date.Value):00}/{Pc.GetDayOfMonth(date.Value):00}";
}
