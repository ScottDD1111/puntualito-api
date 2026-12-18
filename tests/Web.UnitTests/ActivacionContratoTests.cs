using CleanArchitecture.Application.Personas.Commands.LoginPersona;
using CleanArchitecture.Web.Endpoints;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Web.UnitTests;

/// <summary>
/// Guardas del flujo de activacion. Task 026.
///
/// Spec: specs/puesta-en-marcha/design.md, secciones 4 y 5.
/// </summary>
[TestFixture]
public class ActivacionContratoTests
{
    /// <summary>
    /// Por nombre y no por nameof: la propiedad es `internal`, asi que este assembly de
    /// tests NO la ve. Que no compile con nameof es, en si mismo, la prueba de que esta
    /// fuera del alcance de cualquiera que no sea el assembly de Application.
    /// </summary>
    private const string NombreDeLaPuertaInterna = "PersonaYaVerificada";

    /// <summary>
    /// Se lee el archivo porque el valor que importa es un literal adentro del handler, y
    /// lo que lo valida vive en OTRO repo (el movil). No hay tipo que compartir.
    /// </summary>
    private static string RutaDelHandlerDeActivacion =>
        Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "..", "..", "..", "..", "..",
            "src", "Application", "Personas", "Commands", "ActivatePersona",
            "ActivatePersonaCommand.cs");

    private static string RutaDeLaRaizDeApplication =>
        Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "..", "..", "..", "..", "..",
            "src", "Application");

    private static string RutaDelVinculoDeDispositivo =>
        Path.Combine(RutaDeLaRaizDeApplication, "Common", "Dispositivos", "VinculoDeDispositivo.cs");

    private static string RutaDelHandlerDeEnrolamiento =>
        Path.Combine(RutaDeLaRaizDeApplication, "Personas", "Commands", "CompletePersonaEnrollment",
            "CompletePersonaEnrollmentCommandHandler.cs");

    [Test]
    public void LoginPersonaRequest_NoExponeLaPuertaInterna()
    {
        // `LoginPersonaCommand.PersonaYaVerificada` saltea la verificacion de contrasena.
        // Es seguro SOLO porque el endpoint arma el comando campo por campo desde este DTO,
        // que no la tiene: no hay forma de setearla desde HTTP.
        //
        // Si alguien agrega la propiedad aca "para que bindee sola", convierte el login en
        // un endpoint que acepta entrar como cualquiera. Este test existe para que eso no
        // pase en silencio.
        var propiedades = typeof(LoginPersonaRequest).GetProperties().Select(p => p.Name).ToList();

        propiedades.Should().NotContain(NombreDeLaPuertaInterna,
            "exponer esto por HTTP permitiria loguearse como cualquier persona sin contrasena");

        propiedades.Should().BeEquivalentTo(new[] { "Email", "Password", "PhysicalDeviceId" },
            "si cambia la forma del login, revisar que no se haya colado un bypass");
    }

    [Test]
    public void PersonaYaVerificada_EsInterna()
    {
        // Internal para que no se pueda setear desde fuera del assembly de Application.
        var propiedad = typeof(LoginPersonaCommand)
            .GetProperty(NombreDeLaPuertaInterna,
                System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Public);

        propiedad.Should().NotBeNull("la propiedad tiene que seguir existiendo");
        propiedad!.GetMethod!.IsPublic.Should().BeFalse("no puede ser publica");
    }

    [Test]
    public void ActivacionUsaEnrollmentMethodSELF()
    {
        // El movil (SelfServiceValidator) trata CUALQUIER valor distinto de "SELF" como
        // "te enrolo un supervisor" y BLOQUEA el fichaje con "Usa el modo asistido".
        //
        // Se descubrio probando de punta a punta: con "ACTIVATION_CODE" la persona se
        // activaba bien, entraba, y despues no podia marcar NUNCA. Desde el backend era
        // invisible: todos los tests pasaban.
        //
        // Activarse con un codigo ES enrolarse uno mismo, asi que SELF ademas es correcto.
        var fuente = File.ReadAllText(RutaDelHandlerDeActivacion);

        fuente.Should().Contain("persona.EnrollmentMethod = \"SELF\"",
            "el movil rechaza el fichaje si el metodo de enrollment no es SELF");
        // Se mira la ASIGNACION, no el texto suelto: el comentario que explica el bug
        // menciona ACTIVATION_CODE a proposito y no debe hacer fallar el test.
        fuente.Should().NotContain("EnrollmentMethod = \"ACTIVATION_CODE\"",
            "ese valor dejaba a la persona sin poder marcar");
    }

    /// <summary>
    /// Vincular un celular a una persona toca TRES indices unicos, y cualquiera de los tres
    /// tira SqlException 2601 y hace rollback de la operacion entera.
    ///
    /// Se lee el archivo fuente a proposito: un test con mocks NO puede reproducir una
    /// violacion de indice unico (solo existe contra SQL Server), asi que un test "de verdad"
    /// con CreateMockDbSet pasaria siempre y daria una falsa sensacion de cobertura. Las tres
    /// se comprobaron a mano contra la base; esto fija que el codigo las siga contemplando.
    /// </summary>
    [Test]
    public void ElVinculoDeDispositivoLiberaLasTresUnicidades()
    {
        var fuente = File.ReadAllText(RutaDelVinculoDeDispositivo);

        // 1. IX_Personas_DeviceAssignedId: el celular ya era de otra persona.
        fuente.Should().Contain("duenoAnterior.DeviceAssignedId = null",
            "hay que soltarle el celular a quien lo tenia antes");

        // 2. IX_Devices_AssignedPersonaId: la persona ya estaba en otro celular. Es el caso
        //    mas comun de todos (el empleado cambia de telefono) y era el que faltaba.
        fuente.Should().Contain("previo.AssignedPersonaId = null",
            "hay que soltar el dispositivo anterior de la persona, o el cambio de celular rompe");

        // 3. AK_Devices_PhysicalDeviceId es GLOBAL: buscar el dispositivo filtrando por empresa
        //    no lo encuentra, intenta darlo de alta de nuevo y choca contra la clave alternativa.
        var busqueda = fuente[fuente.IndexOf("--- 3.", StringComparison.Ordinal)..];
        busqueda.Should().NotContain("TenantId == persona.TenantId",
            "la busqueda del dispositivo no puede filtrar por empresa: la clave alternativa es global");
    }

    /// <summary>
    /// El orden es lo unico que hace que el fix funcione: soltar DESPUES no sirve, porque las
    /// filas viajan en el mismo SaveChanges y el indice ya salto.
    /// </summary>
    [Test]
    public void ElVinculoSueltaAntesDeAsignar()
    {
        var fuente = File.ReadAllText(RutaDelVinculoDeDispositivo);

        var release = fuente.IndexOf("duenoAnterior.DeviceAssignedId = null", StringComparison.Ordinal);
        var asignacion = fuente.IndexOf("persona.DeviceAssignedId = physicalDeviceId", StringComparison.Ordinal);

        release.Should().BeGreaterThan(-1);
        asignacion.Should().BeGreaterThan(-1);
        release.Should().BeLessThan(asignacion, "soltar despues de asignar no evita el 2601");
    }

    /// <summary>
    /// El helper NO puede guardar por su cuenta: si lo hiciera, un fallo posterior dejaria el
    /// telefono reasignado y a la persona sin activar ni enrolar.
    /// </summary>
    [Test]
    public void ElVinculoNoGuardaPorSuCuenta()
    {
        File.ReadAllText(RutaDelVinculoDeDispositivo)
            .Should().NotContain("SaveChangesAsync",
                "los cambios tienen que viajar en el SaveChanges de la operacion que lo llama");
    }

    /// <summary>
    /// Los dos caminos que enrolan un celular (activacion con codigo y complete-enrollment)
    /// tienen que pasar por el MISMO vinculo. Duplicar esas tres liberaciones es como se
    /// arreglo uno y el otro siguio roto durante meses.
    /// </summary>
    [Test]
    public void LosDosCaminosUsanElMismoVinculo()
    {
        foreach (var ruta in new[] { RutaDelHandlerDeActivacion, RutaDelHandlerDeEnrolamiento })
        {
            var fuente = File.ReadAllText(ruta);

            fuente.Should().Contain("VinculoDeDispositivo.VincularAsync",
                $"{Path.GetFileName(ruta)} tiene que vincular el celular por el camino compartido");
            fuente.Should().NotContain("DeviceAssignedId = request.PhysicalDeviceId",
                $"{Path.GetFileName(ruta)} no puede asignar el dispositivo por su cuenta");
        }
    }

    [Test]
    public void ActivatePersonaRequest_PideCodigoYDocumento()
    {
        // Activar con el codigo solo convierte un papel perdido en fraude horario: quien lo
        // levanta se enrola como otro y le ficha las entradas.
        var propiedades = typeof(ActivatePersonaRequest).GetProperties().Select(p => p.Name).ToList();

        propiedades.Should().Contain("Codigo");
        propiedades.Should().Contain("Documento");
        propiedades.Should().Contain("PinCode");
    }
}
