using CleanArchitecture.Application.AttendanceSummaries;
using CleanArchitecture.Application.AttendanceSummaries.Commands.GenerateDailySummaries;
using CleanArchitecture.Application.AttendanceSummaries.Commands.RecalculateSummary;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using NUnit.Framework;
using System.Linq.Expressions;

namespace CleanArchitecture.Application.UnitTests.AttendanceSummaries;

[TestFixture]
public class AttendanceSummaryHandlerTests
{
    private Mock<IApplicationDbContext> _contextMock = null!;
    private Mock<IUser> _currentUserMock = null!;
    private Mock<IDailyAttendanceService> _attendanceServiceMock = null!;
    private Mock<IAppLogger> _loggerMock = null!;
    private Mock<IRolePermissionService> _permissionServiceMock = null!;

    private Guid _tenantId;
    private Guid _adminPersonaId;
    private Guid _leaderPersonaId;
    private Guid _memberPersonaId;
    private Guid _groupId;

    [SetUp]
    public void SetUp()
    {
        _contextMock = new Mock<IApplicationDbContext>();
        _currentUserMock = new Mock<IUser>();
        _attendanceServiceMock = new Mock<IDailyAttendanceService>();
        _loggerMock = new Mock<IAppLogger>();
        _permissionServiceMock = new Mock<IRolePermissionService>();

        _tenantId = Guid.NewGuid();
        _adminPersonaId = Guid.NewGuid();
        _leaderPersonaId = Guid.NewGuid();
        _memberPersonaId = Guid.NewGuid();
        _groupId = Guid.NewGuid();
    }

    #region GenerateDailySummariesCommandHandler Tests

    [Test]
    public async Task GenerateDailySummaries_WhenUserNotAuthenticated_ShouldReturnFailure()
    {
        // Arrange
        _currentUserMock.Setup(x => x.PersonaId).Returns((string?)null);

        var handler = new GenerateDailySummariesCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _attendanceServiceMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new GenerateDailySummariesCommand
        {
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Usuario no autenticado");
    }

    [Test]
    public async Task GenerateDailySummaries_WhenUserNotAdmin_ShouldReturnFailure()
    {
        // Arrange
        var leaderPersona = CreatePersona(_leaderPersonaId, "Leader", "User");
        SetupAuthenticatedUser(_leaderPersonaId, leaderPersona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_leaderPersonaId))
            .ReturnsAsync(new List<string> { "LEADER" });

        var handler = new GenerateDailySummariesCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _attendanceServiceMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new GenerateDailySummariesCommand
        {
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Solo administradores pueden generar resúmenes de asistencia");
    }

    [Test]
    public async Task GenerateDailySummaries_WhenAdminWithTenant_ShouldGenerateSuccessfully()
    {
        // Arrange
        var adminPersona = CreatePersona(_adminPersonaId, "Admin", "User");
        SetupAuthenticatedUser(_adminPersonaId, adminPersona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "ADMIN" });

        var workDate = DateOnly.FromDateTime(DateTime.Today);
        _attendanceServiceMock.Setup(x => x.GenerateDailySummariesAsync(_tenantId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(10);

        var handler = new GenerateDailySummariesCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _attendanceServiceMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new GenerateDailySummariesCommand
        {
            Date = workDate
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Count.Should().Be(10);
        result.Date.Should().Be(workDate);
        _attendanceServiceMock.Verify(x => x.GenerateDailySummariesAsync(_tenantId, workDate, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task GenerateDailySummaries_WhenSuperAdminWithoutTenantId_ShouldReturnFailure()
    {
        // Arrange
        var superAdminPersona = new Persona
        {
            PersonaId = _adminPersonaId,
            TenantId = null, // Super admin without tenant
            FirstName = "Super",
            LastName = "Admin",
            Email = "superadmin@test.com",
            IsActive = true,
            Archived = false
        };
        SetupAuthenticatedUser(_adminPersonaId, superAdminPersona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "SUPER_ADMIN" });

        var handler = new GenerateDailySummariesCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _attendanceServiceMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new GenerateDailySummariesCommand
        {
            TenantId = null, // Not specified
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Debe especificar un TenantId para generar resúmenes como usuario global");
    }

    [Test]
    public async Task GenerateDailySummaries_WhenSuperAdminWithTenantId_ShouldGenerateSuccessfully()
    {
        // Arrange
        var superAdminPersona = new Persona
        {
            PersonaId = _adminPersonaId,
            TenantId = null, // Super admin without tenant
            FirstName = "Super",
            LastName = "Admin",
            Email = "superadmin@test.com",
            IsActive = true,
            Archived = false
        };
        SetupAuthenticatedUser(_adminPersonaId, superAdminPersona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "SUPER_ADMIN" });

        var targetTenant = new Tenant
        {
            TenantId = _tenantId,
            Name = "Test Tenant",
            TenantCode = "TEST",
            IsActive = true
        };
        var tenants = new List<Tenant> { targetTenant };
        var tenantDbSet = CreateMockDbSet(tenants);
        _contextMock.Setup(x => x.Tenants).Returns(tenantDbSet.Object);

        var workDate = DateOnly.FromDateTime(DateTime.Today);
        _attendanceServiceMock.Setup(x => x.GenerateDailySummariesAsync(_tenantId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(5);

        var handler = new GenerateDailySummariesCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _attendanceServiceMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new GenerateDailySummariesCommand
        {
            TenantId = _tenantId,
            Date = workDate
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Count.Should().Be(5);
    }

    #endregion

    #region RecalculateSummaryCommandHandler Tests

    [Test]
    public async Task RecalculateSummary_WhenUserNotAuthenticated_ShouldReturnFailure()
    {
        // Arrange
        _currentUserMock.Setup(x => x.PersonaId).Returns((string?)null);

        var handler = new RecalculateSummaryCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _attendanceServiceMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new RecalculateSummaryCommand
        {
            PersonaId = _memberPersonaId,
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Usuario no autenticado");
    }

    [Test]
    public async Task RecalculateSummary_WhenUserHasNoPermission_ShouldReturnFailure()
    {
        // Arrange
        var memberPersona = CreatePersona(_memberPersonaId, "Member", "User");
        SetupAuthenticatedUser(_memberPersonaId, memberPersona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_memberPersonaId))
            .ReturnsAsync(new List<string> { "MEMBER" });

        var handler = new RecalculateSummaryCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _attendanceServiceMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new RecalculateSummaryCommand
        {
            PersonaId = Guid.NewGuid(),
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("No tiene permisos para recalcular resúmenes de asistencia");
    }

    [Test]
    public async Task RecalculateSummary_WhenTargetPersonaNotFound_ShouldReturnFailure()
    {
        // Arrange
        var adminPersona = CreatePersona(_adminPersonaId, "Admin", "User");
        SetupAuthenticatedUserWithEmptyTargetPersonas(_adminPersonaId, adminPersona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "ADMIN" });

        var handler = new RecalculateSummaryCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _attendanceServiceMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new RecalculateSummaryCommand
        {
            PersonaId = Guid.NewGuid(), // Non-existent
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("La persona especificada no existe");
    }

    [Test]
    public async Task RecalculateSummary_WhenLeaderRecalculatesOwnGroupMember_ShouldSucceed()
    {
        // Arrange
        var leaderPersona = CreatePersona(_leaderPersonaId, "Leader", "User");

        var targetMember = new Persona
        {
            PersonaId = _memberPersonaId,
            TenantId = _tenantId,
            GroupId = _groupId,
            FirstName = "Member",
            LastName = "User",
            Email = "member@test.com",
            IsActive = true,
            Archived = false
        };

        var group = new Group
        {
            GroupId = _groupId,
            TenantId = _tenantId,
            Name = "Leader's Group",
            GroupTypeDefinitionId = Guid.NewGuid(),
            DirectorPersonaId = Guid.NewGuid(),
            LeaderPersonaId = _leaderPersonaId,
            IsActive = true,
            Archived = false
        };

        SetupForRecalculate(_leaderPersonaId, leaderPersona, targetMember, group);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_leaderPersonaId))
            .ReturnsAsync(new List<string> { "LEADER" });

        var workDate = DateOnly.FromDateTime(DateTime.Today);
        var summary = new DailyAttendanceSummary
        {
            DailyAttendanceSummaryId = Guid.NewGuid(),
            TenantId = _tenantId,
            PersonaId = _memberPersonaId,
            WorkDate = workDate,
            IsScheduledToWork = true,
            WasOnTime = true
        };

        _attendanceServiceMock.Setup(x => x.RecalculateSummaryAsync(_memberPersonaId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(summary);

        var shiftTemplates = new List<ShiftTemplate>();
        var shiftTemplateDbSet = CreateMockDbSet(shiftTemplates);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(shiftTemplateDbSet.Object);

        var handler = new RecalculateSummaryCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _attendanceServiceMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new RecalculateSummaryCommand
        {
            PersonaId = _memberPersonaId,
            Date = workDate
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Summary.Should().NotBeNull();
        result.Summary!.WasOnTime.Should().BeTrue();
    }

    [Test]
    public async Task RecalculateSummary_WhenLeaderRecalculatesOtherGroupMember_ShouldFail()
    {
        // Arrange
        var leaderPersona = CreatePersona(_leaderPersonaId, "Leader", "User");

        var targetMember = new Persona
        {
            PersonaId = _memberPersonaId,
            TenantId = _tenantId,
            GroupId = _groupId,
            FirstName = "Member",
            LastName = "User",
            Email = "member@test.com",
            IsActive = true,
            Archived = false
        };

        var otherLeaderId = Guid.NewGuid();
        var group = new Group
        {
            GroupId = _groupId,
            TenantId = _tenantId,
            Name = "Other's Group",
            GroupTypeDefinitionId = Guid.NewGuid(),
            DirectorPersonaId = Guid.NewGuid(),
            LeaderPersonaId = otherLeaderId, // Different leader
            IsActive = true,
            Archived = false
        };

        SetupForRecalculate(_leaderPersonaId, leaderPersona, targetMember, group);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_leaderPersonaId))
            .ReturnsAsync(new List<string> { "LEADER" });

        var handler = new RecalculateSummaryCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _attendanceServiceMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new RecalculateSummaryCommand
        {
            PersonaId = _memberPersonaId,
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("No tiene acceso a esta persona");
    }

    [Test]
    public async Task RecalculateSummary_WhenAdminRecalculatesAnyMember_ShouldSucceed()
    {
        // Arrange
        var adminPersona = CreatePersona(_adminPersonaId, "Admin", "User");

        var targetMember = new Persona
        {
            PersonaId = _memberPersonaId,
            TenantId = _tenantId,
            GroupId = _groupId,
            FirstName = "Member",
            LastName = "User",
            Email = "member@test.com",
            IsActive = true,
            Archived = false
        };

        var group = new Group
        {
            GroupId = _groupId,
            TenantId = _tenantId,
            Name = "Any Group",
            GroupTypeDefinitionId = Guid.NewGuid(),
            DirectorPersonaId = Guid.NewGuid(),
            LeaderPersonaId = Guid.NewGuid(), // Not the admin
            IsActive = true,
            Archived = false
        };

        SetupForRecalculate(_adminPersonaId, adminPersona, targetMember, group);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "ADMIN" });

        var workDate = DateOnly.FromDateTime(DateTime.Today);
        var summary = new DailyAttendanceSummary
        {
            DailyAttendanceSummaryId = Guid.NewGuid(),
            TenantId = _tenantId,
            PersonaId = _memberPersonaId,
            WorkDate = workDate,
            IsScheduledToWork = true,
            WasLate = true,
            MinutesLate = 15
        };

        _attendanceServiceMock.Setup(x => x.RecalculateSummaryAsync(_memberPersonaId, workDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(summary);

        var shiftTemplates = new List<ShiftTemplate>();
        var shiftTemplateDbSet = CreateMockDbSet(shiftTemplates);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(shiftTemplateDbSet.Object);

        var handler = new RecalculateSummaryCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _attendanceServiceMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new RecalculateSummaryCommand
        {
            PersonaId = _memberPersonaId,
            Date = workDate
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Summary!.WasLate.Should().BeTrue();
        result.Summary.MinutesLate.Should().Be(15);
    }

    #endregion

    #region Helper Methods

    private Persona CreatePersona(Guid personaId, string firstName, string lastName)
    {
        return new Persona
        {
            PersonaId = personaId,
            TenantId = _tenantId,
            FirstName = firstName,
            LastName = lastName,
            Email = $"{firstName.ToLower()}@test.com",
            IsActive = true,
            Archived = false
        };
    }

    private void SetupAuthenticatedUser(Guid personaId, Persona persona)
    {
        _currentUserMock.Setup(x => x.PersonaId).Returns(personaId.ToString());

        var personas = new List<Persona> { persona };
        var mockDbSet = CreateMockDbSet(personas);
        _contextMock.Setup(x => x.Personas).Returns(mockDbSet.Object);
    }

    private void SetupAuthenticatedUserWithEmptyTargetPersonas(Guid personaId, Persona currentPersona)
    {
        _currentUserMock.Setup(x => x.PersonaId).Returns(personaId.ToString());

        // Only current user exists, target persona doesn't
        var personas = new List<Persona> { currentPersona };
        var mockDbSet = CreateMockDbSet(personas);
        _contextMock.Setup(x => x.Personas).Returns(mockDbSet.Object);
    }

    private void SetupForRecalculate(Guid currentUserId, Persona currentPersona, Persona targetPersona, Group group)
    {
        _currentUserMock.Setup(x => x.PersonaId).Returns(currentUserId.ToString());

        var personas = new List<Persona> { currentPersona, targetPersona };
        var personaDbSet = CreateMockDbSet(personas);
        _contextMock.Setup(x => x.Personas).Returns(personaDbSet.Object);

        var groups = new List<Group> { group };
        var groupDbSet = CreateMockDbSet(groups);
        _contextMock.Setup(x => x.Groups).Returns(groupDbSet.Object);
    }

    private static Mock<DbSet<T>> CreateMockDbSet<T>(List<T> data) where T : class
    {
        var queryable = data.AsQueryable();
        var mockSet = new Mock<DbSet<T>>();

        mockSet.As<IAsyncEnumerable<T>>()
            .Setup(m => m.GetAsyncEnumerator(It.IsAny<CancellationToken>()))
            .Returns(new TestAsyncEnumerator<T>(queryable.GetEnumerator()));

        mockSet.As<IQueryable<T>>()
            .Setup(m => m.Provider)
            .Returns(new TestAsyncQueryProvider<T>(queryable.Provider));

        mockSet.As<IQueryable<T>>().Setup(m => m.Expression).Returns(queryable.Expression);
        mockSet.As<IQueryable<T>>().Setup(m => m.ElementType).Returns(queryable.ElementType);
        mockSet.As<IQueryable<T>>().Setup(m => m.GetEnumerator()).Returns(queryable.GetEnumerator());

        mockSet.Setup(d => d.Add(It.IsAny<T>())).Callback<T>(data.Add);

        return mockSet;
    }

    #endregion
}

#region Async Test Helpers

internal class TestAsyncQueryProvider<TEntity> : IAsyncQueryProvider
{
    private readonly IQueryProvider _inner;

    internal TestAsyncQueryProvider(IQueryProvider inner)
    {
        _inner = inner;
    }

    public IQueryable CreateQuery(Expression expression)
    {
        return new TestAsyncEnumerable<TEntity>(expression);
    }

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
    {
        return new TestAsyncEnumerable<TElement>(expression);
    }

    public object? Execute(Expression expression)
    {
        return _inner.Execute(expression);
    }

    public TResult Execute<TResult>(Expression expression)
    {
        return _inner.Execute<TResult>(expression);
    }

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
    {
        var resultType = typeof(TResult).GetGenericArguments()[0];
        var executionResult = typeof(IQueryProvider)
            .GetMethod(
                name: nameof(IQueryProvider.Execute),
                genericParameterCount: 1,
                types: new[] { typeof(Expression) })!
            .MakeGenericMethod(resultType)
            .Invoke(this, new[] { expression });

        return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!
            .MakeGenericMethod(resultType)
            .Invoke(null, new[] { executionResult })!;
    }
}

internal class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
{
    public TestAsyncEnumerable(IEnumerable<T> enumerable) : base(enumerable) { }
    public TestAsyncEnumerable(Expression expression) : base(expression) { }

    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        return new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
    }

    IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
}

internal class TestAsyncEnumerator<T> : IAsyncEnumerator<T>
{
    private readonly IEnumerator<T> _inner;

    public TestAsyncEnumerator(IEnumerator<T> inner)
    {
        _inner = inner;
    }

    public T Current => _inner.Current;

    public ValueTask<bool> MoveNextAsync()
    {
        return new ValueTask<bool>(_inner.MoveNext());
    }

    public ValueTask DisposeAsync()
    {
        _inner.Dispose();
        return new ValueTask();
    }
}

#endregion
