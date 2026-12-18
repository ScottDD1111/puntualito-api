using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Helpers;
using CleanArchitecture.Infrastructure.Services.Schedule;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using NUnit.Framework;
using System.Linq.Expressions;

namespace CleanArchitecture.Application.UnitTests.AttendanceSummaries;

[TestFixture]
public class ShiftTemplateSnapshotTests
{
    private Mock<IApplicationDbContext> _contextMock = null!;
    private Mock<IScheduleResolutionService> _scheduleServiceMock = null!;
    private Mock<IAppLogger> _loggerMock = null!;
    private DailyAttendanceService _service = null!;

    private Guid _tenantId;
    private Guid _personId;
    private Guid _shiftTemplateId;

    [SetUp]
    public void SetUp()
    {
        _contextMock = new Mock<IApplicationDbContext>();
        _scheduleServiceMock = new Mock<IScheduleResolutionService>();
        _loggerMock = new Mock<IAppLogger>();
        _tenantId = Guid.NewGuid();
        _personId = Guid.NewGuid();
        _shiftTemplateId = Guid.NewGuid();

        _service = new DailyAttendanceService(
            _contextMock.Object,
            _scheduleServiceMock.Object,
            _loggerMock.Object);

        // Todos los tests de este fixture pasan por RecalculateSummaryAsync, que lee el
        // tenant. Va en el SetUp para no repetirlo en cada test.
        SetupTenant();
    }

    [Test]
    public async Task RecalculateSummary_WithSchedule_ShouldPopulateAllSnapshotFields()
    {
        // Arrange
        var workDate = DateOnly.FromDateTime(DateTime.Today);
        SetupPersona();
        SetupEmptySummaries();
        SetupEmptyAttendances();
        SetupEmptyShiftTemplates();

        var schedule = new ResolvedScheduleDto
        {
            ShiftTemplateId = _shiftTemplateId,
            ShiftName = "Noche",
            ShiftCode = "NOCHE",
            ExpectedStartTime = new TimeOnly(21, 0),
            ExpectedEndTime = new TimeOnly(6, 0),
            ExitToleranceMinutes = 15,
            EntryToleranceMinutes = 30,
            BreakMinutes = 45,
            RateMultiplier = 1.5m,
            IsFlexible = true,
            MinHoursRequired = 8.0m,
            ResolutionSource = "GROUP",
            SourceAssignmentId = Guid.NewGuid()
        };

        _scheduleServiceMock
            .Setup(x => x.ResolveScheduleAsync(_personId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(schedule);

        // Act
        var summary = await _service.RecalculateSummaryAsync(_personId, workDate);

        // Assert
        summary.SnapshotExitToleranceMinutes.Should().Be(15);
        summary.SnapshotEntryToleranceMinutes.Should().Be(30);
        summary.SnapshotBreakMinutes.Should().Be(45);
        summary.SnapshotRateMultiplier.Should().Be(1.5m);
        summary.SnapshotIsFlexible.Should().BeTrue();
        summary.SnapshotMinHoursRequired.Should().Be(8.0m);
    }

    [Test]
    public async Task RecalculateSummary_WithoutSchedule_ShouldResetSnapshotToDefaults()
    {
        // Arrange
        var workDate = DateOnly.FromDateTime(DateTime.Today);
        SetupPersona();
        SetupEmptyAttendances();

        // Pre-existing summary with snapshot values from a previous calculation
        var existingSummary = new DailyAttendanceSummary
        {
            DailyAttendanceSummaryId = Guid.NewGuid(),
            PersonaId = _personId,
            TenantId = _tenantId,
            WorkDate = workDate,
            SnapshotExitToleranceMinutes = 15,
            SnapshotBreakMinutes = 45,
            SnapshotRateMultiplier = 1.5m,
            SnapshotIsFlexible = true
        };
        SetupSummaries(new List<DailyAttendanceSummary> { existingSummary });

        _scheduleServiceMock
            .Setup(x => x.ResolveScheduleAsync(_personId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ResolvedScheduleDto?)null);

        // Act
        var summary = await _service.RecalculateSummaryAsync(_personId, workDate);

        // Assert — all snapshots should be reset to defaults
        summary.SnapshotExitToleranceMinutes.Should().Be(0);
        summary.SnapshotEntryToleranceMinutes.Should().Be(0);
        summary.SnapshotBreakMinutes.Should().Be(0);
        summary.SnapshotRateMultiplier.Should().Be(1.0m);
        summary.SnapshotIsFlexible.Should().BeFalse();
        summary.SnapshotMinHoursRequired.Should().Be(0m);
    }

    [Test]
    public async Task RecalculateSummary_BreakMinutes_ShouldDeductFromSnapshotNotLiveQuery()
    {
        // Arrange: schedule says 60 min break, employee works 8:00-17:00 (540 gross min)
        var workDate = DateOnly.FromDateTime(DateTime.Today);
        SetupPersona();
        SetupEmptySummaries();

        var schedule = CreateSchedule(breakMinutes: 60, rateMultiplier: 1.0m);
        _scheduleServiceMock
            .Setup(x => x.ResolveScheduleAsync(_personId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(schedule);

        // Attendance: check-in 8:00, check-out 17:00
        var checkIn = CreateAttendance(workDate, new TimeOnly(8, 0), AttendanceType.CheckIn);
        var checkOut = CreateAttendance(workDate, new TimeOnly(17, 0), AttendanceType.CheckOut);
        SetupAttendances(new List<Attendance> { checkIn, checkOut });

        // No ShiftTemplate in DB — the service should NOT query it anymore
        SetupEmptyShiftTemplates();

        // Act
        var summary = await _service.RecalculateSummaryAsync(_personId, workDate);

        // Assert: 540 gross - 60 break = 480 net minutes
        summary.SnapshotBreakMinutes.Should().Be(60);
        summary.MinutesWorked.Should().Be(480);
    }

    [Test]
    public async Task RecalculateSummary_RateMultiplier_ShouldBeSnapshotted()
    {
        // Arrange: night shift with 1.5x multiplier
        var workDate = DateOnly.FromDateTime(DateTime.Today);
        SetupPersona();
        SetupEmptySummaries();
        SetupEmptyAttendances();
        SetupEmptyShiftTemplates();

        var schedule = CreateSchedule(breakMinutes: 0, rateMultiplier: 1.5m);
        _scheduleServiceMock
            .Setup(x => x.ResolveScheduleAsync(_personId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(schedule);

        // Act
        var summary = await _service.RecalculateSummaryAsync(_personId, workDate);

        // Assert: multiplier stored in snapshot, not dependent on live ShiftTemplate
        summary.SnapshotRateMultiplier.Should().Be(1.5m);
    }

    [Test]
    public async Task RecalculateSummary_ExistingSummary_ShouldUpdateSnapshots()
    {
        // Arrange: summary exists with old snapshot, schedule changed
        var workDate = DateOnly.FromDateTime(DateTime.Today);
        SetupPersona();
        SetupEmptyAttendances();
        SetupEmptyShiftTemplates();

        var existingSummary = new DailyAttendanceSummary
        {
            DailyAttendanceSummaryId = Guid.NewGuid(),
            PersonaId = _personId,
            TenantId = _tenantId,
            WorkDate = workDate,
            SnapshotExitToleranceMinutes = 10,
            SnapshotBreakMinutes = 30,
            SnapshotRateMultiplier = 1.0m
        };
        SetupSummaries(new List<DailyAttendanceSummary> { existingSummary });

        // New schedule with different values
        var schedule = CreateSchedule(
            graceMinutesLate: 20,
            breakMinutes: 60,
            rateMultiplier: 2.0m);
        _scheduleServiceMock
            .Setup(x => x.ResolveScheduleAsync(_personId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(schedule);

        // Act
        var summary = await _service.RecalculateSummaryAsync(_personId, workDate);

        // Assert: snapshots updated to new values
        summary.SnapshotExitToleranceMinutes.Should().Be(20);
        summary.SnapshotBreakMinutes.Should().Be(60);
        summary.SnapshotRateMultiplier.Should().Be(2.0m);
    }

    [Test]
    public async Task RecalculateSummary_ZeroBreakMinutes_ShouldNotDeductAnything()
    {
        // Arrange
        var workDate = DateOnly.FromDateTime(DateTime.Today);
        SetupPersona();
        SetupEmptySummaries();
        SetupEmptyShiftTemplates();

        var schedule = CreateSchedule(breakMinutes: 0, rateMultiplier: 1.0m);
        _scheduleServiceMock
            .Setup(x => x.ResolveScheduleAsync(_personId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(schedule);

        var checkIn = CreateAttendance(workDate, new TimeOnly(8, 0), AttendanceType.CheckIn);
        var checkOut = CreateAttendance(workDate, new TimeOnly(17, 0), AttendanceType.CheckOut);
        SetupAttendances(new List<Attendance> { checkIn, checkOut });

        // Act
        var summary = await _service.RecalculateSummaryAsync(_personId, workDate);

        // Assert: 540 gross - 0 break = 540 net
        summary.SnapshotBreakMinutes.Should().Be(0);
        summary.MinutesWorked.Should().Be(540);
    }

    [Test]
    public async Task RecalculateSummary_NightShift_ShouldSnapshotCrossesMidnight()
    {
        // Arrange: night shift 21:00-06:00
        var workDate = DateOnly.FromDateTime(DateTime.Today);
        SetupPersona();
        SetupEmptySummaries();
        SetupEmptyAttendances();
        SetupEmptyShiftTemplates();

        var schedule = new ResolvedScheduleDto
        {
            ShiftTemplateId = _shiftTemplateId,
            ShiftName = "Noche",
            ShiftCode = "NOCHE",
            ExpectedStartTime = new TimeOnly(21, 0),
            ExpectedEndTime = new TimeOnly(6, 0),
            ExitToleranceMinutes = 15,
            EntryToleranceMinutes = 30,
            BreakMinutes = 30,
            RateMultiplier = 1.5m,
            IsFlexible = false,
            MinHoursRequired = 8.0m,
            ResolutionSource = "GROUP",
            SourceAssignmentId = Guid.NewGuid()
        };

        // Verify CrossesMidnight computed property works
        schedule.CrossesMidnight.Should().BeTrue();

        _scheduleServiceMock
            .Setup(x => x.ResolveScheduleAsync(_personId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(schedule);

        // Act
        var summary = await _service.RecalculateSummaryAsync(_personId, workDate);

        // Assert: SnapshotCrossesMidnight should be true for night shifts
        summary.SnapshotCrossesMidnight.Should().BeTrue();
        summary.SnapshotRateMultiplier.Should().Be(1.5m);
        summary.SnapshotBreakMinutes.Should().Be(30);
    }

    [Test]
    public async Task RecalculateSummary_NightShift_MinutesWorked_ShouldBeCorrect()
    {
        // Arrange: night shift 21:00-06:00, check-in 21:00, check-out 06:00 next day
        var workDate = DateOnly.FromDateTime(DateTime.Today);
        SetupPersona();
        SetupEmptySummaries();
        SetupEmptyShiftTemplates();

        var schedule = CreateNightShiftSchedule(breakMinutes: 30);
        _scheduleServiceMock
            .Setup(x => x.ResolveScheduleAsync(_personId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(schedule);

        // Create attendances — check-in at 21:00 today, check-out at 06:00 tomorrow
        var today = workDate.ToDateTime(TimeOnly.MinValue);
        var checkIn = CreateAttendance(workDate, new TimeOnly(21, 0), AttendanceType.CheckIn);
        // For night shift, checkout is at 06:00 the next day — but stored as same-day TimeOnly in the query result
        // The query now extends to next day noon, so checkout will be found
        var nextDay = workDate.AddDays(1);
        var checkOut = CreateAttendance(nextDay, new TimeOnly(6, 0), AttendanceType.CheckOut);
        SetupAttendances(new List<Attendance> { checkIn, checkOut });

        // Act
        var summary = await _service.RecalculateSummaryAsync(_personId, workDate);

        // Assert: 540 gross minutes (9h) - 30 break = 510 net minutes
        summary.SnapshotCrossesMidnight.Should().BeTrue();
        summary.MinutesWorked.Should().Be(510);
        summary.ActualStartTime.Should().Be(new TimeOnly(21, 0));
        summary.ActualEndTime.Should().Be(new TimeOnly(6, 0));
    }

    [Test]
    public async Task RecalculateSummary_DayShift_SnapshotCrossesMidnight_ShouldBeFalse()
    {
        // Arrange: day shift 08:00-17:00
        var workDate = DateOnly.FromDateTime(DateTime.Today);
        SetupPersona();
        SetupEmptySummaries();
        SetupEmptyAttendances();
        SetupEmptyShiftTemplates();

        var schedule = CreateSchedule(breakMinutes: 0, rateMultiplier: 1.0m);

        _scheduleServiceMock
            .Setup(x => x.ResolveScheduleAsync(_personId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(schedule);

        // Act
        var summary = await _service.RecalculateSummaryAsync(_personId, workDate);

        // Assert: day shift should not cross midnight
        summary.SnapshotCrossesMidnight.Should().BeFalse();
    }

    #region Helper Methods

    /// <summary>
    /// Mockea el DbSet de Tenants.
    ///
    /// DailyAttendanceService.RecalculateSummaryAsync consulta _context.Tenants para leer
    /// la timezone y la politica de horas extra del tenant. Esa lectura se agrego cuando
    /// se implemento multi-timezone y la politica de overtime por tenant, y este fixture
    /// nunca se actualizo: sin el mock la propiedad devuelve null y Queryable.Where lanza
    /// ArgumentNullException ("Value cannot be null. (Parameter 'source')").
    ///
    /// Timezone = "UTC" a proposito: CreateAttendance construye timestamps naive que el
    /// servicio interpreta como UTC, asi que con el tenant en UTC no hay desplazamiento
    /// horario y las aserciones de minutos de estos tests siguen significando exactamente
    /// lo mismo que cuando se escribieron.
    ///
    /// La politica se setea explicita y no se deja a los defaults del entity, para que el
    /// test no cambie de resultado si manana alguien toca esos defaults. Los valores son
    /// los de v1: las horas extra se pagan automaticamente, sin aprobacion manual.
    /// </summary>
    private void SetupTenant()
    {
        var tenant = new Tenant
        {
            TenantId = _tenantId,
            TenantCode = "TEST",
            Name = "Tenant de prueba",
            Timezone = "UTC",
            OvertimeEnabled = true,
            OvertimeRequiresApproval = false,
            OvertimePaymentMode = OvertimePaymentMode.Automatic,
            OvertimeRoundingMinutes = 1,
            OvertimeRoundingMode = OvertimeRoundingMode.Floor,
            OvertimeMinimumMinutes = 0,
            OvertimeAutoApproveThresholdMinutes = 0
        };
        var mockDbSet = CreateMockDbSet(new List<Tenant> { tenant });
        _contextMock.Setup(x => x.Tenants).Returns(mockDbSet.Object);
    }

    private void SetupPersona()
    {
        var persona = new Persona
        {
            PersonaId = _personId,
            TenantId = _tenantId,
            FirstName = "Test",
            LastName = "User",
            Email = "test@test.com",
            IsActive = true,
            Archived = false
        };
        var mockDbSet = CreateMockDbSet(new List<Persona> { persona });
        _contextMock.Setup(x => x.Personas).Returns(mockDbSet.Object);
    }

    private void SetupEmptySummaries()
    {
        SetupSummaries(new List<DailyAttendanceSummary>());
    }

    private void SetupSummaries(List<DailyAttendanceSummary> summaries)
    {
        var mockDbSet = CreateMockDbSet(summaries);
        mockDbSet.Setup(d => d.Add(It.IsAny<DailyAttendanceSummary>()))
            .Callback<DailyAttendanceSummary>(s => summaries.Add(s));
        _contextMock.Setup(x => x.DailyAttendanceSummaries).Returns(mockDbSet.Object);
    }

    private void SetupEmptyAttendances()
    {
        SetupAttendances(new List<Attendance>());
    }

    private void SetupAttendances(List<Attendance> attendances)
    {
        var mockDbSet = CreateMockDbSet(attendances);
        _contextMock.Setup(x => x.Attendances).Returns(mockDbSet.Object);
    }

    private void SetupEmptyShiftTemplates()
    {
        var mockDbSet = CreateMockDbSet(new List<ShiftTemplate>());
        _contextMock.Setup(x => x.ShiftTemplates).Returns(mockDbSet.Object);
    }

    private Attendance CreateAttendance(DateOnly workDate, TimeOnly time, AttendanceType type)
    {
        return new Attendance
        {
            AttendanceId = Guid.NewGuid(),
            PersonaId = _personId,
            TenantId = _tenantId,
            Timestamp = workDate.ToDateTime(time),
            AttendanceType = type,
            Status = AttendanceStatus.Synced,
            Archived = false,
            ModeId = 1,
            PhysicalDeviceId = "test-device-001"
        };
    }

    private ResolvedScheduleDto CreateNightShiftSchedule(
        int breakMinutes = 0,
        decimal rateMultiplier = 1.5m,
        int graceMinutesLate = 15,
        int graceMinutesEarly = 30)
    {
        return new ResolvedScheduleDto
        {
            ShiftTemplateId = _shiftTemplateId,
            ShiftName = "Noche",
            ShiftCode = "NOCHE",
            ExpectedStartTime = new TimeOnly(21, 0),
            ExpectedEndTime = new TimeOnly(6, 0),
            ExitToleranceMinutes = graceMinutesLate,
            EntryToleranceMinutes = graceMinutesEarly,
            BreakMinutes = breakMinutes,
            RateMultiplier = rateMultiplier,
            IsFlexible = false,
            MinHoursRequired = 8.0m,
            ResolutionSource = "GROUP",
            SourceAssignmentId = Guid.NewGuid()
        };
    }

    private ResolvedScheduleDto CreateSchedule(
        int breakMinutes = 0,
        decimal rateMultiplier = 1.0m,
        int graceMinutesLate = 10,
        int graceMinutesEarly = 30)
    {
        return new ResolvedScheduleDto
        {
            ShiftTemplateId = _shiftTemplateId,
            ShiftName = "Test Shift",
            ShiftCode = "TEST",
            ExpectedStartTime = new TimeOnly(8, 0),
            ExpectedEndTime = new TimeOnly(17, 0),
            ExitToleranceMinutes = graceMinutesLate,
            EntryToleranceMinutes = graceMinutesEarly,
            BreakMinutes = breakMinutes,
            RateMultiplier = rateMultiplier,
            IsFlexible = false,
            MinHoursRequired = 8.0m,
            ResolutionSource = "GROUP",
            SourceAssignmentId = Guid.NewGuid()
        };
    }

    private static Mock<DbSet<T>> CreateMockDbSet<T>(List<T> data) where T : class
    {
        var queryable = data.AsQueryable();
        var mockSet = new Mock<DbSet<T>>();

        mockSet.As<IAsyncEnumerable<T>>()
            .Setup(m => m.GetAsyncEnumerator(It.IsAny<CancellationToken>()))
            .Returns(new SnapshotTestAsyncEnumerator<T>(queryable.GetEnumerator()));

        mockSet.As<IQueryable<T>>()
            .Setup(m => m.Provider)
            .Returns(new SnapshotTestAsyncQueryProvider<T>(queryable.Provider));

        mockSet.As<IQueryable<T>>().Setup(m => m.Expression).Returns(queryable.Expression);
        mockSet.As<IQueryable<T>>().Setup(m => m.ElementType).Returns(queryable.ElementType);
        mockSet.As<IQueryable<T>>().Setup(m => m.GetEnumerator()).Returns(queryable.GetEnumerator());

        return mockSet;
    }

    #endregion
}

#region Async Test Helpers

internal class SnapshotTestAsyncQueryProvider<TEntity> : IAsyncQueryProvider
{
    private readonly IQueryProvider _inner;

    internal SnapshotTestAsyncQueryProvider(IQueryProvider inner) => _inner = inner;

    public IQueryable CreateQuery(Expression expression) => new SnapshotTestAsyncEnumerable<TEntity>(expression);
    public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new SnapshotTestAsyncEnumerable<TElement>(expression);
    public object? Execute(Expression expression) => _inner.Execute(expression);
    public TResult Execute<TResult>(Expression expression) => _inner.Execute<TResult>(expression);

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
    {
        var resultType = typeof(TResult).GetGenericArguments()[0];
        var executionResult = typeof(IQueryProvider)
            .GetMethod(nameof(IQueryProvider.Execute), genericParameterCount: 1, types: new[] { typeof(Expression) })!
            .MakeGenericMethod(resultType)
            .Invoke(this, new[] { expression });

        return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!
            .MakeGenericMethod(resultType)
            .Invoke(null, new[] { executionResult })!;
    }
}

internal class SnapshotTestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
{
    public SnapshotTestAsyncEnumerable(IEnumerable<T> enumerable) : base(enumerable) { }
    public SnapshotTestAsyncEnumerable(Expression expression) : base(expression) { }

    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        => new SnapshotTestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());

    IQueryProvider IQueryable.Provider => new SnapshotTestAsyncQueryProvider<T>(this);
}

internal class SnapshotTestAsyncEnumerator<T> : IAsyncEnumerator<T>
{
    private readonly IEnumerator<T> _inner;
    public SnapshotTestAsyncEnumerator(IEnumerator<T> inner) => _inner = inner;
    public T Current => _inner.Current;
    public ValueTask<bool> MoveNextAsync() => new(_inner.MoveNext());
    public ValueTask DisposeAsync() { _inner.Dispose(); return new ValueTask(); }
}

#endregion
