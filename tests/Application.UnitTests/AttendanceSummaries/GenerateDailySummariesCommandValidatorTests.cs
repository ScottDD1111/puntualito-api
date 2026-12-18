using CleanArchitecture.Application.AttendanceSummaries.Commands.GenerateDailySummaries;
using FluentValidation.TestHelper;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.AttendanceSummaries;

[TestFixture]
public class GenerateDailySummariesCommandValidatorTests
{
    private GenerateDailySummariesCommandValidator _validator = null!;

    [SetUp]
    public void SetUp()
    {
        _validator = new GenerateDailySummariesCommandValidator();
    }

    [Test]
    public void TenantId_WhenEmptyGuid_ShouldHaveValidationError()
    {
        var command = new GenerateDailySummariesCommand
        {
            TenantId = Guid.Empty,
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.TenantId)
            .WithErrorMessage("El TenantId no puede estar vacío");
    }

    [Test]
    public void TenantId_WhenNull_ShouldNotHaveValidationError()
    {
        var command = new GenerateDailySummariesCommand
        {
            TenantId = null,
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.TenantId);
    }

    [Test]
    public void TenantId_WhenValidGuid_ShouldNotHaveValidationError()
    {
        var command = new GenerateDailySummariesCommand
        {
            TenantId = Guid.NewGuid(),
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.TenantId);
    }

    [Test]
    public void Date_WhenFuture_ShouldHaveValidationError()
    {
        var command = new GenerateDailySummariesCommand
        {
            TenantId = null,
            Date = DateOnly.FromDateTime(DateTime.Today.AddDays(1))
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Date)
            .WithErrorMessage("La fecha no puede ser futura");
    }

    [Test]
    public void Date_WhenTooOld_ShouldHaveValidationError()
    {
        var command = new GenerateDailySummariesCommand
        {
            TenantId = null,
            Date = DateOnly.FromDateTime(DateTime.Today.AddYears(-2))
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Date)
            .WithErrorMessage("La fecha no puede ser anterior a un año");
    }

    [Test]
    public void Date_WhenNull_ShouldNotHaveValidationError()
    {
        var command = new GenerateDailySummariesCommand
        {
            TenantId = null,
            Date = null
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.Date);
    }

    [Test]
    public void Date_WhenToday_ShouldNotHaveValidationError()
    {
        var command = new GenerateDailySummariesCommand
        {
            TenantId = null,
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.Date);
    }

    [Test]
    public void Date_WhenYesterday_ShouldNotHaveValidationError()
    {
        var command = new GenerateDailySummariesCommand
        {
            TenantId = null,
            Date = DateOnly.FromDateTime(DateTime.Today.AddDays(-1))
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.Date);
    }

    [Test]
    public void ValidCommand_ShouldNotHaveAnyValidationErrors()
    {
        var command = new GenerateDailySummariesCommand
        {
            TenantId = Guid.NewGuid(),
            Date = DateOnly.FromDateTime(DateTime.Today)
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }
}
