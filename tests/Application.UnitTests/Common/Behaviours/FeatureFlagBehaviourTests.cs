using CleanArchitecture.Application.Common.Behaviours;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Domain.Enums;
using FluentAssertions;
using MediatR;
using Moq;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Common.Behaviours;

/// <summary>
/// El behaviour tiene una sola responsabilidad: leer los atributos del request y decidir
/// si deja pasar. La resolucion del tenant, el bypass de SUPER_ADMIN y el fail-closed
/// viven en IFeatureFlagService y se cubren en FeatureFlagServiceTests.
///
/// Contrato: docs/07-contrato-feature-flags.md (carpeta padre).
/// </summary>
[TestFixture]
public class FeatureFlagBehaviourTests
{
    // --- requests de prueba ---

    private record SinAtributo : IRequest<string>;

    [RequiresFeature(TenantFeature.LaborCosts)]
    private record ConLaborCosts : IRequest<string>;

    [RequiresFeature(TenantFeature.PublicApi)]
    [RequiresFeature(TenantFeature.LaborCosts)]
    private record ConDosFeatures : IRequest<string>;

    private const string RespuestaDelHandler = "el handler corrio";

    private Mock<IFeatureFlagService> _flagsMock = null!;

    [SetUp]
    public void SetUp() => _flagsMock = new Mock<IFeatureFlagService>();

    private Task<string> Ejecutar<TRequest>(TRequest request) where TRequest : notnull
    {
        var behaviour = new FeatureFlagBehaviour<TRequest, string>(_flagsMock.Object);
        return behaviour.Handle(request, () => Task.FromResult(RespuestaDelHandler), CancellationToken.None);
    }

    private void Flag(TenantFeature feature, bool habilitada) =>
        _flagsMock.Setup(x => x.IsEnabledForCurrentUserAsync(feature, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(habilitada);

    [Test]
    public async Task SinAtributo_PasaSinConsultarNada()
    {
        // El 99% del pipeline no declara features. Ese camino no debe costar una consulta.
        var resultado = await Ejecutar(new SinAtributo());

        resultado.Should().Be(RespuestaDelHandler);
        _flagsMock.Verify(
            x => x.IsEnabledForCurrentUserAsync(It.IsAny<TenantFeature>(), It.IsAny<CancellationToken>()),
            Times.Never,
            "un request sin atributo no tiene que preguntarle nada al servicio");
    }

    [Test]
    public async Task ConFeatureHabilitada_LlegaAlHandler()
    {
        Flag(TenantFeature.LaborCosts, true);

        var resultado = await Ejecutar(new ConLaborCosts());

        resultado.Should().Be(RespuestaDelHandler);
    }

    [Test]
    public async Task ConFeatureApagada_LanzaFeatureDisabled()
    {
        Flag(TenantFeature.LaborCosts, false);

        var acto = async () => await Ejecutar(new ConLaborCosts());

        var ex = await acto.Should().ThrowAsync<FeatureDisabledException>();
        ex.Which.Feature.Should().Be(TenantFeature.LaborCosts,
            "la excepcion tiene que decir QUE feature falto, para el log");
    }

    [Test]
    public async Task ConDosFeatures_ExigeLasDos()
    {
        // Semantica AND. El caso real es el reporte de costos de la API publica, que
        // necesita PublicApi y LaborCosts: tener una sola no alcanza.
        Flag(TenantFeature.PublicApi, true);
        Flag(TenantFeature.LaborCosts, false);

        var acto = async () => await Ejecutar(new ConDosFeatures());

        var ex = await acto.Should().ThrowAsync<FeatureDisabledException>();
        ex.Which.Feature.Should().Be(TenantFeature.LaborCosts);
    }

    [Test]
    public async Task ConDosFeaturesHabilitadas_LlegaAlHandler()
    {
        Flag(TenantFeature.PublicApi, true);
        Flag(TenantFeature.LaborCosts, true);

        var resultado = await Ejecutar(new ConDosFeatures());

        resultado.Should().Be(RespuestaDelHandler);
    }

    [Test]
    public async Task ConFeatureApagada_NoCorreElHandler()
    {
        // Que lance no alcanza: hay que verificar que el handler NO se ejecuto, porque
        // un command podria haber escrito en la base antes de que el gate actuara.
        Flag(TenantFeature.LaborCosts, false);

        var handlerCorrio = false;
        var behaviour = new FeatureFlagBehaviour<ConLaborCosts, string>(_flagsMock.Object);

        var acto = async () => await behaviour.Handle(
            new ConLaborCosts(),
            () => { handlerCorrio = true; return Task.FromResult(RespuestaDelHandler); },
            CancellationToken.None);

        await acto.Should().ThrowAsync<FeatureDisabledException>();
        handlerCorrio.Should().BeFalse("el gate tiene que cortar ANTES del handler");
    }
}
