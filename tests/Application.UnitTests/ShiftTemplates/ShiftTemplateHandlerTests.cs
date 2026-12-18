using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.ShiftTemplates;
using CleanArchitecture.Application.ShiftTemplates.Commands.CreateShiftTemplate;
using CleanArchitecture.Application.ShiftTemplates.Commands.UpdateShiftTemplate;
using CleanArchitecture.Application.ShiftTemplates.Commands.DeleteShiftTemplate;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using NUnit.Framework;
using System.Linq.Expressions;

namespace CleanArchitecture.Application.UnitTests.ShiftTemplates;

[TestFixture]
public class ShiftTemplateHandlerTests
{
    private Mock<IApplicationDbContext> _contextMock = null!;
    private Mock<IUser> _currentUserMock = null!;
    private Mock<IAppLogger> _loggerMock = null!;
    private Mock<IRolePermissionService> _permissionServiceMock = null!;

    private Guid _tenantId;
    private Guid _adminPersonaId;
    private Guid _leaderPersonaId;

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
    }

    #region CreateShiftTemplateCommandHandler Tests

    [Test]
    public async Task CreateShiftTemplate_WhenUserNotAuthenticated_ShouldReturnFailure()
    {
        // Arrange
        _currentUserMock.Setup(x => x.PersonaId).Returns((string?)null);

        var handler = new CreateShiftTemplateCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Usuario no autenticado");
    }

    [Test]
    public async Task CreateShiftTemplate_WhenUserNotAdmin_ShouldReturnFailure()
    {
        // Arrange
        var persona = new Persona
        {
            PersonaId = _leaderPersonaId,
            TenantId = _tenantId,
            FirstName = "Leader",
            LastName = "User",
            Email = "leader@test.com",
            IsActive = true
        };

        SetupAuthenticatedUser(_leaderPersonaId, persona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_leaderPersonaId))
            .ReturnsAsync(new List<string> { "LEADER" });

        var handler = new CreateShiftTemplateCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Solo administradores pueden crear plantillas de turno");
    }

    [Test]
    public async Task CreateShiftTemplate_WhenValidCommand_ShouldCreateSuccessfully()
    {
        // Arrange
        var persona = new Persona
        {
            PersonaId = _adminPersonaId,
            TenantId = _tenantId,
            FirstName = "Admin",
            LastName = "User",
            Email = "admin@test.com",
            IsActive = true
        };

        SetupAuthenticatedUser(_adminPersonaId, persona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "ADMIN" });

        var shiftTemplates = new List<ShiftTemplate>();
        var mockDbSet = CreateMockDbSet(shiftTemplates);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(mockDbSet.Object);
        _contextMock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var handler = new CreateShiftTemplateCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            ExitToleranceMinutes = 15,
            EntryToleranceMinutes = 30,
            BreakMinutes = 60
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.ShiftTemplate.Should().NotBeNull();
        result.ShiftTemplate!.Name.Should().Be("Turno Mañana");
        result.ShiftTemplate.Code.Should().Be("MORNING");
        result.ShiftTemplate.BreakMinutes.Should().Be(60);
        _contextMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task CreateShiftTemplate_WithBreakMinutes_ShouldIncludeInResponse()
    {
        // Arrange
        var persona = new Persona
        {
            PersonaId = _adminPersonaId,
            TenantId = _tenantId,
            FirstName = "Admin",
            LastName = "User",
            Email = "admin@test.com",
            IsActive = true
        };

        SetupAuthenticatedUser(_adminPersonaId, persona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "ADMIN" });

        var shiftTemplates = new List<ShiftTemplate>();
        var mockDbSet = CreateMockDbSet(shiftTemplates);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(mockDbSet.Object);
        _contextMock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var handler = new CreateShiftTemplateCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Completo",
            Code = "FULL",
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(18, 0),
            BreakMinutes = 45  // 45 minutos de almuerzo
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.ShiftTemplate!.BreakMinutes.Should().Be(45);
    }

    [Test]
    public async Task CreateShiftTemplate_WhenDuplicateCode_ShouldReturnFailure()
    {
        // Arrange
        var persona = new Persona
        {
            PersonaId = _adminPersonaId,
            TenantId = _tenantId,
            FirstName = "Admin",
            LastName = "User",
            Email = "admin@test.com",
            IsActive = true
        };

        SetupAuthenticatedUser(_adminPersonaId, persona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "ADMIN" });

        var existingTemplate = new ShiftTemplate
        {
            ShiftTemplateId = Guid.NewGuid(),
            TenantId = _tenantId,
            Name = "Existing Shift",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            IsActive = true,
            Archived = false
        };

        var shiftTemplates = new List<ShiftTemplate> { existingTemplate };
        var mockDbSet = CreateMockDbSet(shiftTemplates);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(mockDbSet.Object);

        var handler = new CreateShiftTemplateCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Ya existe una plantilla de turno con el código");
    }

    [Test]
    public async Task CreateShiftTemplate_WhenStartTimeEqualsEndTime_ShouldReturnFailure()
    {
        // Arrange
        var persona = new Persona
        {
            PersonaId = _adminPersonaId,
            TenantId = _tenantId,
            FirstName = "Admin",
            LastName = "User",
            Email = "admin@test.com",
            IsActive = true
        };

        SetupAuthenticatedUser(_adminPersonaId, persona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "ADMIN" });

        var shiftTemplates = new List<ShiftTemplate>();
        var mockDbSet = CreateMockDbSet(shiftTemplates);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(mockDbSet.Object);

        var handler = new CreateShiftTemplateCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new CreateShiftTemplateCommand
        {
            Name = "Invalid Shift",
            Code = "INVALID",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(8, 0)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("La hora de inicio no puede ser igual a la hora de fin");
    }

    #endregion

    #region UpdateShiftTemplateCommandHandler Tests

    [Test]
    public async Task UpdateShiftTemplate_WhenTemplateNotFound_ShouldReturnFailure()
    {
        // Arrange
        var persona = new Persona
        {
            PersonaId = _adminPersonaId,
            TenantId = _tenantId,
            FirstName = "Admin",
            LastName = "User",
            Email = "admin@test.com",
            IsActive = true
        };

        SetupAuthenticatedUser(_adminPersonaId, persona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "ADMIN" });

        var shiftTemplates = new List<ShiftTemplate>();
        var mockDbSet = CreateMockDbSet(shiftTemplates);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(mockDbSet.Object);

        var handler = new UpdateShiftTemplateCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Updated Name",
            Code = "UPDATED",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0)
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Plantilla de turno no encontrada");
    }

    [Test]
    public async Task UpdateShiftTemplate_WhenValidCommand_ShouldUpdateSuccessfully()
    {
        // Arrange
        var templateId = Guid.NewGuid();
        var persona = new Persona
        {
            PersonaId = _adminPersonaId,
            TenantId = _tenantId,
            FirstName = "Admin",
            LastName = "User",
            Email = "admin@test.com",
            IsActive = true
        };

        SetupAuthenticatedUser(_adminPersonaId, persona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "ADMIN" });

        var existingTemplate = new ShiftTemplate
        {
            ShiftTemplateId = templateId,
            TenantId = _tenantId,
            Name = "Original Name",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            IsActive = true,
            Archived = false
        };

        var shiftTemplates = new List<ShiftTemplate> { existingTemplate };
        var mockDbSet = CreateMockDbSet(shiftTemplates);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(mockDbSet.Object);
        _contextMock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var handler = new UpdateShiftTemplateCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = templateId,
            Name = "Updated Name",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            ExitToleranceMinutes = 20
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.ShiftTemplate!.Name.Should().Be("Updated Name");
        existingTemplate.ExitToleranceMinutes.Should().Be(20);
    }

    #endregion

    #region DeleteShiftTemplateCommandHandler Tests

    [Test]
    public async Task DeleteShiftTemplate_WhenTemplateNotFound_ShouldReturnFailure()
    {
        // Arrange
        var persona = new Persona
        {
            PersonaId = _adminPersonaId,
            TenantId = _tenantId,
            FirstName = "Admin",
            LastName = "User",
            Email = "admin@test.com",
            IsActive = true
        };

        SetupAuthenticatedUser(_adminPersonaId, persona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "ADMIN" });

        var shiftTemplates = new List<ShiftTemplate>();
        var mockDbSet = CreateMockDbSet(shiftTemplates);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(mockDbSet.Object);

        var handler = new DeleteShiftTemplateCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new DeleteShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid()
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("Plantilla de turno no encontrada");
    }

    [Test]
    public async Task DeleteShiftTemplate_WhenValid_ShouldSoftDelete()
    {
        // Arrange
        var templateId = Guid.NewGuid();
        var persona = new Persona
        {
            PersonaId = _adminPersonaId,
            TenantId = _tenantId,
            FirstName = "Admin",
            LastName = "User",
            Email = "admin@test.com",
            IsActive = true
        };

        SetupAuthenticatedUser(_adminPersonaId, persona);
        _permissionServiceMock.Setup(x => x.GetUserActiveRolesAsync(_adminPersonaId))
            .ReturnsAsync(new List<string> { "ADMIN" });

        var existingTemplate = new ShiftTemplate
        {
            ShiftTemplateId = templateId,
            TenantId = _tenantId,
            Name = "To Delete",
            Code = "DELETE",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            IsActive = true,
            Archived = false
        };

        var shiftTemplates = new List<ShiftTemplate> { existingTemplate };
        var mockDbSet = CreateMockDbSet(shiftTemplates);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(mockDbSet.Object);

        // Setup empty schedule assignments (no active assignments)
        var scheduleAssignments = new List<ScheduleAssignment>();
        var assignmentDbSet = CreateMockDbSet(scheduleAssignments);
        _contextMock.Setup(x => x.ScheduleAssignments).Returns(assignmentDbSet.Object);

        _contextMock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var handler = new DeleteShiftTemplateCommandHandler(
            _contextMock.Object,
            _currentUserMock.Object,
            _loggerMock.Object,
            _permissionServiceMock.Object);

        var command = new DeleteShiftTemplateCommand
        {
            ShiftTemplateId = templateId
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existingTemplate.Archived.Should().BeTrue();
        existingTemplate.IsActive.Should().BeFalse();
    }

    #endregion

    #region Helper Methods

    private void SetupAuthenticatedUser(Guid personaId, Persona persona)
    {
        _currentUserMock.Setup(x => x.PersonaId).Returns(personaId.ToString());

        var personas = new List<Persona> { persona };
        var mockDbSet = CreateMockDbSet(personas);
        _contextMock.Setup(x => x.Personas).Returns(mockDbSet.Object);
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
