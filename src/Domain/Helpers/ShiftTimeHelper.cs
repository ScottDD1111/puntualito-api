namespace CleanArchitecture.Domain.Helpers;

public static class ShiftTimeHelper
{
    /// <summary>
    /// True if the shift crosses midnight (e.g., 21:00 → 06:00).
    /// </summary>
    public static bool CrossesMidnight(TimeOnly start, TimeOnly end)
        => end < start;

    /// <summary>
    /// Checks if a time falls within a shift's range,
    /// correctly handling midnight-crossing shifts.
    /// </summary>
    public static bool IsTimeWithinShift(TimeOnly time, TimeOnly shiftStart, TimeOnly shiftEnd)
    {
        if (!CrossesMidnight(shiftStart, shiftEnd))
            return time >= shiftStart && time <= shiftEnd;

        // Midnight crossing: valid if AFTER start OR BEFORE end
        return time >= shiftStart || time <= shiftEnd;
    }

    /// <summary>
    /// Same as IsTimeWithinShift but with tolerance in minutes on each side.
    /// Used for attendance marking validation.
    /// </summary>
    public static bool IsTimeWithinShiftWithTolerance(
        TimeOnly time, TimeOnly shiftStart, TimeOnly shiftEnd, int toleranceMinutes)
    {
        var expandedStart = shiftStart.AddMinutes(-toleranceMinutes);
        var expandedEnd = shiftEnd.AddMinutes(toleranceMinutes);

        if (!CrossesMidnight(shiftStart, shiftEnd))
            return time >= expandedStart && time <= expandedEnd;

        // With midnight crossing, expand both sides
        return time >= expandedStart || time <= expandedEnd;
    }

    /// <summary>
    /// Calculates minutes between two TimeOnly values,
    /// handling midnight crossing (adds 24h when result would be negative).
    /// </summary>
    public static int CalculateMinutesBetween(TimeOnly start, TimeOnly end)
    {
        var diff = end.ToTimeSpan() - start.ToTimeSpan();
        if (diff.TotalMinutes < 0)
            diff = diff.Add(TimeSpan.FromHours(24));
        return (int)diff.TotalMinutes;
    }

    /// <summary>
    /// Determines the correct WorkDate for a timestamp given a shift.
    /// For night shifts, a post-midnight timestamp (e.g., 02:00 AM)
    /// is attributed to the PREVIOUS day (when the shift started).
    /// </summary>
    public static DateOnly DetermineWorkDate(DateTime timestamp, TimeOnly shiftStart, TimeOnly shiftEnd)
    {
        var date = DateOnly.FromDateTime(timestamp);
        var time = TimeOnly.FromDateTime(timestamp);

        if (!CrossesMidnight(shiftStart, shiftEnd))
            return date;

        // If the shift crosses midnight and the timestamp is in the "after midnight" portion
        // (between 00:00 and shiftEnd + 2h margin), WorkDate is the previous day
        if (time <= shiftEnd.AddMinutes(120))
            return date.AddDays(-1);

        return date;
    }

    /// <summary>
    /// Returns the DateTime range for querying attendances of a WorkDate,
    /// expanding to the next day if the shift crosses midnight.
    /// </summary>
    public static (DateTime start, DateTime end) GetAttendanceQueryRange(
        DateOnly workDate, bool crossesMidnight)
    {
        var dayStart = workDate.ToDateTime(TimeOnly.MinValue);

        if (!crossesMidnight)
            return (dayStart, workDate.ToDateTime(TimeOnly.MaxValue));

        // Extend to noon of the next day to capture post-midnight checkouts
        var nextDayNoon = workDate.AddDays(1).ToDateTime(new TimeOnly(12, 0));
        return (dayStart, nextDayNoon);
    }
}
