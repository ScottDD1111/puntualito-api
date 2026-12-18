using CleanArchitecture.Application.ShiftTemplates.Commands.CreateShiftTemplate;
using FluentAssertions;
using FluentValidation.TestHelper;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.ShiftTemplates;

[TestFixture]
public class CreateShiftTemplateCommandValidatorTests
{
    private CreateShiftTemplateCommandValidator _validator = null!;

    [SetUp]
    public void SetUp()
    {
        _validator = new CreateShiftTemplateCommandValidator();
    }

    [Test]
    public void Name_WhenEmpty_ShouldHaveValidationError()
    {
        var command = new CreateShiftTemplateCommand
        {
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
        var command = new CreateShiftTemplateCommand
        {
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
        var command = new CreateShiftTemplateCommand
        {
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
    public void Code_WhenTooLong_ShouldHaveValidationError()
    {
        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = new string('A', 51),
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Code)
            .WithErrorMessage("El código no puede exceder 50 caracteres");
    }

    [Test]
    [TestCase("Morning Shift")]
    [TestCase("MORNING@123")]
    [TestCase("TURNO!")]
    public void Code_WhenContainsInvalidCharacters_ShouldHaveValidationError(string invalidCode)
    {
        var command = new CreateShiftTemplateCommand
        {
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
    [TestCase("MORNING")]
    [TestCase("morning_shift")]
    [TestCase("TURNO-1")]
    [TestCase("Shift_2024")]
    public void Code_WhenContainsValidCharacters_ShouldNotHaveValidationError(string validCode)
    {
        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = validCode,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0)
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.Code);
    }

    [Test]
    public void ExitToleranceMinutes_WhenNegative_ShouldHaveValidationError()
    {
        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            ExitToleranceMinutes = -1
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.ExitToleranceMinutes)
            .WithErrorMessage("Los minutos de gracia para tardanza no pueden ser negativos");
    }

    [Test]
    public void ExitToleranceMinutes_WhenExceeds120_ShouldHaveValidationError()
    {
        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            ExitToleranceMinutes = 121
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.ExitToleranceMinutes)
            .WithErrorMessage("Los minutos de gracia para tardanza no pueden exceder 120 minutos");
    }

    [Test]
    public void EntryToleranceMinutes_WhenNegative_ShouldHaveValidationError()
    {
        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            EntryToleranceMinutes = -1
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.EntryToleranceMinutes)
            .WithErrorMessage("Los minutos de gracia para entrada anticipada no pueden ser negativos");
    }

    [Test]
    public void EntryToleranceMinutes_WhenExceeds120_ShouldHaveValidationError()
    {
        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            EntryToleranceMinutes = 121
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.EntryToleranceMinutes)
            .WithErrorMessage("Los minutos de gracia para entrada anticipada no pueden exceder 120 minutos");
    }

    [Test]
    public void MinHoursRequired_WhenZero_ShouldHaveValidationError()
    {
        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            IsFlexible = true,
            MinHoursRequired = 0
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.MinHoursRequired)
            .WithErrorMessage("Las horas mínimas requeridas deben ser mayores a 0");
    }

    [Test]
    public void MinHoursRequired_WhenExceeds24_ShouldHaveValidationError()
    {
        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            IsFlexible = true,
            MinHoursRequired = 25
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.MinHoursRequired)
            .WithErrorMessage("Las horas mínimas requeridas no pueden exceder 24 horas");
    }

    [Test]
    public void MinHoursRequired_WhenNull_ShouldNotHaveValidationError()
    {
        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            MinHoursRequired = null
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.MinHoursRequired);
    }

    [Test]
    public void Color_WhenTooLong_ShouldHaveValidationError()
    {
        var command = new CreateShiftTemplateCommand
        {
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
        var command = new CreateShiftTemplateCommand
        {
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
        var command = new CreateShiftTemplateCommand
        {
            Name = "Turno Mañana",
            Code = "MORNING",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            ExitToleranceMinutes = 15,
            EntryToleranceMinutes = 30,
            IsFlexible = false,
            MinHoursRequired = null,
            Color = "#4CAF50",
            Description = "Turno de mañana estándar"
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }
}
