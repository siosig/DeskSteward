namespace WindowsMetrics.Models.Clock;

/// <summary>Decides which month the calendar shows after the date changes.</summary>
public static class CalendarRollover
{
    /// <summary>A view left on the then-current month follows it; a month the user paged to stays.</summary>
    public static DateTime DisplayMonth(DateTime shownMonth, DateTime previousToday, DateTime today) =>
        shownMonth.Year == previousToday.Year && shownMonth.Month == previousToday.Month
            ? new DateTime(today.Year, today.Month, 1)
            : shownMonth;
}
