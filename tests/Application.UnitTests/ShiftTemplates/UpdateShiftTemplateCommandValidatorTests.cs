using CleanArchitecture.Application.ShiftTemplates.Commands.UpdateShiftTemplate;
using FluentAssertions;
using FluentValidation.TestHelper;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.ShiftTemplates;

[TestFixture]
public class UpdateShiftTemplateCommandValidatorTests
{
    private UpdateShiftTemplateCommandValidator _validator = null!;

    [SetUp]
    public void SetUp()
    {
        _validator = new UpdateShiftTemplateCommandValidator();
    }

    [Test]
    public void ShiftTemplateId_WhenEmpty_ShouldHaveValidationError()
    {
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.Empty,
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.ShiftTemplateId)
            .WithErrorMessage("El ID de la plantilla de turno es requerido");
    }

    [Test]
    public void Name_WhenEmpty_ShouldHaveValidationError()
    {
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage("El nombre de la plantilla de turno es requerido");
    }

    [Test]
    public void Name_WhenTooLong_ShouldHaveValidationError()
    {
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = new string('A', 201),
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage("El nombre no puede exceder 200 caracteres");
    }

    [Test]
    public void Code_WhenEmpty_ShouldHaveValidationError()
    {
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Turno Mañana",
            Code = "",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Code)
            .WithErrorMessage("El código de la plantilla es requerido");
    }

    [Test]
    [TestCase("Morning Shift")]
    [TestCase("MORNING@123")]
    public void Code_WhenContainsInvalidCharacters_ShouldHaveValidationError(string invalidCode)
    {
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Turno Mañana",
            Code = invalidCode,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Code)
            .WithErrorMessage("El código solo puede contener letras, números, guiones y guiones bajos");
    }

    [Test]
    public void ExitToleranceMinutes_WhenNegative_ShouldHaveValidationError()
    {
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            ExitToleranceMinutes = -5
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.ExitToleranceMinutes)
            .WithErrorMessage("Los minutos de gracia para tardanza no pueden ser negativos");
    }

    [Test]
    public void ExitToleranceMinutes_WhenExceeds120_ShouldHaveValidationError()
    {
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            ExitToleranceMinutes = 150
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.ExitToleranceMinutes)
            .WithErrorMessage("Los minutos de gracia para tardanza no pueden exceder 120 minutos");
    }

    [Test]
    public void MinHoursRequired_WhenZero_ShouldHaveValidationError()
    {
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            MinHoursRequired = 0
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.MinHoursRequired)
            .WithErrorMessage("Las horas mínimas requeridas deben ser mayores a 0");
    }

    [Test]
    public void MinHoursRequired_WhenExceeds24_ShouldHaveValidationError()
    {
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            MinHoursRequired = 25
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.MinHoursRequired)
            .WithErrorMessage("Las horas mínimas requeridas no pueden exceder 24 horas");
    }

    [Test]
    public void Color_WhenTooLong_ShouldHaveValidationError()
    {
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            Color = new string('A', 21)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Color)
            .WithErrorMessage("El color no puede exceder 20 caracteres");
    }

    [Test]
    public void Description_WhenTooLong_ShouldHaveValidationError()
    {
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            Description = new string('A', 501)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Description)
            .WithErrorMessage("La descripción no puede exceder 500 caracteres");
    }

    [Test]
    public void ValidCommand_ShouldNotHaveAnyValidationErrors()
    {
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Turno Tarde Actualizado",
            Code = "AFTERNOON",
            StartTime = new TimeOnly(13, 0),
            EndTime = new TimeOnly(21, 0),
            ExitToleranceMinutes = 10,
            EntryToleranceMinutes = 30,
            IsFlexible = false,
            IsActive = true,
            Color = "#FF5722",
            Description = "Turno de tarde actualizado"
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }
}
