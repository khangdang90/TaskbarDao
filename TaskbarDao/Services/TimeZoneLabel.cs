namespace TaskbarDao.Services;

public static class TimeZoneLabel
{
    /// <summary>Độ lệch so với UTC, ví dụ "UTC+7", "UTC-3:30".</summary>
    public static string Format(TimeSpan offset)
    {
        int abs = (int)Math.Abs(offset.TotalMinutes);
        return $"UTC{(offset < TimeSpan.Zero ? '-' : '+')}{abs / 60}" + (abs % 60 == 0 ? "" : $":{abs % 60:00}");
    }
}
