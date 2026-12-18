using CleanArchitecture.Application.AttendanceSummaries.Commands.RecalculateSummary;
using FluentValidation.TestHelper;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.AttendanceSummaries;

[TestFixture]
public class RecalculateSummaryCommandValidatorTests
{
    private RecalculateSummaryCommandValidator _validator = null!;

    [SetUp]
    public void SetUp()
    {
        _validator = new RecalculateSummaryCommandValidator();
    }

    [Test]
    public void PersonaId_WhenEmpty_ShouldHaveValidationError()
    {
        var command = new RecalculateSummaryCommand
        {
            PersonaId = Guid.Empty,
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.PersonaId)
            .WithErrorMessage("El ID de la persona es requerido");
    }

    [Test]
    public void PersonaId_WhenValid_ShouldNotHaveValidationError()
    {
        var command = new RecalculateSummaryCommand
        {
            PersonaId = Guid.NewGuid(),
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.PersonaId);
    }

    [Test]
    public void Date_WhenFuture_ShouldHaveValidationError()
    {
        var command = new RecalculateSummaryCommand
        {
            PersonaId = Guid.NewGuid(),
            Date = DateOnly.FromDateTime(DateTime.Today.AddDays(1))
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Date)
            .WithErrorMessage("La fecha no puede ser futura");
    }

    [Test]
    public void Date_WhenTooOld_ShouldHaveValidationError()
    {
        var command = new RecalculateSummaryCommand
        {
            PersonaId = Guid.NewGuid(),
            Date = DateOnly.FromDateTime(DateTime.Today.AddYears(-2))
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Date)
            .WithErrorMessage("La fecha no puede ser anterior a un año");
    }

    [Test]
    public void Date_WhenNull_ShouldNotHaveValidationError()
    {
        var command = new RecalculateSummaryCommand
        {
            PersonaId = Guid.NewGuid(),
            Date = null
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.Date);
    }

    [Test]
    public void Date_WhenToday_ShouldNotHaveValidationError()
    {
        var command = new RecalculateSummaryCommand
        {
            PersonaId = Guid.NewGuid(),
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.Date);
    }

    [Test]
    public void Date_WhenLastMonth_ShouldNotHaveValidationError()
    {
        var command = new RecalculateSummaryCommand
        {
            PersonaId = Guid.NewGuid(),
            Date = DateOnly.FromDateTime(DateTime.Today.AddMonths(-1))
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.Date);
    }

    [Test]
    public void ValidCommand_ShouldNotHaveAnyValidationErrors()
    {
        var command = new RecalculateSummaryCommand
        {
            PersonaId = Guid.NewGuid(),
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void ValidCommand_WithNullDate_ShouldNotHaveAnyValidationErrors()
    {
        var command = new RecalculateSummaryCommand
        {
            PersonaId = Guid.NewGuid(),
            Date = null
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }
}
