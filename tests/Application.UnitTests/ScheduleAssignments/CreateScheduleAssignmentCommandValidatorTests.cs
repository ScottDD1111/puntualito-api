using CleanArchitecture.Application.ScheduleAssignments.Commands.CreateScheduleAssignment;
using CleanArchitecture.Domain.Enums;
using FluentAssertions;
using FluentValidation.TestHelper;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.ScheduleAssignments;

[TestFixture]
public class CreateScheduleAssignmentCommandValidatorTests
{
    private CreateScheduleAssignmentCommandValidator _validator = null!;

    [SetUp]
    public void SetUp()
    {
        _validator = new CreateScheduleAssignmentCommandValidator();
    }

    [Test]
    public void ShiftTemplateId_WhenEmpty_ShouldHaveValidationError()
    {
        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = Guid.Empty,
            GroupId = Guid.NewGuid(),
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 100
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.ShiftTemplateId)
            .WithErrorMessage("El ID de la plantilla de turno es requerido");
    }

    [Test]
    public void DayOfWeek_WhenInvalid_ShouldHaveValidationError()
    {
        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            GroupId = Guid.NewGuid(),
            DayOfWeek = (WorkDayOfWeek)99,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 100
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.DayOfWeek)
            .WithErrorMessage("El día de la semana no es válido");
    }

    [Test]
    public void Priority_WhenZero_ShouldHaveValidationError()
    {
        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            GroupId = Guid.NewGuid(),
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 0
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Priority)
            .WithErrorMessage("La prioridad debe ser mayor a 0");
    }

    [Test]
    public void Priority_WhenNegative_ShouldHaveValidationError()
    {
        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            GroupId = Guid.NewGuid(),
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = -1
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Priority)
            .WithErrorMessage("La prioridad debe ser mayor a 0");
    }

    [Test]
    public void Priority_WhenExceeds1000_ShouldHaveValidationError()
    {
        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            GroupId = Guid.NewGuid(),
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 1001
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Priority)
            .WithErrorMessage("La prioridad no puede exceder 1000");
    }

    [Test]
    public void GroupIdAndPersonaId_WhenBothNull_ShouldHaveValidationError()
    {
        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            GroupId = null,
            PersonaId = null,
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 100
        };

        var result = _validator.TestValidate(command);

        result.Errors.Should().Contain(e =>
            e.ErrorMessage == "Debe especificar GroupId O PersonaId, pero no ambos ni ninguno");
    }

    [Test]
    public void GroupIdAndPersonaId_WhenBothSet_ShouldHaveValidationError()
    {
        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            GroupId = Guid.NewGuid(),
            PersonaId = Guid.NewGuid(),
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 100
        };

        var result = _validator.TestValidate(command);

        result.Errors.Should().Contain(e =>
            e.ErrorMessage == "Debe especificar GroupId O PersonaId, pero no ambos ni ninguno");
    }

    [Test]
    public void GroupIdOnly_WhenSet_ShouldNotHaveValidationError()
    {
        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            GroupId = Guid.NewGuid(),
            PersonaId = null,
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 100
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void PersonaIdOnly_WhenSet_ShouldNotHaveValidationError()
    {
        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            GroupId = null,
            PersonaId = Guid.NewGuid(),
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 100
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    [TestCase(WorkDayOfWeek.Monday)]
    [TestCase(WorkDayOfWeek.Tuesday)]
    [TestCase(WorkDayOfWeek.Wednesday)]
    [TestCase(WorkDayOfWeek.Thursday)]
    [TestCase(WorkDayOfWeek.Friday)]
    [TestCase(WorkDayOfWeek.Saturday)]
    [TestCase(WorkDayOfWeek.Sunday)]
    public void DayOfWeek_WhenValid_ShouldNotHaveValidationError(WorkDayOfWeek dayOfWeek)
    {
        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            GroupId = Guid.NewGuid(),
            DayOfWeek = dayOfWeek,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 100
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.DayOfWeek);
    }

    [Test]
    public void ValidCommand_WithGroup_ShouldNotHaveAnyValidationErrors()
    {
        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            GroupId = Guid.NewGuid(),
            PersonaId = null,
            DayOfWeek = WorkDayOfWeek.Monday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            EffectiveTo = DateOnly.FromDateTime(DateTime.Today.AddMonths(3)),
            Priority = 100
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void ValidCommand_WithPerson_ShouldNotHaveAnyValidationErrors()
    {
        var command = new CreateScheduleAssignmentCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            GroupId = null,
            PersonaId = Guid.NewGuid(),
            DayOfWeek = WorkDayOfWeek.Friday,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            Priority = 50
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }
}
