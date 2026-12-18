using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Common.Dispositivos;

/// <summary>
/// Vincula un celular a una persona respetando los TRES indices unicos que lo cubren.
///
/// POR QUE EXISTE: atar un telefono a alguien parece una asignacion de una linea, y son tres
/// restricciones de unicidad que hay que liberar primero. Cualquiera de las tres tira
/// SqlException 2601 en el SaveChanges, y como todo viaja en la misma transaccion, el rollback
/// se lleva puesta la operacion ENTERA (la activacion o el enrolamiento, no solo el dispositivo).
///
/// Las tres, con el escenario real que las dispara:
///
///   1. IX_Personas_DeviceAssignedId (unico, filtrado por NOT NULL)
///      Un celular pertenece a UNA sola persona. Rompe cuando alguien se va de la empresa y le
///      dan el telefono a otro.
///
///   2. IX_Devices_AssignedPersonaId (unico, filtrado por NOT NULL)
///      Una persona esta asignada a UN solo dispositivo. Rompe cuando el empleado CAMBIA DE
///      CELULAR, que es el caso mas comun de todos.
///
///   3. AK_Devices_PhysicalDeviceId (clave alternativa unica, GLOBAL, sin filtro de empresa)
///      Un id fisico de telefono existe una sola vez en toda la base. Rompe cuando el mismo
///      aparato aparece en otra empresa: si la busqueda del dispositivo filtra por TenantId,
///      no lo encuentra, intenta darlo de alta de nuevo y choca contra la clave alternativa.
///      Por eso aca la busqueda es GLOBAL.
///
/// Ninguna de las tres la agarra un test con mocks: las violaciones de indice unico solo
/// existen contra SQL Server de verdad. Las tres se comprobaron contra la base.
///
/// CRITERIO: gana el ultimo que se vincula. Quien llega ya probo quien es (codigo + documento,
/// o una sesion autenticada), asi que el telefono es suyo desde ahora. Rechazar en vez de
/// reasignar dejaria trabado el cambio de celular.
///
/// Y el dueno anterior vuelve a Pending. Antes conservaba Enrolled "porque solo perdia ese
/// aparato", y eso resulto ser un estado que MIENTE: sin dispositivo no puede loguearse
/// (LoginWithPin exige DeviceAssignedId == el telefono que llama) ni marcar, pero el admin lo
/// seguia viendo "Activado" y nada delataba que quedo afuera. Se descubrio en una prueba
/// end-to-end: dos empleados compartieron un celular —cosa normal en un deposito— y el primero
/// quedo sin poder fichar, con un mensaje que le decia que su PIN estaba mal.
///
/// Pending no le quita nada que todavia tuviera: pasa a mostrar lo que ya era cierto. Para
/// volver, el admin le regenera el codigo y se reactiva.
/// Toda reasignacion queda logueada como warning, porque el id del dispositivo lo manda el
/// cliente y es la unica huella de que a alguien se le solto el telefono.
/// </summary>
public static class VinculoDeDispositivo
{
    /// <summary>
    /// Deja a <paramref name="persona"/> vinculada a <paramref name="physicalDeviceId"/>, creando
    /// o reasignando la fila de Devices que haga falta y liberando las tres unicidades.
    ///
    /// NO llama a SaveChanges: los cambios tienen que viajar en el MISMO SaveChanges que el resto
    /// de la operacion. Si se guardaran aparte, un fallo posterior dejaria el telefono reasignado
    /// y a la persona sin enrolar.
    /// </summary>
    public static async Task VincularAsync(
        IApplicationDbContext context,
        IAppLogger logger,
        Persona persona,
        string physicalDeviceId,
        string actor,
        DateTime ahora,
        CancellationToken cancellationToken,
        string? platform = null,
        Type? origen = null)
    {
        if (string.IsNullOrWhiteSpace(physicalDeviceId) || !persona.TenantId.HasValue)
        {
            return;
        }

        var quienLlama = origen ?? typeof(VinculoDeDispositivo);

        // --- 1. El celular ya era de otra persona (IX_Personas_DeviceAssignedId) ---
        //
        // La busqueda es GLOBAL a proposito: el indice no incluye TenantId, asi que el choque
        // tambien cruza empresas y filtrar por tenant dejaria el 2601 igual.
        var duenoAnterior = await context.Personas.FirstOrDefaultAsync(
            p => p.DeviceAssignedId == physicalDeviceId && p.PersonaId != persona.PersonaId,
            cancellationToken);

        if (duenoAnterior is not null)
        {
            duenoAnterior.DeviceAssignedId = null;

            // Sin dispositivo no puede fichar, asi que dejarlo en Enrolled seria mostrar al
            // admin un estado que no se corresponde con lo que la persona puede hacer.
            duenoAnterior.EnrollmentStatus = EnrollmentStatus.Pending;

            duenoAnterior.LastModified = DateTimeOffset.UtcNow;
            duenoAnterior.LastModifiedBy = actor;

            logger.LogWarning("El dispositivo {Dispositivo} se reasigno de la persona {Anterior} a la {Nueva}; la anterior vuelve a Pending y necesita un codigo nuevo",
                quienLlama, physicalDeviceId, duenoAnterior.PersonaId, persona.PersonaId);
        }

        // --- 2. La persona ya estaba en otro celular (IX_Devices_AssignedPersonaId) ---
        //
        // El cambio de telefono. Se excluye el aparato nuevo porque esa misma fila se reasigna
        // mas abajo: soltarla aca y volver a tomarla seria un ida y vuelta inutil.
        var telefonosPrevios = await context.Devices
            .Where(d => d.AssignedPersonaId == persona.PersonaId && d.PhysicalDeviceId != physicalDeviceId)
            .ToListAsync(cancellationToken);

        foreach (var previo in telefonosPrevios)
        {
            previo.AssignedPersonaId = null;
            previo.LastModified = DateTimeOffset.UtcNow;
            previo.LastModifiedBy = actor;

            logger.LogWarning("La persona {Persona} cambio de dispositivo: se libera {Anterior} y pasa a {Nuevo}",
                quienLlama, persona.PersonaId, previo.PhysicalDeviceId, physicalDeviceId);
        }

        // --- 3. La fila del dispositivo (AK_Devices_PhysicalDeviceId) ---
        //
        // SIN filtrar por empresa: la clave alternativa es global. Si se buscara por tenant, un
        // telefono registrado en otra empresa no aparece, se intenta dar de alta de nuevo y
        // revienta contra AK_Devices_PhysicalDeviceId.
        var dispositivo = await context.Devices.FirstOrDefaultAsync(
            d => d.PhysicalDeviceId == physicalDeviceId,
            cancellationToken);

        if (dispositivo is null)
        {
            context.Devices.Add(new Device
            {
                DeviceId = Guid.NewGuid(),
                TenantId = persona.TenantId.Value,
                PhysicalDeviceId = physicalDeviceId,
                Name = $"Movil - {persona.FirstName} {persona.LastName}",
                DeviceType = "MOBILE",
                IsActive = true,
                RequiresBiometric = false,
                SupportsOffline = true,
                LastSeen = ahora,
                AssignedPersonaId = persona.PersonaId,
                Platform = platform ?? "Unknown",
                Model = "Unknown",
                IsApproved = true,
                Created = DateTimeOffset.UtcNow,
                CreatedBy = actor,
                LastModified = DateTimeOffset.UtcNow,
                LastModifiedBy = actor,
            });
        }
        else
        {
            if (dispositivo.TenantId != persona.TenantId.Value)
            {
                // El mismo aparato fisico pasa a otra empresa. Se mueve la fila en vez de crear
                // una segunda porque la clave alternativa no deja que existan dos, y nada apunta
                // a Devices.DeviceId, asi que mover no arrastra historial.
                logger.LogWarning("El dispositivo {Dispositivo} se mueve de la empresa {Anterior} a la {Nueva}",
                    quienLlama, physicalDeviceId, dispositivo.TenantId, persona.TenantId.Value);

                dispositivo.TenantId = persona.TenantId.Value;
            }

            dispositivo.AssignedPersonaId = persona.PersonaId;
            dispositivo.IsActive = true;
            dispositivo.LastSeen = ahora;
            dispositivo.Platform = platform ?? dispositivo.Platform;
            dispositivo.LastModified = DateTimeOffset.UtcNow;
            dispositivo.LastModifiedBy = actor;
        }

        persona.DeviceAssignedId = physicalDeviceId;
    }
}
