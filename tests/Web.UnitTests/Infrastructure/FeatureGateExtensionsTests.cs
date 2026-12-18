using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using System.Net;
using System.Text.Json;

namespace CleanArchitecture.Web.UnitTests.Infrastructure;

/// <summary>
/// Cierra la brecha declarada en la task 008: el filtro de feature flags no tenia tests
/// automatizados porque no habia donde ponerlos sin base de datos.
///
/// Lo que se verifica son las ~5 lineas de pegamento que la logica del servicio no cubre:
/// que el filtro se invoque, que resuelva IFeatureFlagService del scope del request, y
/// que el throw se convierta en un 403 con la forma exacta del contrato.
///
/// Contrato: docs/07-contrato-feature-flags.md seccion 9 (carpeta padre).
/// </summary>
[TestFixture]
public class FeatureGateExtensionsTests
{
    private Mock<IFeatureFlagService> _flagsMock = null!;
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        _flagsMock = new Mock<IFeatureFlagService>();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(_flagsMock.Object);
        builder.Services.AddExceptionHandler<CustomExceptionHandler>();
        builder.Services.AddProblemDetails();

        _app = builder.Build();
        _app.UseExceptionHandler(options => { });

        // Una ruta gateada, una sin gate, y un grupo entero gateado: las tres formas en
        // que RequireFeature se usa en el proyecto.
        _app.MapGet("/gated", () => Results.Ok("ok"))
            .RequireFeature(TenantFeature.LaborCosts);

        _app.MapGet("/open", () => Results.Ok("ok"));

        var grupo = _app.MapGroup("/grupo").RequireFeature(TenantFeature.PublicApi);
        grupo.MapGet("/a", () => Results.Ok("a"));
        grupo.MapGet("/b", () => Results.Ok("b"));

        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    private void Flag(TenantFeature feature, bool habilitada) =>
        _flagsMock.Setup(x => x.IsEnabledForCurrentUserAsync(feature, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(habilitada);

    [Test]
    public async Task FlagPrendido_DevuelveOk()
    {
        Flag(TenantFeature.LaborCosts, true);

        var response = await _client.GetAsync("/gated");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task FlagApagado_Devuelve403ConElCodeDelContrato()
    {
        Flag(TenantFeature.LaborCosts, false);

        var response = await _client.GetAsync("/gated");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Se verifica el BODY y no solo el status: el contrato fija esa forma para que el
        // cliente pueda distinguir "tu empresa no contrato esto" de un 403 por permisos.
        using var doc = JsonDocument.Parse(body);
        var error = doc.RootElement.GetProperty("error");
        error.GetProperty("code").GetString().Should().Be("FEATURE_DISABLED");
        error.GetProperty("message").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Test]
    public async Task AplicadoAUnGrupo_ProtegeTodasSusRutas()
    {
        Flag(TenantFeature.PublicApi, false);

        var a = await _client.GetAsync("/grupo/a");
        var b = await _client.GetAsync("/grupo/b");

        a.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        b.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task UnaRutaSinFiltro_NoSeVeAfectada()
    {
        // Sin esta asercion, los tests de arriba no probarian ausencia de dano colateral:
        // un filtro aplicado globalmente por error pasaria igual.
        Flag(TenantFeature.LaborCosts, false);
        Flag(TenantFeature.PublicApi, false);

        var response = await _client.GetAsync("/open");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task ElFiltro_ConsultaLaFeatureQueDeclaraLaRuta()
    {
        // Si el filtro preguntara por la feature equivocada, los tests de status seguirian
        // pasando mientras el mock devuelva lo mismo para todas.
        Flag(TenantFeature.LaborCosts, true);

        await _client.GetAsync("/gated");

        _flagsMock.Verify(
            x => x.IsEnabledForCurrentUserAsync(TenantFeature.LaborCosts, It.IsAny<CancellationToken>()),
            Times.Once);
        _flagsMock.Verify(
            x => x.IsEnabledForCurrentUserAsync(TenantFeature.PublicApi, It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
