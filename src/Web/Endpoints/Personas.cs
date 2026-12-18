using CleanArchitecture.Application.Personas.Commands.CreatePersona;
using CleanArchitecture.Application.Personas.Commands.UpdatePersona;
using CleanArchitecture.Application.Personas.Commands.DeletePersona;
using CleanArchitecture.Application.Personas.Commands.LoginPersona;
using CleanArchitecture.Application.Personas.Commands.ResetPersonaPassword;
using CleanArchitecture.Application.Personas.Commands.ResetPersonaDevice;
using CleanArchitecture.Application.Personas.Commands.ResetPersonaEnrollment;
using CleanArchitecture.Application.Personas.Commands.CompletePersonaEnrollment;
using CleanArchitecture.Application.Personas.Queries.GetPersonas;
using CleanArchitecture.Application.Personas.Queries.GetPersonaById;
using CleanArchitecture.Application.Personas.Queries.GetPersonasSummary;
using CleanArchitecture.Application.Common.Exceptions;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Serialization;
using CleanArchitecture.Application.ActivationCodes;
using CleanArchitecture.Application.Personas.Commands.ActivatePersona;
using CleanArchitecture.Application.Personas.Commands.LoginWithPin;

namespace CleanArchitecture.Web.Endpoints;

public class Personas : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        // Public endpoints (no authentication required)
        app.MapGroup(this)
            .AllowAnonymous()
            .MapPost(LoginPersona, "login")
            .MapPost(ActivatePersona, "activate")
            .MapPost(LoginWithPin, "login-pin");

        // Protected endpoints (require authentication)
        app.MapGroup(this)
            .RequireAuthorization()
            .MapPost(CreatePersona, "")
            .MapGet(GetPersonas, "")
            .MapGet(GetPersonaById, "{id:guid}")
            .MapPut(UpdatePersona, "{id:guid}")
            .MapDelete(DeletePersona, "{id:guid}")
            .MapGet(GetPersonasSummary, "summary")
            .MapPost(ResetPassword, "{id:guid}/reset-password")
            .MapPost(ResetDevice, "{id:guid}/reset-device")
            .MapPost(ResetEnrollment, "{id:guid}/reset-enrollment")
            .MapPost(CompleteEnrollment, "{id:guid}/complete-enrollment")
            .MapPost(RegenerateActivationCode, "{id:guid}/activation-code/regenerate");
    }

    public async Task<IResult> CreatePersona(ISender sender, [FromBody] CreatePersonaCommand command)
    {
        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Created($"/api/personas/{result.PersonaId}", result);
        }

        return Results.BadRequest(new
        {
            title = "Error al crear persona",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> GetPersonas(
        ISender sender,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? searchTerm = null,
        [FromQuery] Guid? groupId = null,
        [FromQuery] Guid? employeeCategoryId = null,
        [FromQuery] bool? isActive = true,
        [FromQuery] bool? hasCredentials = null,
        [FromQuery] string? roleKey = null,
        [FromQuery] string? sortBy = "LastName",
        [FromQuery] string? sortDirection = "ASC",
        [FromQuery] Guid? tenantId = null)
    {
        try
        {
            var query = new GetPersonasQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                SearchTerm = searchTerm,
                GroupId = groupId,
                EmployeeCategoryId = employeeCategoryId,
                IsActive = isActive,
                HasCredentials = hasCredentials,
                RoleKey = roleKey,
                SortBy = sortBy,
                SortDirection = sortDirection,
                TenantId = tenantId
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (ForbiddenAccessException)
        {
            return Results.Forbid();
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Unauthorized();
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo personas",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetPersonaById(ISender sender, Guid id)
    {
        try
        {
            var query = new GetPersonaByIdQuery(id);
            var result = await sender.Send(query);

            return Results.Ok(result);
        }
        catch (NotFoundException)
        {
            return Results.NotFound(new
            {
                title = "Persona no encontrada",
                detail = $"La persona con ID {id} no existe",
                status = StatusCodes.Status404NotFound
            });
        }
        catch (ForbiddenAccessException)
        {
            return Results.Forbid();
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo persona",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> GetPersonasSummary(
        ISender sender,
        [FromQuery] Guid? groupId = null,
        [FromQuery] string? roleKey = null,
        [FromQuery] bool? hasCredentials = null,
        [FromQuery] bool? canMarkOwnAttendance = null,
        [FromQuery] bool onlyActive = true,
        [FromQuery] string? searchTerm = null,
        [FromQuery] int limit = 50,
        [FromQuery] Guid? tenantId = null)
    {
        try
        {
            var query = new GetPersonasSummaryQuery
            {
                GroupId = groupId,
                RoleKey = roleKey,
                HasCredentials = hasCredentials,
                CanMarkOwnAttendance = canMarkOwnAttendance,
                OnlyActive = onlyActive,
                SearchTerm = searchTerm,
                Limit = limit,
                TenantId = tenantId
            };

            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (ForbiddenAccessException)
        {
            return Results.Forbid();
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error obteniendo resumen de personas",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> UpdatePersona(ISender sender, Guid id, [FromBody] UpdatePersonaCommand command)
    {
        // Ensure the endpoint ID matches the command ID
        if (command.PersonaId != id)
        {
            return Results.BadRequest(new
            {
                title = "Error en la solicitud",
                detail = "El ID de la persona no coincide",
                status = StatusCodes.Status400BadRequest
            });
        }

        var result = await sender.Send(command);

        if (result.IsSuccess)
        {
            return Results.Ok(result.PersonaDetails);
        }

        return Results.BadRequest(new
        {
            title = "Error al actualizar persona",
            detail = result.ErrorMessage,
            status = StatusCodes.Status400BadRequest
        });
    }

    public async Task<IResult> DeletePersona(
        ISender sender,
        Guid id,
        [FromQuery] bool hardDelete = false)
    {
        try
        {
            var command = new DeletePersonaCommand
            {
                PersonaId = id,
                HardDelete = hardDelete
            };
            var result = await sender.Send(command);

            if (result.IsSuccess)
            {
                return Results.Ok(new
                {
                    succeeded = true,
                    personaId = result.PersonaId,
                    message = "Persona eliminada exitosamente"
                });
            }

            return Results.BadRequest(new
            {
                title = "Error al eliminar persona",
                detail = result.ErrorMessage,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error al eliminar persona",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> LoginPersona(ISender sender, [FromBody] LoginPersonaRequest request)
    {
        try
        {
            var command = new LoginPersonaCommand
            {
                Email = request.Email,
                Password = request.Password,
                PhysicalDeviceId = request.PhysicalDeviceId
            };

            var result = await sender.Send(command);

            if (result.Success)
            {
                return Results.Ok(result);
            }

            return Results.Json(new {
                success = false,
                errorMessage = result.ErrorMessage ?? "Credenciales inválidas"
            }, statusCode: 401);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error de autenticación",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> ResetPassword(
        ISender sender,
        Guid id,
        [FromBody] ResetPasswordRequest? request)
    {
        try
        {
            var command = new ResetPersonaPasswordCommand
            {
                PersonaId = id,
                NewPassword = request?.NewPassword,
                RequirePasswordChange = request?.RequirePasswordChange ?? true,
                Reason = request?.Reason
            };

            var result = await sender.Send(command);

            if (result.IsSuccess)
            {
                return Results.Ok(new
                {
                    succeeded = true,
                    personaId = result.PersonaId,
                    tempPassword = result.TempPassword,
                    message = "Contraseña reseteada exitosamente"
                });
            }

            return Results.BadRequest(new
            {
                title = "Error al resetear contraseña",
                detail = result.ErrorMessage,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error al resetear contraseña",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> ResetDevice(ISender sender, Guid id)
    {
        try
        {
            var command = new ResetPersonaDeviceCommand { PersonaId = id };
            var result = await sender.Send(command);

            if (result.IsSuccess)
            {
                return Results.Ok(new
                {
                    succeeded = true,
                    personaId = id,
                    previousDeviceId = result.PreviousDeviceId,
                    message = result.Message
                });
            }

            return Results.BadRequest(new
            {
                title = "Error al resetear dispositivo",
                detail = result.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error al resetear dispositivo",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> ResetEnrollment(
        ISender sender,
        Guid id,
        [FromBody] ResetEnrollmentRequest? request)
    {
        try
        {
            var command = new ResetPersonaEnrollmentCommand
            {
                PersonaId = id,
                ClearPhotos = request?.ClearPhotos ?? false
            };
            var result = await sender.Send(command);

            if (result.IsSuccess)
            {
                return Results.Ok(new
                {
                    succeeded = true,
                    personaId = result.PersonaId,
                    message = result.Message
                });
            }

            return Results.BadRequest(new
            {
                title = "Error al resetear enrollment",
                detail = result.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error al resetear enrollment",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    public async Task<IResult> CompleteEnrollment(
        ISender sender,
        Guid id,
        [FromBody] CompleteEnrollmentRequest request)
    {
        try
        {
            var command = new CompletePersonaEnrollmentCommand
            {
                PersonaId = id,
                PinCode = request.PinCode,
                EnrollmentMethod = request.EnrollmentMethod ?? "SELF",
                PhysicalDeviceId = request.PhysicalDeviceId,
                DeviceInfo = request.DeviceInfo != null
                    ? new DeviceInfoDto
                    {
                        Platform = request.DeviceInfo.Platform,
                        Version = request.DeviceInfo.Version
                    }
                    : null
            };

            var result = await sender.Send(command);

            if (result.Succeeded)
            {
                return Results.Ok(new
                {
                    succeeded = true,
                    personaId = result.PersonaId,
                    enrolledAt = result.EnrolledAt,
                    message = result.Message
                });
            }

            return Results.BadRequest(new
            {
                title = "Error al completar enrollment",
                detail = result.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                title = "Error al completar enrollment",
                detail = ex.Message,
                status = StatusCodes.Status400BadRequest
            });
        }
    }

    /// <summary>
    /// Mata el codigo anterior y emite uno nuevo. Spec seccion 3.
    /// Se usa seguido: se pierde el papel, se va alguien y entra otro.
    /// </summary>
    public static async Task<IResult> RegenerateActivationCode(ISender sender, Guid id)
    {
        var r = await sender.Send(new RegenerateActivationCodeCommand { PersonaId = id });

        return r.EsValido
            ? Results.Ok(new { codigo = r.Codigo, venceEl = r.VenceEl })
            : Results.BadRequest(new { error = new { code = "REGENERACION_RECHAZADA", message = r.Error } });
    }

    /// <summary>
    /// Activar con codigo + documento. ANONIMO: es la puerta de entrada de quien no tiene
    /// mail. Spec seccion 4.
    /// </summary>
    public static async Task<IResult> ActivatePersona(ISender sender, [FromBody] ActivatePersonaRequest request)
    {
        var r = await sender.Send(new ActivatePersonaCommand
        {
            Codigo = request.Codigo,
            Documento = request.Documento,
            PinCode = request.PinCode,
            PhysicalDeviceId = request.PhysicalDeviceId,
        });

        return r.Success
            ? Results.Ok(r)
            : Results.BadRequest(new { error = new { code = "ACTIVACION_INVALIDA", message = r.ErrorMessage } });
    }

    /// <summary>
    /// Volver a entrar con el PIN. ANONIMO.
    ///
    /// Sin esto, quien se activo con un codigo queda afuera una hora despues: el JWT dura
    /// 60 minutos, no hay refresh, y esa persona no tiene mail ni contrasena. Task 030.
    /// </summary>
    public static async Task<IResult> LoginWithPin(ISender sender, [FromBody] LoginWithPinRequest request)
    {
        var r = await sender.Send(new LoginWithPinCommand
        {
            Documento = request.Documento,
            PinCode = request.PinCode,
            PhysicalDeviceId = request.PhysicalDeviceId,
        });

        return r.Success
            ? Results.Ok(r)
            : Results.BadRequest(new { error = new { code = "PIN_INVALIDO", message = r.ErrorMessage } });
    }
}

// Request DTOs
public record LoginPersonaRequest
{
    public string Email { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string? PhysicalDeviceId { get; init; }
}

public record ResetPasswordRequest
{
    public string? NewPassword { get; init; }
    public bool RequirePasswordChange { get; init; } = true;
    public string? Reason { get; init; }
}

public record ResetEnrollmentRequest
{
    /// <summary>
    /// Si es true, también borra las fotos de perfil (ProfilePhotoUrl, ThumbnailUrl, PhotoFileHash)
    /// </summary>
    public bool ClearPhotos { get; init; } = false;
}

public record CompleteEnrollmentRequest
{
    /// <summary>
    /// ID de la persona (también se recibe en la URL)
    /// </summary>
    [JsonPropertyName("personId")]
    public Guid? PersonId { get; init; }

    /// <summary>
    /// PIN hasheado (hash(pin + deviceId)) desde el cliente móvil
    /// </summary>
    [JsonPropertyName("pinCode")]
    public string? PinCode { get; init; }

    /// <summary>
    /// Método de enrollment: SELF, SUPERVISOR, ADMIN
    /// </summary>
    [JsonPropertyName("enrollmentMethod")]
    public string? EnrollmentMethod { get; init; }

    /// <summary>
    /// Información del dispositivo
    /// </summary>
    [JsonPropertyName("deviceInfo")]
    public DeviceInfoRequest? DeviceInfo { get; init; }

    /// <summary>
    /// ID físico del dispositivo (para registro)
    /// </summary>
    [JsonPropertyName("physicalDeviceId")]
    public string? PhysicalDeviceId { get; init; }
}

public record DeviceInfoRequest
{
    [JsonPropertyName("platform")]
    public string? Platform { get; init; }

    [JsonPropertyName("version")]
    public string? Version { get; init; }

}

public record ActivatePersonaRequest
{
    public string? Codigo { get; init; }
    public string? Documento { get; init; }

    /// <summary>PIN hasheado (hash(pin + deviceId)) desde el cliente movil.</summary>
    public string? PinCode { get; init; }

    public string? PhysicalDeviceId { get; init; }
}

public record LoginWithPinRequest
{
    public string? Documento { get; init; }

    /// <summary>PIN hasheado (hash(pin + deviceId)) desde el cliente movil.</summary>
    public string? PinCode { get; init; }

    public string? PhysicalDeviceId { get; init; }
}
