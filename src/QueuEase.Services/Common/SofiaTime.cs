namespace QueuEase.Services.Common;

// The database stores every time in UTC. People, and the daily ticket numbering, live in Sofia time.
public static class SofiaTime
{
    // .NET understands the IANA id "Europe/Sofia" on both Windows and Linux.
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Sofia");

    // Summer/winter time (UTC+3 / UTC+2) is handled by TimeZoneInfo.
    public static DateTime ToLocal(DateTime utc)
    {
        return TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);
    }

    // The Sofia calendar day of a UTC moment. 31 Dec 23:30 UTC is already 1 Jan in Sofia,
    // so numbering must use this, never utc.Date.
    public static DateOnly DateOf(DateTime utc)
    {
        return DateOnly.FromDateTime(ToLocal(utc));
    }

    // A Sofia calendar day as a UTC range [start, end), for "today" queries on UTC columns.
    // In winter the Sofia day 10 Dec is 9 Dec 22:00 UTC – 10 Dec 22:00 UTC.
    public static (DateTime StartUtc, DateTime EndUtc) DayInUtc(DateOnly date)
    {
        var start = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), Zone);
        var end = TimeZoneInfo.ConvertTimeToUtc(date.AddDays(1).ToDateTime(TimeOnly.MinValue), Zone);
        return (start, end);
    }
}
