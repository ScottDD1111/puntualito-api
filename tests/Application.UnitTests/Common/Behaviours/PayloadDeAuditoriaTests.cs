using System.Text.Json;
using CleanArchitecture.Application.Common.Behaviours;
using CleanArchitecture.Application.Devices.Commands;
using CleanArchitecture.Application.Personas.Commands.ActivatePersona;
using CleanArchitecture.Application.Personas.Commands.LoginPersona;
using CleanArchitecture.Application.Personas.Commands.UpdatePersona;
using CleanArchitecture.Application.Tenants.Commands.ImportarPersonas;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Common.Behaviours;

/// <summary>
/// AuditLoggingBehaviour guarda el command entero en AuditLog.NewValues, que se serializa sin
/// filtro y se devuelve CRUDO por API (GetAuditLogDetailsQuery, rol SUPER_ADMIN).
///
/// Ningun command del repo usa [NoAudit], asi que ahi terminaban contrasenas en claro, PINes,
/// ApiKeys y la planilla Excel completa de la empresa.
///
/// Estos tests usan los commands REALES, no unos de juguete: si manana alguien le agrega una
/// propiedad sensible a uno de estos, el test tiene que seguir cubriendolo.
/// </summary>
[TestFixture]
public class PayloadDeAuditoriaTests
{
    private static string ComoSeGuardaria(object comando) =>
        JsonSerializer.Serialize(PayloadDeAuditoria.Sanear(comando));

    [Test]
    public void NoGuardaLaContrasenaDeUnLogin()
    {
        // Es el request, no la entidad: aca la contrasena esta EN CLARO, antes de hashearse.
        var json = ComoSeGuardaria(new LoginPersonaCommand
        {
            Email = "ana@empresa.com",
            Password = "mi-contrasena-real",
        });

        json.Should().NotContain("mi-contrasena-real");
        json.Should().Contain("ana@empresa.com", "el resto de la auditoria tiene que seguir sirviendo");
    }

    [Test]
    public void NoGuardaLaContrasenaNuevaAlActualizarUnaPersona()
    {
        var json = ComoSeGuardaria(new UpdatePersonaCommand { NewPassword = "la-nueva-clave" });

        json.Should().NotContain("la-nueva-clave");
    }

    [Test]
    public void NoGuardaElPin()
    {
        // El PIN "hasheado" NO es seguro aca: el login lo compara tal cual contra el valor
        // guardado, asi que ese hash ES la credencial.
        var json = ComoSeGuardaria(new ActivatePersonaCommand
        {
            Codigo = "ABCD1234",
            Documento = "30111222",
            PinCode = "hash-que-sirve-para-entrar",
        });

        json.Should().NotContain("hash-que-sirve-para-entrar");
        json.Should().Contain("ABCD1234", "que alguien se activo si interesa auditarlo");
    }

    [Test]
    public void NoGuardaLaApiKeyDeUnDispositivo()
    {
        var json = ComoSeGuardaria(new CreateDeviceCommand
        {
            Name = "Terminal",
            PhysicalDeviceId = "SERIE-1",
            ApiKey = "clave-secreta-del-aparato",
        });

        json.Should().NotContain("clave-secreta-del-aparato");
        json.Should().Contain("SERIE-1");
    }

    [Test]
    public void NoGuardaLaPlanillaEntera()
    {
        // Un byte[] se serializa como base64: la planilla completa, con los nombres y documentos
        // de toda la empresa, quedaba embebida en una fila de auditoria por cada previsualizacion.
        var planilla = new byte[5000];
        for (var i = 0; i < planilla.Length; i++)
        {
            planilla[i] = (byte)'A';
        }

        var json = ComoSeGuardaria(new PreviewImportCommand { Contenido = planilla });

        json.Length.Should().BeLessThan(500, "el contenido del archivo no puede entrar en el log");
        json.Should().Contain("5000 bytes");
    }

    [Test]
    public void LoQueNoEsSecretoSeSigueGuardando()
    {
        // La guarda no puede volverse tan ancha que deje la auditoria vacia y sin valor.
        var json = ComoSeGuardaria(new CreateDeviceCommand
        {
            Name = "Terminal de planta",
            PhysicalDeviceId = "ZK3041700123",
            DeviceType = "BIOMETRIC_TERMINAL",
            Description = "Entrada principal",
        });

        json.Should().Contain("Terminal de planta");
        json.Should().Contain("ZK3041700123");
        json.Should().Contain("Entrada principal");
    }

    [Test]
    public void UnaReferenciaCircularNoRompeLaAuditoria()
    {
        // Si la serializacion explota, el catch del behavior se la come y se pierde el log ENTERO,
        // en silencio. Mejor cortar por profundidad.
        var a = new Nodo { Nombre = "a" };
        a.Siguiente = a;

        var accion = () => ComoSeGuardaria(a);

        accion.Should().NotThrow();
    }

    private class Nodo
    {
        public string Nombre { get; set; } = string.Empty;
        public Nodo? Siguiente { get; set; }
    }
}
