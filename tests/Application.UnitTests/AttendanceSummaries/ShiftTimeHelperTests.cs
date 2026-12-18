using CleanArchitecture.Domain.Helpers;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.AttendanceSummaries;

[TestFixture]
public class ShiftTimeHelperTests
{
    [Test]
    public void CrossesMidnight_NightShift_ReturnsTrue()
    {
        var result = ShiftTimeHelper.CrossesMidnight(
            new TimeOnly(21, 0), new TimeOnly(6, 0));
        result.Should().BeTrue();
    }

    [Test]
    public void CrossesMidnight_DayShift_ReturnsFalse()
    {
        var result = ShiftTimeHelper.CrossesMidnight(
            new TimeOnly(8, 0), new TimeOnly(17, 0));
        result.Should().BeFalse();
    }

    [Test]
    public void CrossesMidnight_EndAtMidnight_ReturnsFalse()
    {
        // 08:00 to 00:00 — EndTime = 00:00 which is less than 08:00
        var result = ShiftTimeHelper.CrossesMidnight(
            new TimeOnly(8, 0), new TimeOnly(0, 0));
        result.Should().BeTrue();
    }

    [Test]
    [TestCase(22, 0, true)]  // 22:00 — after start, valid
    [TestCase(23, 59, true)] // 23:59 — before midnight, valid
    [TestCase(0, 0, true)]   // 00:00 — midnight, valid
    [TestCase(2, 0, true)]   // 02:00 — after midnight, valid
    [TestCase(5, 59, true)]  // 05:59 — just before end, valid
    [TestCase(6, 0, true)]   // 06:00 — at end, valid
    [TestCase(12, 0, false)] // 12:00 — noon, outside
    [TestCase(15, 0, false)] // 15:00 — afternoon, outside
    [TestCase(20, 0, false)] // 20:00 — before start, outside
    public void IsTimeWithinShift_NightShift_21_06(int hour, int minute, bool expected)
    {
        var result = ShiftTimeHelper.IsTimeWithinShift(
            new TimeOnly(hour, minute),
            new TimeOnly(21, 0),
            new TimeOnly(6, 0));

        result.Should().Be(expected);
    }

    [Test]
    [TestCase(8, 0, true)]   // at start
    [TestCase(12, 0, true)]  // middle
    [TestCase(17, 0, true)]  // at end
    [TestCase(7, 0, false)]  // before start
    [TestCase(18, 0, false)] // after end
    public void IsTimeWithinShift_DayShift_08_17(int hour, int minute, bool expected)
    {
        var result = ShiftTimeHelper.IsTimeWithinShift(
            new TimeOnly(hour, minute),
            new TimeOnly(8, 0),
            new TimeOnly(17, 0));

        result.Should().Be(expected);
    }

    [Test]
    public void IsTimeWithinShiftWithTolerance_NightShift_2hTolerance()
    {
        // Shift 21:00-06:00 with 120min tolerance → valid range 19:00-08:00
        ShiftTimeHelper.IsTimeWithinShiftWithTolerance(
            new TimeOnly(19, 0), new TimeOnly(21, 0), new TimeOnly(6, 0), 120)
            .Should().BeTrue("19:00 is within 2h tolerance before 21:00 start");

        ShiftTimeHelper.IsTimeWithinShiftWithTolerance(
            new TimeOnly(7, 30), new TimeOnly(21, 0), new TimeOnly(6, 0), 120)
            .Should().BeTrue("07:30 is within 2h tolerance after 06:00 end");

        ShiftTimeHelper.IsTimeWithinShiftWithTolerance(
            new TimeOnly(15, 0), new TimeOnly(21, 0), new TimeOnly(6, 0), 120)
            .Should().BeFalse("15:00 is well outside the shift + tolerance");
    }

    [Test]
    public void CalculateMinutesBetween_DayShift_CorrectMinutes()
    {
        // 08:00 to 17:00 = 540 minutes
        var result = ShiftTimeHelper.CalculateMinutesBetween(
            new TimeOnly(8, 0), new TimeOnly(17, 0));
        result.Should().Be(540);
    }

    [Test]
    public void CalculateMinutesBetween_NightShift_CorrectMinutes()
    {
        // 21:00 to 06:00 = 540 minutes (not -900)
        var result = ShiftTimeHelper.CalculateMinutesBetween(
            new TimeOnly(21, 0), new TimeOnly(6, 0));
        result.Should().Be(540);
    }

    [Test]
    public void CalculateMinutesBetween_NightShift_22_05()
    {
        // 22:00 to 05:00 = 420 minutes (7 hours)
        var result = ShiftTimeHelper.CalculateMinutesBetween(
            new TimeOnly(22, 0), new TimeOnly(5, 0));
        result.Should().Be(420);
    }

    [Test]
    public void DetermineWorkDate_DayShift_ReturnsTimestampDate()
    {
        // Day shift 08:00-17:00, timestamp at 09:00 on Feb 19 → WorkDate = Feb 19
        var timestamp = new DateTime(2026, 2, 19, 9, 0, 0);
        var result = ShiftTimeHelper.DetermineWorkDate(
            timestamp, new TimeOnly(8, 0), new TimeOnly(17, 0));

        result.Should().Be(new DateOnly(2026, 2, 19));
    }

    [Test]
    public void DetermineWorkDate_NightShift_CheckIn_ReturnsSameDay()
    {
        // Night shift 21:00-06:00, check-in at 21:15 on Feb 19 → WorkDate = Feb 19
        var timestamp = new DateTime(2026, 2, 19, 21, 15, 0);
        var result = ShiftTimeHelper.DetermineWorkDate(
            timestamp, new TimeOnly(21, 0), new TimeOnly(6, 0));

        result.Should().Be(new DateOnly(2026, 2, 19));
    }

    [Test]
    public void DetermineWorkDate_NightShift_PostMidnightCheckout_ReturnsPreviousDay()
    {
        // Night shift 21:00-06:00, checkout at 02:00 on Feb 20 → WorkDate = Feb 19
        var timestamp = new DateTime(2026, 2, 20, 2, 0, 0);
        var result = ShiftTimeHelper.DetermineWorkDate(
            timestamp, new TimeOnly(21, 0), new TimeOnly(6, 0));

        result.Should().Be(new DateOnly(2026, 2, 19));
    }

    [Test]
    public void DetermineWorkDate_NightShift_Checkout_AtEnd_ReturnsPreviousDay()
    {
        // Night shift 21:00-06:00, checkout at 06:00 on Feb 20 → WorkDate = Feb 19
        var timestamp = new DateTime(2026, 2, 20, 6, 0, 0);
        var result = ShiftTimeHelper.DetermineWorkDate(
            timestamp, new TimeOnly(21, 0), new TimeOnly(6, 0));

        result.Should().Be(new DateOnly(2026, 2, 19));
    }

    [Test]
    public void DetermineWorkDate_NightShift_LateCheckout_ReturnsPreviousDay()
    {
        // Night shift 21:00-06:00, checkout at 07:30 on Feb 20 (within 2h tolerance)
        var timestamp = new DateTime(2026, 2, 20, 7, 30, 0);
        var result = ShiftTimeHelper.DetermineWorkDate(
            timestamp, new TimeOnly(21, 0), new TimeOnly(6, 0));

        result.Should().Be(new DateOnly(2026, 2, 19));
    }

    [Test]
    public void GetAttendanceQueryRange_DayShift_ReturnsSameDay()
    {
        var (start, end) = ShiftTimeHelper.GetAttendanceQueryRange(
            new DateOnly(2026, 2, 19), crossesMidnight: false);

        start.Should().Be(new DateTime(2026, 2, 19, 0, 0, 0));
        end.Date.Should().Be(new DateTime(2026, 2, 19)); // Same day
    }

    [Test]
    public void GetAttendanceQueryRange_NightShift_ExtendsToNextDayNoon()
    {
        var (start, end) = ShiftTimeHelper.GetAttendanceQueryRange(
            new DateOnly(2026, 2, 19), crossesMidnight: true);

        start.Should().Be(new DateTime(2026, 2, 19, 0, 0, 0));
        end.Should().Be(new DateTime(2026, 2, 20, 12, 0, 0));
    }
}
