using CleanArchitecture.Application.HourlyRates.Commands.CreateHourlyRate;
using CleanArchitecture.Application.HourlyRates.Commands.UpdateHourlyRate;
using CleanArchitecture.Domain.Enums;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.HourlyRates;

[TestFixture]
public class HourlyRateValidatorTests
{
    #region CreateHourlyRateCommandValidator Tests

    [Test]
    public void CreateValidator_WhenRatePerHourIsZero_ShouldHaveError()
    {
        // Arrange
        var validator = new CreateHourlyRateCommandValidator();
        var command = new CreateHourlyRateCommand
        {
            RatePerHour = 0,
            Currency = "ARS",
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "RatePerHour");
    }

    [Test]
    public void CreateValidator_WhenRatePerHourIsNegative_ShouldHaveError()
    {
        // Arrange
        var validator = new CreateHourlyRateCommandValidator();
        var command = new CreateHourlyRateCommand
        {
            RatePerHour = -100,
            Currency = "ARS",
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "RatePerHour");
    }

    [Test]
    public void CreateValidator_WhenCurrencyIsEmpty_ShouldHaveError()
    {
        // Arrange
        var validator = new CreateHourlyRateCommandValidator();
        var command = new CreateHourlyRateCommand
        {
            RatePerHour = 1500,
            Currency = "",
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Currency");
    }

    [Test]
    public void CreateValidator_WhenCurrencyIsNot3Characters_ShouldHaveError()
    {
        // Arrange
        var validator = new CreateHourlyRateCommandValidator();
        var command = new CreateHourlyRateCommand
        {
            RatePerHour = 1500,
            Currency = "PESO",  // 4 characters
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Currency");
    }

    [Test]
    public void CreateValidator_WhenEffectiveToBeforeEffectiveFrom_ShouldHaveError()
    {
        // Arrange
        var validator = new CreateHourlyRateCommandValidator();
        var command = new CreateHourlyRateCommand
        {
            RatePerHour = 1500,
            Currency = "ARS",
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            EffectiveTo = DateOnly.FromDateTime(DateTime.Today.AddDays(-1))
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "EffectiveTo");
    }

    [Test]
    public void CreateValidator_WhenBothGroupIdAndPersonaIdSet_ShouldHaveError()
    {
        // Arrange
        var validator = new CreateHourlyRateCommandValidator();
        var command = new CreateHourlyRateCommand
        {
            RatePerHour = 1500,
            Currency = "ARS",
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            GroupId = Guid.NewGuid(),
            PersonaId = Guid.NewGuid()
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("GroupId y PersonaId simultáneamente"));
    }

    [Test]
    public void CreateValidator_WhenValidTenantRate_ShouldPass()
    {
        // Arrange
        var validator = new CreateHourlyRateCommandValidator();
        var command = new CreateHourlyRateCommand
        {
            RatePerHour = 1500.50m,
            Currency = "ARS",
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            RateType = RateType.Regular,
            Description = "Tarifa base del tenant"
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void CreateValidator_WhenValidGroupRate_ShouldPass()
    {
        // Arrange
        var validator = new CreateHourlyRateCommandValidator();
        var command = new CreateHourlyRateCommand
        {
            RatePerHour = 1800,
            Currency = "USD",
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            GroupId = Guid.NewGuid()
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void CreateValidator_WhenValidPersonaRate_ShouldPass()
    {
        // Arrange
        var validator = new CreateHourlyRateCommandValidator();
        var command = new CreateHourlyRateCommand
        {
            RatePerHour = 2000,
            Currency = "ARS",
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            PersonaId = Guid.NewGuid()
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    #endregion

    #region UpdateHourlyRateCommandValidator Tests

    [Test]
    public void UpdateValidator_WhenHourlyRateIdIsEmpty_ShouldHaveError()
    {
        // Arrange
        var validator = new UpdateHourlyRateCommandValidator();
        var command = new UpdateHourlyRateCommand
        {
            HourlyRateId = Guid.Empty,
            RatePerHour = 1500,
            Currency = "ARS",
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today)
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "HourlyRateId");
    }

    [Test]
    public void UpdateValidator_WhenValidCommand_ShouldPass()
    {
        // Arrange
        var validator = new UpdateHourlyRateCommandValidator();
        var command = new UpdateHourlyRateCommand
        {
            HourlyRateId = Guid.NewGuid(),
            RatePerHour = 1500,
            Currency = "ARS",
            EffectiveFrom = DateOnly.FromDateTime(DateTime.Today),
            IsActive = true
        };

        // Act
        var result = validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    #endregion
}
