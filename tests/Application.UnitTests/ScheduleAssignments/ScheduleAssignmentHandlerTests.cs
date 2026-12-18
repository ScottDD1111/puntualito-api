using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.ScheduleAssignments;
using CleanArchitecture.Application.ScheduleAssignments.Commands.CreateScheduleAssignment;
using CleanArchitecture.Application.ScheduleAssignments.Commands.UpdateScheduleAssignment;
using CleanArchitecture.Application.ScheduleAssignments.Commands.DeleteScheduleAssignment;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using NUnit.Framework;
using System.Linq.Expressions;

namespace CleanArchitecture.Application.UnitTests.ScheduleAssignments;

[TestFixture]
public class ScheduleAssignmentHandlerTests
{
    private Mock<IApplicationDbContext> _contextMock = null!;
    private Mock<IUser> _currentUserMock = null!;
    private Mock<IAppLogger> _loggerMock = null!;
    private Mock<IRolePermissionService> _permissionServiceMock = null!;

    private Guid _tenantId;
    private Guid _adminPersonaId;
    private Guid _leaderPersonaId;
    private Guid _groupId;
    private Guid _shiftTemplateId;

    [SetUp]
    public void SetUp()
    {
        _contextMock = new Mock<IApplicationDbContext>();
        _currentUserMock = new Mock<IUser>();
        _loggerMock = new Mock<IAppLogger>();
        _permissionServiceMock = new Mock<IRolePermissionService>();

        _tenantId = Guid.NewGuid();
        _adminPersonaId = Guid.NewGuid();
        _leaderPersonaId = Guid.NewGuid();
        _groupId = Guid.NewGuid();
        _shiftTemplateId = Guid.NewGuid();
    }

    #region CreateScheduleAssignmentCommandHandler Tests

    [Test]
    public async Task CreateScheduleAssignment_WhenUserNotAuthenticated_ShouldReturnFailure()
    {
        // Arrange
        _currentUserMock.Setup(x => x.PersonaId).Returns((string?)null);

        var handler = new CreateScheduleAssignmentCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = _shiftTemplateId,
            GroupId = _groupId,
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Usuario no autenticado");
    }

    [Test]
    public async Task CreateScheduleAssignment_WhenUserHasNoPermission_ShouldReturnFailure()
    {
        // Arrange
        var memberPersonaId = Guid.NewGuid();
        var persona = CreatePersona(memberPersonaId, "Member", "User");

        SetupAuthenticatedUser(memberPersonaId, persona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(memberPersonaId))
            .ReturnsAsync(new List<string> { "MEMBER" });

        var handler = new CreateScheduleAssignmentCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = _shiftTemplateId,
            GroupId = _groupId,
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("No tiene permisos para crear asignaciones de horario");
    }

    [Test]
    public async Task CreateScheduleAssignment_WhenBothGroupIdAndPersonaIdNull_ShouldReturnFailure()
    {
        // Arrange
        var persona = CreatePersona(_adminPersonaId, "Admin", "User");
        SetupAuthenticatedUser(_adminPersonaId, persona);
        SetupAdminPermissions(_adminPersonaId);

        var handler = new CreateScheduleAssignmentCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = _shiftTemplateId,
            GroupId = null,
            PersonaId = null,
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Debe especificar GroupId O PersonaId, pero no ambos ni ninguno");
    }

    [Test]
    public async Task CreateScheduleAssignment_WhenBothGroupIdAndPersonaIdSet_ShouldReturnFailure()
    {
        // Arrange
        var persona = CreatePersona(_adminPersonaId, "Admin", "User");
        SetupAuthenticatedUser(_adminPersonaId, persona);
        SetupAdminPermissions(_adminPersonaId);

        var handler = new CreateScheduleAssignmentCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = _shiftTemplateId,
            GroupId = _groupId,
            PersonaId = Guid.NewGuid(),
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Debe especificar GroupId O PersonaId, pero no ambos ni ninguno");
    }

    [Test]
    public async Task CreateScheduleAssignment_WhenLeaderCreatesForOwnGroup_ShouldSucceed()
    {
        // Arrange
        var leaderPersona = CreatePersona(_leaderPersonaId, "Leader", "User");
        SetupAuthenticatedUser(_leaderPersonaId, leaderPersona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_leaderPersonaId))
            .ReturnsAsync(new List<string> { "LEADER" });

        var group = new Group
        {
            GroupId = _groupId,
            TenantId = _tenantId,
            Name = "Test Group",
            GroupTypeDefinitionId = Guid.NewGuid(),
            DirectorPersonaId = Guid.NewGuid(),
            LeaderPersonaId = _leaderPersonaId,
            IsActive = true,
            Archived = false
        };

        var shiftTemplate = new ShiftTemplate
        {
            ShiftTemplateId = _shiftTemplateId,
            TenantId = _tenantId,
            Name = "Morning",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            IsActive = true,
            Archived = false
        };

        SetupDbSets(new List<Group> { group }, new List<ShiftTemplate> { shiftTemplate }, new List<ScheduleAssignment>());

        var handler = new CreateScheduleAssignmentCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = _shiftTemplateId,
            GroupId = _groupId,
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 100
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Assignment.Should().NotBeNull();
    }

    [Test]
    public async Task CreateScheduleAssignment_WhenLeaderCreatesForOtherGroup_ShouldFail()
    {
        // Arrange
        var leaderPersona = CreatePersona(_leaderPersonaId, "Leader", "User");
        SetupAuthenticatedUser(_leaderPersonaId, leaderPersona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_leaderPersonaId))
            .ReturnsAsync(new List<string> { "LEADER" });

        var otherLeaderId = Guid.NewGuid();
        var group = new Group
        {
            GroupId = _groupId,
            TenantId = _tenantId,
            Name = "Other Group",
            GroupTypeDefinitionId = Guid.NewGuid(),
            DirectorPersonaId = Guid.NewGuid(),
            LeaderPersonaId = otherLeaderId, // Different leader
            IsActive = true,
            Archived = false
        };

        var shiftTemplate = new ShiftTemplate
        {
            ShiftTemplateId = _shiftTemplateId,
            TenantId = _tenantId,
            Name = "Morning",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            IsActive = true,
            Archived = false
        };

        SetupDbSets(new List<Group> { group }, new List<ShiftTemplate> { shiftTemplate }, new List<ScheduleAssignment>());

        var handler = new CreateScheduleAssignmentCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = _shiftTemplateId,
            GroupId = _groupId,
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Solo puede crear asignaciones para grupos donde es líder o director");
    }

    [Test]
    public async Task CreateScheduleAssignment_WhenAdminCreatesForAnyGroup_ShouldSucceed()
    {
        // Arrange
        var adminPersona = CreatePersona(_adminPersonaId, "Admin", "User");
        SetupAuthenticatedUser(_adminPersonaId, adminPersona);
        SetupAdminPermissions(_adminPersonaId);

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

        var shiftTemplate = new ShiftTemplate
        {
            ShiftTemplateId = _shiftTemplateId,
            TenantId = _tenantId,
            Name = "Morning",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            IsActive = true,
            Archived = false
        };

        SetupDbSets(new List<Group> { group }, new List<ShiftTemplate> { shiftTemplate }, new List<ScheduleAssignment>());

        var handler = new CreateScheduleAssignmentCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = _shiftTemplateId,
            GroupId = _groupId,
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 100
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    #endregion

    #region UpdateScheduleAssignmentCommandHandler Tests

    [Test]
    public async Task UpdateScheduleAssignment_WhenAssignmentNotFound_ShouldReturnFailure()
    {
        // Arrange
        var adminPersona = CreatePersona(_adminPersonaId, "Admin", "User");
        SetupAuthenticatedUser(_adminPersonaId, adminPersona);
        SetupAdminPermissions(_adminPersonaId);

        var assignments = new List<ScheduleAssignment>();
        var mockDbSet = CreateMockDbSet(assignments);
        _contextMock.Setup(x => x.ScheduleAssignments).Returns(mockDbSet.Object);

        var handler = new UpdateScheduleAssignmentCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new UpdateScheduleAssignmentCommand
        {
            ScheduleAssignmentId = Guid.NewGuid(),
            Priority = 50
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("La asignación de horario no existe");
    }

    [Test]
    public async Task UpdateScheduleAssignment_WhenLeaderUpdatesOwnGroupAssignment_ShouldSucceed()
    {
        // Arrange
        var assignmentId = Guid.NewGuid();
        var leaderPersona = CreatePersona(_leaderPersonaId, "Leader", "User");
        SetupAuthenticatedUser(_leaderPersonaId, leaderPersona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_leaderPersonaId))
            .ReturnsAsync(new List<string> { "LEADER" });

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

        var assignment = new ScheduleAssignment
        {
            ScheduleAssignmentId = assignmentId,
            TenantId = _tenantId,
            ShiftTemplateId = _shiftTemplateId,
            GroupId = _groupId,
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 100,
            IsActive = true,
            Archived = false
        };

        var shiftTemplate = new ShiftTemplate
        {
            ShiftTemplateId = _shiftTemplateId,
            TenantId = _tenantId,
            Name = "Morning",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            IsActive = true
        };

        SetupDbSetsForUpdate(new List<Group> { group }, new List<ShiftTemplate> { shiftTemplate }, new List<ScheduleAssignment> { assignment });

        var handler = new UpdateScheduleAssignmentCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new UpdateScheduleAssignmentCommand
        {
            ScheduleAssignmentId = assignmentId,
            Priority = 50
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        assignment.Priority.Should().Be(50);
    }

    #endregion

    #region DeleteScheduleAssignmentCommandHandler Tests

    [Test]
    public async Task DeleteScheduleAssignment_WhenLeaderDeletesOwnGroupAssignment_ShouldSucceed()
    {
        // Arrange
        var assignmentId = Guid.NewGuid();
        var leaderPersona = CreatePersona(_leaderPersonaId, "Leader", "User");
        SetupAuthenticatedUser(_leaderPersonaId, leaderPersona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_leaderPersonaId))
            .ReturnsAsync(new List<string> { "LEADER" });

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

        var assignment = new ScheduleAssignment
        {
            ScheduleAssignmentId = assignmentId,
            TenantId = _tenantId,
            ShiftTemplateId = _shiftTemplateId,
            GroupId = _groupId,
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 100,
            IsActive = true,
            Archived = false
        };

        var assignments = new List<ScheduleAssignment> { assignment };
        var groups = new List<Group> { group };

        var assignmentDbSet = CreateMockDbSet(assignments);
        var groupDbSet = CreateMockDbSet(groups);

        _contextMock.Setup(x => x.ScheduleAssignments).Returns(assignmentDbSet.Object);
        _contextMock.Setup(x => x.Groups).Returns(groupDbSet.Object);
        _contextMock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var handler = new DeleteScheduleAssignmentCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new DeleteScheduleAssignmentCommand
        {
            ScheduleAssignmentId = assignmentId
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        assignment.Archived.Should().BeTrue();
        assignment.IsActive.Should().BeFalse();
    }

    [Test]
    public async Task DeleteScheduleAssignment_WhenLeaderDeletesOtherGroupAssignment_ShouldFail()
    {
        // Arrange
        var assignmentId = Guid.NewGuid();
        var leaderPersona = CreatePersona(_leaderPersonaId, "Leader", "User");
        SetupAuthenticatedUser(_leaderPersonaId, leaderPersona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_leaderPersonaId))
            .ReturnsAsync(new List<string> { "LEADER" });

        var group = new Group
        {
            GroupId = _groupId,
            TenantId = _tenantId,
            Name = "Other's Group",
            GroupTypeDefinitionId = Guid.NewGuid(),
            DirectorPersonaId = Guid.NewGuid(),
            LeaderPersonaId = Guid.NewGuid(), // Different leader
            IsActive = true,
            Archived = false
        };

        var assignment = new ScheduleAssignment
        {
            ScheduleAssignmentId = assignmentId,
            TenantId = _tenantId,
            ShiftTemplateId = _shiftTemplateId,
            GroupId = _groupId,
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 100,
            IsActive = true,
            Archived = false
        };

        var assignments = new List<ScheduleAssignment> { assignment };
        var groups = new List<Group> { group };

        var assignmentDbSet = CreateMockDbSet(assignments);
        var groupDbSet = CreateMockDbSet(groups);

        _contextMock.Setup(x => x.ScheduleAssignments).Returns(assignmentDbSet.Object);
        _contextMock.Setup(x => x.Groups).Returns(groupDbSet.Object);

        var handler = new DeleteScheduleAssignmentCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new DeleteScheduleAssignmentCommand
        {
            ScheduleAssignmentId = assignmentId
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Solo puede eliminar asignaciones de grupos donde es líder o director");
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

    private void SetupAdminPermissions(Guid personaId)
    {
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(personaId))
            .ReturnsAsync(new List<string> { "ADMIN" });
    }

    private void SetupDbSets(List<Group> groups, List<ShiftTemplate> shiftTemplates, List<ScheduleAssignment> assignments)
    {
        var groupDbSet = CreateMockDbSet(groups);
        var shiftTemplateDbSet = CreateMockDbSet(shiftTemplates);
        var assignmentDbSet = CreateMockDbSet(assignments);

        _contextMock.Setup(x => x.Groups).Returns(groupDbSet.Object);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(shiftTemplateDbSet.Object);
        _contextMock.Setup(x => x.ScheduleAssignments).Returns(assignmentDbSet.Object);
        _contextMock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
    }

    private void SetupDbSetsForUpdate(List<Group> groups, List<ShiftTemplate> shiftTemplates, List<ScheduleAssignment> assignments)
    {
        var groupDbSet = CreateMockDbSet(groups);
        var shiftTemplateDbSet = CreateMockDbSet(shiftTemplates);
        var assignmentDbSet = CreateMockDbSet(assignments);

        _contextMock.Setup(x => x.Groups).Returns(groupDbSet.Object);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(shiftTemplateDbSet.Object);
        _contextMock.Setup(x => x.ScheduleAssignments).Returns(assignmentDbSet.Object);
        _contextMock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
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
