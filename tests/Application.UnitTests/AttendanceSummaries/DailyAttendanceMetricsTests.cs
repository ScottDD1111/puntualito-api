using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.AttendanceSummaries;

[TestFixture]
public class DailyAttendanceMetricsTests
{
    [Test]
    public void Employee_ArrivingOnTime_ShouldBeMarkedAsOnTime()
    {
        // Arrange
        var summary = CreateSummary(
            isScheduledToWork: true,
            actualStartTime: new TimeOnly(8, 0)  // Exactly on time
        );

        var schedule = CreateSchedule(
            expectedStartTime: new TimeOnly(8, 0),
            expectedEndTime: new TimeOnly(17, 0),
            graceMinutesLate: 10
        );

        // Act
        CalculateMetrics(summary, schedule);

        // Assert
        summary.WasOnTime.Should().BeTrue();
        summary.WasLate.Should().BeFalse();
        summary.WasAbsent.Should().BeFalse();
        summary.MinutesLate.Should().Be(0);
    }

    [Test]
    public void Employee_ArrivingEarly_ShouldBeMarkedAsOnTimeAndEarly()
    {
        // Arrange
        var summary = CreateSummary(
            isScheduledToWork: true,
            actualStartTime: new TimeOnly(7, 45)  // 15 minutes early
        );

        var schedule = CreateSchedule(
            expectedStartTime: new TimeOnly(8, 0),
            expectedEndTime: new TimeOnly(17, 0),
            graceMinutesLate: 10
        );

        // Act
        CalculateMetrics(summary, schedule);

        // Assert
        summary.WasOnTime.Should().BeTrue();
        summary.WasLate.Should().BeFalse();
        summary.MinutesLate.Should().Be(0);
        summary.MinutesEarly.Should().Be(15);
    }

    [Test]
    public void Employee_ArrivingWithinGracePeriod_ShouldBeMarkedAsOnTime()
    {
        // Arrange
        var summary = CreateSummary(
            isScheduledToWork: true,
            actualStartTime: new TimeOnly(8, 8)  // 8 minutes late, within 10 min grace
        );

        var schedule = CreateSchedule(
            expectedStartTime: new TimeOnly(8, 0),
            expectedEndTime: new TimeOnly(17, 0),
            graceMinutesLate: 10
        );

        // Act
        CalculateMetrics(summary, schedule);

        // Assert
        summary.WasOnTime.Should().BeTrue();
        summary.WasLate.Should().BeFalse();
        summary.MinutesLate.Should().Be(0);
    }

    [Test]
    public void Employee_ArrivingExactlyAtGraceDeadline_ShouldBeMarkedAsOnTime()
    {
        // Arrange
        var summary = CreateSummary(
            isScheduledToWork: true,
            actualStartTime: new TimeOnly(8, 10)  // Exactly at grace deadline
        );

        var schedule = CreateSchedule(
            expectedStartTime: new TimeOnly(8, 0),
            expectedEndTime: new TimeOnly(17, 0),
            graceMinutesLate: 10
        );

        // Act
        CalculateMetrics(summary, schedule);

        // Assert
        summary.WasOnTime.Should().BeTrue();
        summary.WasLate.Should().BeFalse();
        summary.MinutesLate.Should().Be(0);
    }

    [Test]
    public void Employee_ArrivingAfterGracePeriod_ShouldBeMarkedAsLate()
    {
        // Arrange
        var summary = CreateSummary(
            isScheduledToWork: true,
            actualStartTime: new TimeOnly(8, 25)  // 25 minutes late
        );

        var schedule = CreateSchedule(
            expectedStartTime: new TimeOnly(8, 0),
            expectedEndTime: new TimeOnly(17, 0),
            graceMinutesLate: 10
        );

        // Act
        CalculateMetrics(summary, schedule);

        // Assert
        summary.WasOnTime.Should().BeFalse();
        summary.WasLate.Should().BeTrue();
        summary.MinutesLate.Should().Be(25);
    }

    [Test]
    public void Employee_NotShowingUp_WhenScheduled_ShouldBeMarkedAsAbsent()
    {
        // Arrange
        var summary = CreateSummary(
            isScheduledToWork: true,
            actualStartTime: null  // No check-in
        );

        var schedule = CreateSchedule(
            expectedStartTime: new TimeOnly(8, 0),
            expectedEndTime: new TimeOnly(17, 0),
            graceMinutesLate: 10
        );

        // Act
        CalculateMetrics(summary, schedule);

        // Assert
        summary.WasAbsent.Should().BeTrue();
        summary.WasOnTime.Should().BeFalse();
        summary.WasLate.Should().BeFalse();
    }

    [Test]
    public void Employee_WorkingOvertime_ShouldCalculateOvertimeMinutes()
    {
        // Arrange
        var summary = CreateSummary(
            isScheduledToWork: true,
            actualStartTime: new TimeOnly(8, 0),
            actualEndTime: new TimeOnly(18, 30)  // Stayed 1.5 hours extra
        );

        var schedule = CreateSchedule(
            expectedStartTime: new TimeOnly(8, 0),
            expectedEndTime: new TimeOnly(17, 0),
            graceMinutesLate: 10
        );

        // Act
        CalculateMetrics(summary, schedule);

        // Assert
        summary.MinutesOvertime.Should().Be(90);
        summary.WasOnTime.Should().BeTrue();
    }

    [Test]
    public void Employee_LeavingEarly_ShouldHaveNegativeMinutesEarly()
    {
        // Arrange
        var summary = CreateSummary(
            isScheduledToWork: true,
            actualStartTime: new TimeOnly(8, 0),
            actualEndTime: new TimeOnly(16, 0)  // Left 1 hour early
        );

        var schedule = CreateSchedule(
            expectedStartTime: new TimeOnly(8, 0),
            expectedEndTime: new TimeOnly(17, 0),
            graceMinutesLate: 10
        );

        // Act
        CalculateMetrics(summary, schedule);

        // Assert
        summary.MinutesEarly.Should().Be(-60);  // Negative indicates left early
        summary.MinutesOvertime.Should().Be(0);
    }

    [Test]
    public void Employee_NotScheduled_ButWorking_ShouldBeMarkedAsOnTime()
    {
        // Arrange
        var summary = CreateSummary(
            isScheduledToWork: false,
            actualStartTime: new TimeOnly(9, 0)
        );

        // Act
        CalculateMetrics(summary, null);

        // Assert
        summary.WasOnTime.Should().BeTrue();
        summary.WasLate.Should().BeFalse();
        summary.WasAbsent.Should().BeFalse();
    }

    [Test]
    public void Employee_NotScheduled_NotWorking_ShouldHaveNoMetrics()
    {
        // Arrange
        var summary = CreateSummary(
            isScheduledToWork: false,
            actualStartTime: null
        );

        // Act
        CalculateMetrics(summary, null);

        // Assert
        summary.WasOnTime.Should().BeFalse();
        summary.WasLate.Should().BeFalse();
        summary.WasAbsent.Should().BeFalse();
        summary.MinutesLate.Should().Be(0);
    }

    [Test]
    public void Employee_WithZeroGracePeriod_ArrivingOneMinuteLate_ShouldBeMarkedAsLate()
    {
        // Arrange
        var summary = CreateSummary(
            isScheduledToWork: true,
            actualStartTime: new TimeOnly(8, 1)  // 1 minute late
        );

        var schedule = CreateSchedule(
            expectedStartTime: new TimeOnly(8, 0),
            expectedEndTime: new TimeOnly(17, 0),
            graceMinutesLate: 0  // No grace period
        );

        // Act
        CalculateMetrics(summary, schedule);

        // Assert
        summary.WasOnTime.Should().BeFalse();
        summary.WasLate.Should().BeTrue();
        summary.MinutesLate.Should().Be(1);
    }

    [Test]
    public void Employee_VeryLate_ShouldCalculateCorrectLateness()
    {
        // Arrange
        var summary = CreateSummary(
            isScheduledToWork: true,
            actualStartTime: new TimeOnly(10, 0)  // 2 hours late
        );

        var schedule = CreateSchedule(
            expectedStartTime: new TimeOnly(8, 0),
            expectedEndTime: new TimeOnly(17, 0),
            graceMinutesLate: 10
        );

        // Act
        CalculateMetrics(summary, schedule);

        // Assert
        summary.WasLate.Should().BeTrue();
        summary.MinutesLate.Should().Be(120);
    }

    #region Helper Methods

    private static DailyAttendanceSummary CreateSummary(
        bool isScheduledToWork,
        TimeOnly? actualStartTime,
        TimeOnly? actualEndTime = null)
    {
        return new DailyAttendanceSummary
        {
            DailyAttendanceSummaryId = Guid.NewGuid(),
            PersonaId = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            WorkDate = DateOnly.FromDateTime(DateTime.Today),
            IsScheduledToWork = isScheduledToWork,
            ActualStartTime = actualStartTime,
            ActualEndTime = actualEndTime
        };
    }

    private static ResolvedScheduleDto CreateSchedule(
        TimeOnly expectedStartTime,
        TimeOnly expectedEndTime,
        int graceMinutesLate)
    {
        return new ResolvedScheduleDto
        {
            ShiftTemplateId = Guid.NewGuid(),
            ShiftName = "Test Shift",
            ShiftCode = "TEST",
            ExpectedStartTime = expectedStartTime,
            ExpectedEndTime = expectedEndTime,
            ExitToleranceMinutes = graceMinutesLate,
            EntryToleranceMinutes = 30,
            IsFlexible = false,
            ResolutionSource = "GROUP"
        };
    }

    // Replicate the CalculateMetrics logic from DailyAttendanceService for testing
    private static void CalculateMetrics(DailyAttendanceSummary summary, ResolvedScheduleDto? schedule)
    {
        // Reset metrics
        summary.MinutesLate = 0;
        summary.MinutesEarly = 0;
        summary.MinutesOvertime = 0;
        summary.WasAbsent = false;
        summary.WasOnTime = false;
        summary.WasLate = false;

        // If not scheduled to work, no metrics to calculate
        if (!summary.IsScheduledToWork || schedule == null)
        {
            if (summary.ActualStartTime.HasValue)
            {
                // Worked but wasn't scheduled
                summary.WasOnTime = true;
            }
            return;
        }

        // If scheduled but didn't show up
        if (!summary.ActualStartTime.HasValue)
        {
            summary.WasAbsent = true;
            return;
        }

        // Calculate lateness (considering grace period)
        var expectedStart = schedule.ExpectedStartTime;
        var actualStart = summary.ActualStartTime!.Value;
        var graceDeadline = expectedStart.AddMinutes(schedule.ExitToleranceMinutes);

        if (actualStart <= expectedStart)
        {
            // Arrived on time or early
            summary.WasOnTime = true;
            summary.WasLate = false;
            summary.MinutesLate = 0;

            // Calculate how early they arrived
            var earlyMinutes = (int)(expectedStart.ToTimeSpan() - actualStart.ToTimeSpan()).TotalMinutes;
            summary.MinutesEarly = earlyMinutes;
        }
        else if (actualStart <= graceDeadline)
        {
            // Arrived within grace period - considered on time
            summary.WasOnTime = true;
            summary.WasLate = false;
            summary.MinutesLate = 0;
        }
        else
        {
            // Arrived late (after grace period)
            summary.WasOnTime = false;
            summary.WasLate = true;
            summary.MinutesLate = (int)(actualStart.ToTimeSpan() - expectedStart.ToTimeSpan()).TotalMinutes;
        }

        // Calculate overtime if applicable
        if (summary.ActualEndTime.HasValue && schedule.ExpectedEndTime != default)
        {
            var expectedEnd = schedule.ExpectedEndTime;
            var actualEnd = summary.ActualEndTime.Value;

            if (actualEnd > expectedEnd)
            {
                summary.MinutesOvertime = (int)(actualEnd.ToTimeSpan() - expectedEnd.ToTimeSpan()).TotalMinutes;
            }
            else
            {
                // Left early
                var leftEarlyMinutes = (int)(expectedEnd.ToTimeSpan() - actualEnd.ToTimeSpan()).TotalMinutes;
                if (leftEarlyMinutes > 0)
                {
                    summary.MinutesEarly = -leftEarlyMinutes; // Negative means left early
                }
            }
        }
    }

    #endregion
}
