using CleanArchitecture.Application.Common.Behaviours;
using CleanArchitecture.Application.Common.Interfaces;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Common.Behaviours;

/// <summary>
/// AuditLoggingBehaviour esta registrado como IPipelineBehavior ABIERTO
/// (src/Application/DependencyInjection.cs), asi que corre en CADA command y CADA query.
///
/// Tenia seis _logger.LogError en caminos NORMALES mas un Console.WriteLine, restos de una
/// depuracion. Con eso, en Azure la tasa de error de la aplicacion era del 100% permanente:
/// cualquier alerta por error-rate quedaba inutil y un LogError de verdad era imposible de
/// encontrar entre el ruido.
///
/// Estos tests fijan la unica regla que importa: el nivel Error se reserva para errores.
/// </summary>
[TestFixture]
public class AuditLoggingRuidoTests
{
    // Un command cualquiera. El nombre NO termina en "Query" a proposito: asi recorre el camino
    // completo, el que mas logueaba.
    public record ComandoDePrueba : IRequest<ResultadoDePrueba>
    {
        public Guid Id { get; init; } = Guid.NewGuid();
    }

    public record ResultadoDePrueba
    {
        public bool IsSuccess { get; init; } = true;
    }

    public record ConsultaDePruebaQuery : IRequest<ResultadoDePrueba>;

    private Mock<IAuditLogService> _auditoria = null!;

    [SetUp]
    public void SetUp()
    {
        _auditoria = new Mock<IAuditLogService>();
    }

    private static int VecesQueLogueo<T>(Mock<ILogger<T>> logger, LogLevel nivel) =>
        logger.Invocations.Count(i =>
            i.Method.Name == nameof(ILogger.Log) &&
            i.Arguments.Count > 0 &&
            i.Arguments[0] is LogLevel actual &&
            actual == nivel);

    [Test]
    public async Task UnCommandQueAndaBienNoLogueaNingunError()
    {
        var logger = new Mock<ILogger<AuditLoggingBehaviour<ComandoDePrueba, ResultadoDePrueba>>>();
        var behaviour = new AuditLoggingBehaviour<ComandoDePrueba, ResultadoDePrueba>(
            _auditoria.Object, logger.Object);

        var resultado = await behaviour.Handle(
            new ComandoDePrueba(),
            () => Task.FromResult(new ResultadoDePrueba()),
            CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();

        VecesQueLogueo(logger, LogLevel.Error).Should().Be(0,
            "el nivel Error se reserva para errores; esto corre en cada request y dejaba la tasa " +
            "de error de la app en 100%");
    }

    [Test]
    public async Task UnaQueryTampocoLogueaError()
    {
        var logger = new Mock<ILogger<AuditLoggingBehaviour<ConsultaDePruebaQuery, ResultadoDePrueba>>>();
        var behaviour = new AuditLoggingBehaviour<ConsultaDePruebaQuery, ResultadoDePrueba>(
            _auditoria.Object, logger.Object);

        await behaviour.Handle(
            new ConsultaDePruebaQuery(),
            () => Task.FromResult(new ResultadoDePrueba()),
            CancellationToken.None);

        VecesQueLogueo(logger, LogLevel.Error).Should().Be(0,
            "saltear una query es el camino normal, no un error");
    }

    /// <summary>
    /// La contracara: cuando guardar la auditoria SI falla, eso tiene que seguir siendo un Error.
    /// Sin esto, "sacar el ruido" se podria cumplir bajandole el nivel a todo.
    /// </summary>
    [Test]
    public async Task SiFallaGuardarLaAuditoriaSiLogueaError()
    {
        var logger = new Mock<ILogger<AuditLoggingBehaviour<ComandoDePrueba, ResultadoDePrueba>>>();

        _auditoria
            .Setup(x => x.LogAsync(
                It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<Domain.Enums.LogLevel>(), It.IsAny<Domain.Enums.EventType>(),
                It.IsAny<bool>(), It.IsAny<Guid?>(), It.IsAny<Guid?>(),
                It.IsAny<object?>(), It.IsAny<object?>(), It.IsAny<object?>(),
                It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("la base no responde"));

        var behaviour = new AuditLoggingBehaviour<ComandoDePrueba, ResultadoDePrueba>(
            _auditoria.Object, logger.Object);

        // Que la auditoria falle NO puede voltear el command: el trabajo del usuario ya se hizo.
        var resultado = await behaviour.Handle(
            new ComandoDePrueba(),
            () => Task.FromResult(new ResultadoDePrueba()),
            CancellationToken.None);

        resultado.Should().NotBeNull();
        VecesQueLogueo(logger, LogLevel.Error).Should().Be(1,
            "un fallo real al guardar la auditoria si es un error, y tiene que verse");
    }

    /// <summary>
    /// El Console.WriteLine esquivaba Serilog: salia sin timestamp ni correlacion, por un canal
    /// distinto al del resto de los logs. No puede volver.
    /// </summary>
    [Test]
    public void NoEscribeNadaPorConsola()
    {
        var ruta = Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "..", "..", "..", "..", "..",
            "src", "Application", "Common", "Behaviours", "AuditLoggingBehaviour.cs");

        File.ReadAllText(ruta).Should().NotContain("Console.Write",
            "todo tiene que salir por el logger del proyecto");
    }
}
