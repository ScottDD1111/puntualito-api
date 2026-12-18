using CleanArchitecture.Application.ShiftTemplates.Commands.CreateShiftTemplate;
using CleanArchitecture.Application.ShiftTemplates.Commands.UpdateShiftTemplate;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.ShiftTemplates;

[TestFixture]
public class ShiftTemplateValidatorTests
{
    #region CreateShiftTemplateCommandValidator Tests

    [Test]
    public void CreateValidator_WhenBreakMinutesIsNegative_ShouldHaveError()
    {
        // Arrange
        var validator = new CreateShiftTemplateCommandValidator();
        var command = new CreateShiftTemplateCommand
        {
            Name = "Test Shift",
            Code = "TEST",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            BreakMinutes = -10
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "BreakMinutes");
    }

    [Test]
    public void CreateValidator_WhenBreakMinutesExceeds180_ShouldHaveError()
    {
        // Arrange
        var validator = new CreateShiftTemplateCommandValidator();
        var command = new CreateShiftTemplateCommand
        {
            Name = "Test Shift",
            Code = "TEST",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            BreakMinutes = 200  // Exceeds 180 minutes (3 hours)
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "BreakMinutes");
    }

    [Test]
    public void CreateValidator_WhenBreakMinutesIsZero_ShouldPass()
    {
        // Arrange
        var validator = new CreateShiftTemplateCommandValidator();
        var command = new CreateShiftTemplateCommand
        {
            Name = "Test Shift",
            Code = "TEST",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            BreakMinutes = 0
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.Errors.Should().NotContain(e => e.PropertyName == "BreakMinutes");
    }

    [Test]
    public void CreateValidator_WhenBreakMinutesIsValid_ShouldPass()
    {
        // Arrange
        var validator = new CreateShiftTemplateCommandValidator();
        var command = new CreateShiftTemplateCommand
        {
            Name = "Test Shift",
            Code = "TEST",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            BreakMinutes = 60  // 1 hour break
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.Errors.Should().NotContain(e => e.PropertyName == "BreakMinutes");
    }

    [Test]
    public void CreateValidator_WhenBreakMinutesIs180_ShouldPass()
    {
        // Arrange
        var validator = new CreateShiftTemplateCommandValidator();
        var command = new CreateShiftTemplateCommand
        {
            Name = "Test Shift",
            Code = "TEST",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            BreakMinutes = 180  // Max allowed (3 hours)
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.Errors.Should().NotContain(e => e.PropertyName == "BreakMinutes");
    }

    [Test]
    public void CreateValidator_WhenRateMultiplierIsZero_ShouldHaveError()
    {
        var validator = new CreateShiftTemplateCommandValidator();
        var command = new CreateShiftTemplateCommand
        {
            Name = "Night Shift",
            Code = "NIGHT",
            StartTime = new TimeOnly(22, 0),
            EndTime = new TimeOnly(6, 0),
            RateMultiplier = 0
        };

        var result = validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "RateMultiplier");
    }

    [Test]
    public void CreateValidator_WhenRateMultiplierExceeds10_ShouldHaveError()
    {
        var validator = new CreateShiftTemplateCommandValidator();
        var command = new CreateShiftTemplateCommand
        {
            Name = "Night Shift",
            Code = "NIGHT",
            StartTime = new TimeOnly(22, 0),
            EndTime = new TimeOnly(6, 0),
            RateMultiplier = 11
        };

        var result = validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "RateMultiplier");
    }

    [Test]
    public void CreateValidator_WhenRateMultiplierIsValid_ShouldPass()
    {
        var validator = new CreateShiftTemplateCommandValidator();
        var command = new CreateShiftTemplateCommand
        {
            Name = "Night Shift",
            Code = "NIGHT",
            StartTime = new TimeOnly(22, 0),
            EndTime = new TimeOnly(6, 0),
            RateMultiplier = 1.3m
        };

        var result = validator.Validate(command);

        result.Errors.Should().NotContain(e => e.PropertyName == "RateMultiplier");
    }

    [Test]
    public void CreateValidator_WhenRateMultiplierDefaultsTo1_ShouldPass()
    {
        var validator = new CreateShiftTemplateCommandValidator();
        var command = new CreateShiftTemplateCommand
        {
            Name = "Regular Shift",
            Code = "REG",
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(18, 0)
        };

        var result = validator.Validate(command);

        result.Errors.Should().NotContain(e => e.PropertyName == "RateMultiplier");
        command.RateMultiplier.Should().Be(1.0m);
    }

    #endregion

    #region UpdateShiftTemplateCommandValidator Tests

    [Test]
    public void UpdateValidator_WhenBreakMinutesIsNegative_ShouldHaveError()
    {
        // Arrange
        var validator = new UpdateShiftTemplateCommandValidator();
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Test Shift",
            Code = "TEST",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            BreakMinutes = -5
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "BreakMinutes");
    }

    [Test]
    public void UpdateValidator_WhenBreakMinutesIsValid_ShouldPass()
    {
        // Arrange
        var validator = new UpdateShiftTemplateCommandValidator();
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Test Shift",
            Code = "TEST",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(17, 0),
            BreakMinutes = 45
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.Errors.Should().NotContain(e => e.PropertyName == "BreakMinutes");
    }

    [Test]
    public void UpdateValidator_WhenRateMultiplierIsZero_ShouldHaveError()
    {
        var validator = new UpdateShiftTemplateCommandValidator();
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Night Shift",
            Code = "NIGHT",
            StartTime = new TimeOnly(22, 0),
            EndTime = new TimeOnly(6, 0),
            RateMultiplier = 0
        };

        var result = validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "RateMultiplier");
    }

    [Test]
    public void UpdateValidator_WhenRateMultiplierIsValid_ShouldPass()
    {
        var validator = new UpdateShiftTemplateCommandValidator();
        var command = new UpdateShiftTemplateCommand
        {
            ShiftTemplateId = Guid.NewGuid(),
            Name = "Night Shift",
            Code = "NIGHT",
            StartTime = new TimeOnly(22, 0),
            EndTime = new TimeOnly(6, 0),
            RateMultiplier = 2.0m
        };

        var result = validator.Validate(command);

        result.Errors.Should().NotContain(e => e.PropertyName == "RateMultiplier");
    }

    #endregion
}
