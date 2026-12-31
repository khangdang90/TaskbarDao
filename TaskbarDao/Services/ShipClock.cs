namespace TaskbarDao.Services;

/// <summary>
/// Giờ tàu = UTC + độ lệch. Ghi "UTC+7", không ghi ZD (zone description)
/// vì ZD ngược dấu: UTC+7 tương ứng ZD -7.
/// </summary>
public static class ShipClock
{
    public const int MinOffset = -12 * 60, MaxOffset = 14 * 60, Step = 30; // phút

    public static int Clamp(int minutes) => Math.Clamp(minutes, MinOffset, MaxOffset);

    public static DateTime ShipTime(DateTime utc, int offsetMinutes) => utc.AddMinutes(Clamp(offsetMinutes));

    public static string OffsetLabel(int minutes)
    {
        minutes = Clamp(minutes);
        int abs = Math.Abs(minutes);
        return $"UTC{(minutes < 0 ? '-' : '+')}{abs / 60}" + (abs % 60 == 0 ? "" : $":{abs % 60:00}");
    }
}
