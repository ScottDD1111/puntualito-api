using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Domain.UnitTests.Tenants;

/// <summary>
/// El modo de validación geográfica con el que nace una empresa.
///
/// POR QUÉ ESTO TIENE UN TEST: `docs/05-decisiones-pendientes.md` recomienda por escrito
/// arrancar en el modo que no manda las marcas a aprobación —"bloquear a un empleado que llegó
/// a trabajar es el peor primer día posible del producto"— y el código hacía lo contrario desde
/// siempre. Nadie lo notó porque el documento usa los nombres `Warn`/`Block` y el enum usa
/// `Permissive`/`Strict`: leer los dos no alcanzaba para ver la contradicción.
///
/// Este test existe para que la decisión no se vuelva a perder en silencio.
/// </summary>
[TestFixture]
public class DefaultDeGeolocalizacionTests
{
    [Test]
    public void UnaEmpresaNuevaNaceEnPermissive()
    {
        var settings = new TenantGeolocationSettings { TenantId = Guid.NewGuid() };

        settings.ValidationMode.Should().Be(GeoValidationMode.Permissive,
            "una marca fuera del área tiene que entrar igual y quedar señalada, no esperando " +
            "que alguien la apruebe a mano");
    }

    /// <summary>
    /// El default NO puede ser Disabled: eso dejaría de registrar siquiera que la persona estaba
    /// lejos, y perdería el dato para siempre. Permissive valida y anota; solo no interrumpe.
    /// </summary>
    [Test]
    public void PeroNoNaceConLaValidacionApagada()
    {
        var settings = new TenantGeolocationSettings { TenantId = Guid.NewGuid() };

        settings.RequireGeoValidation.Should().BeTrue(
            "se sigue validando y anotando IsGeoValid; lo que cambia es que no manda a aprobación");
        settings.ValidationMode.Should().NotBe(GeoValidationMode.Disabled);
    }

    /// <summary>
    /// Quien quiera el modo estricto lo configura. Esto fija que sigue siendo alcanzable: el
    /// cambio es de default, no de capacidad.
    /// </summary>
    [Test]
    public void StrictSigueDisponibleParaElQueLoPida()
    {
        var settings = new TenantGeolocationSettings { TenantId = Guid.NewGuid() };

        settings.ValidationMode = GeoValidationMode.Strict;

        settings.ValidationMode.Should().Be(GeoValidationMode.Strict);
        settings.StrictValidation.Should().BeTrue();
        settings.RequireGeoValidation.Should().BeTrue();
    }

    /// <summary>
    /// `ValidationMode` es una propiedad calculada sobre dos booleanos legacy. Si el mapeo se
    /// rompe, el modo que se guarda deja de ser el que se eligió y nadie se entera hasta que
    /// las marcas aparecen donde no corresponde.
    /// </summary>
    [Test]
    public void ElModoVaYVuelveSinPerderseEnElCamino()
    {
        var settings = new TenantGeolocationSettings { TenantId = Guid.NewGuid() };

        foreach (var modo in new[]
                 {
                     GeoValidationMode.Disabled,
                     GeoValidationMode.Permissive,
                     GeoValidationMode.Strict,
                 })
        {
            settings.ValidationMode = modo;
            settings.ValidationMode.Should().Be(modo, $"{modo} tiene que sobrevivir el ida y vuelta");
        }
    }
}
