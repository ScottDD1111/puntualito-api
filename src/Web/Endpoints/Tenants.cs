// src/Web/Endpoints/Tenants.cs
using CleanArchitecture.Application.Tenants.Commands.AplicarUbicacion;
using CleanArchitecture.Application.Tenants.Commands.CreateTenant;
using CleanArchitecture.Application.Tenants.Commands.UpdateBiometricSettings;
using CleanArchitecture.Application.Tenants.Commands.UpdateGeolocationSettings;
using CleanArchitecture.Application.Tenants.Commands.UpdateModeSettings;
using CleanArchitecture.Application.Tenants.Queries.GetBiometricSettings;
using CleanArchitecture.Application.Tenants.Queries.GetGeolocationSettings;
using CleanArchitecture.Application.Tenants.Queries.GetModeSettings;
using CleanArchitecture.Application.Features.Tenants.Queries.GetTenants;
using CleanArchitecture.Application.Features.Tenants.Queries.GetTenantById;
using Microsoft.AspNetCore.Mvc;
using CleanArchitecture.Application.Features.Tenants.Commands.UpdateTenant;
using CleanArchitecture.Application.Tenants.Dtos;
using CleanArchitecture.Application.Tenants.Queries.GetMyTenantFeatures;
using CleanArchitecture.Application.Tenants.Commands.UpdateTenantFeatures;
using CleanArchitecture.Application.Tenants.Commands.ImportarPersonas;
using CleanArchitecture.Application.ActivationCodes;
using CleanArchitecture.Application.Tenants.Queries.GetImportTemplate;
using CleanArchitecture.Application.Common.Exceptions;

namespace CleanArchitecture.Web.Endpoints;

public class Tenants : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        var group = app.MapGroup(this);

        // Crear una empresa es una operacion de plataforma: exige SUPER_ADMIN.
        //
        // Era AllowAnonymous ("endpoint publico para crear tenant"), asi que cualquiera
        // podia crear una empresa en el sistema sin autenticarse. Se verifico que NADIE
        // usara ese camino: el unico llamador es la pantalla de SUPER_ADMIN del frontend,
        // el movil no crea empresas y el simulador tampoco.
        group.RequireAuthorization()
             .MapPost(CreateTenant);

        // ============================================
        // NUEVOS ENDPOINTS - Listado y detalle
        // ============================================

        group.RequireAuthorization()
             .MapGet(GetTenants);

        group.RequireAuthorization()
             .MapGet("{id:guid}", GetTenantById);

        // ============================================
        // Endpoints de configuraciones biom�tricas
        // ============================================

        group.RequireAuthorization()
             .MapGet("{tenantId:guid}/biometric-settings", GetBiometricSettings);

        group.RequireAuthorization()
             .MapPut("{tenantId:guid}/biometric-settings", UpdateBiometricSettings);

        // ============================================
        // Endpoints de configuraciones de geolocalizaci�n
        // ============================================

        group.RequireAuthorization()
             .MapGet("{tenantId:guid}/geolocation-settings", GetGeolocationSettings);

        group.RequireAuthorization()
             .MapPut("{tenantId:guid}/geolocation-settings", UpdateGeolocationSettings);

        // ============================================
        // Endpoints de configuraciones de modos
        // ============================================

        group.RequireAuthorization()
             .MapGet("{tenantId:guid}/mode-settings", GetAllModeSettings);

        group.RequireAuthorization()
             .MapGet("{tenantId:guid}/mode-settings/{modeKey}", GetModeSettings);

        group.RequireAuthorization()
             .MapPut("{tenantId:guid}/mode-settings/{modeKey}", UpdateModeSettings);

        group.RequireAuthorization()
            .MapPut(UpdateTenant, "{id}");

        // Refrescar los feature flags sin volver a loguearse.
        group.RequireAuthorization()
             .MapGet("me/features", GetMyFeatures);

        // Prender y apagar feature flags. Solo SUPER_ADMIN (lo valida el handler).
        group.RequireAuthorization()
             .MapPut("{tenantId:guid}/features", UpdateFeatures);

        // ============================================
        // Puesta en marcha: importar la planilla
        // specs/puesta-en-marcha/design.md
        // ============================================

        group.RequireAuthorization()
             .MapPost("{tenantId:guid}/import/preview", PreviewImport)
             .DisableAntiforgery();

        group.RequireAuthorization()
             .MapPost("{tenantId:guid}/import/confirm", ConfirmImport)
             .DisableAntiforgery();

        group.RequireAuthorization()
             .MapGet("{tenantId:guid}/activation-codes", GetActivationCodes);

        group.RequireAuthorization()
             .MapGet("{tenantId:guid}/import/template", GetImportTemplate);

        // Donde queda la empresa: un punto y un radio para todo el tenant.
        // Los grupos sin sede propia lo heredan. specs/ubicacion-de-la-empresa/design.md
        group.RequireAuthorization()
             .MapPost("{tenantId:guid}/location", AplicarUbicacion);

    }

    // ============================================
    // NUEVOS HANDLERS
    // ============================================

    public async Task<IResult> UpdateFeatures(
        ISender sender,
        Guid tenantId,
        [FromBody] UpdateTenantFeaturesCommand command)
    {
        // El tenantId manda el de la ruta, no el del body: evita que un body con otro id
        // haga pensar que se modifico una empresa distinta a la de la URL.
        var result = await sender.Send(command with { TenantId = tenantId });

        return result.IsSuccess
            ? Results.Ok(result)
            : Results.Json(result, statusCode: StatusCodes.Status409Conflict);
    }

    /// <summary>Fija la ubicacion de la empresa. El tenantId de la ruta manda.</summary>
    public async Task<IResult> AplicarUbicacion(
        ISender sender,
        Guid tenantId,
        [FromBody] AplicarUbicacionCommand command)
    {
        var result = await sender.Send(command with { TenantId = tenantId });

        return result.EsValida
            ? Results.Ok(result)
            : Results.BadRequest(new { error = new { code = "UBICACION_RECHAZADA", message = result.Error } });
    }

    public async Task<IResult> GetMyFeatures(ISender sender)
    {
        var features = await sender.Send(new GetMyTenantFeaturesQuery());
        return Results.Ok(features);
    }

    public async Task<IResult> GetTenants(ISender sender, [AsParameters] GetTenantsQuery query)
    {
        try
        {
            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Unauthorized();
        }
        catch (ForbiddenAccessException ex)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                detail: ex.Message);
        }
        catch (Exception ex)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "Internal Server Error",
                detail: ex.Message);
        }
    }

    public async Task<IResult> GetTenantById(ISender sender, Guid id)
    {
        try
        {
            var query = new GetTenantByIdQuery { TenantId = id };
            var result = await sender.Send(query);
            return Results.Ok(result);
        }
        catch (NotFoundException ex)
        {
            return Results.NotFound(new { Message = ex.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Unauthorized();
        }
        catch (ForbiddenAccessException ex)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                detail: ex.Message);
        }
        catch (Exception ex)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "Internal Server Error",
                detail: ex.Message);
        }
    }

    // ============================================
    // HANDLERS EXISTENTES
    // ============================================

    public async Task<IResult> CreateTenant(ISender sender, [FromBody] CreateTenantCommand command)
    {
        try
        {
            var result = await sender.Send(command);

            if (!result.IsSuccess)
            {
                return Results.BadRequest(new
                {
                    success = false,
                    message = result.Message,
                    errors = result.ValidationErrors
                });
            }

            return Results.Created($"/api/tenants/{result.TenantId}", result);
        }
        catch (FluentValidation.ValidationException ex)
        {
            return Results.BadRequest(new
            {
                success = false,
                message = "Error de validación",
                errors = ex.Errors.Select(e => new { field = e.PropertyName, error = e.ErrorMessage })
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new
            {
                success = false,
                message = ex.Message,
                innerError = ex.InnerException?.Message,
                exceptionType = ex.GetType().Name
            });
        }
    }

    public async Task<IResult> GetBiometricSettings(ISender sender, Guid tenantId)
    {
        var query = new GetTenantBiometricSettingsQuery(tenantId);
        var result = await sender.Send(query);

        if (!result.IsSuccess)
        {
            return Results.BadRequest(new { Message = result.Message });
        }

        return Results.Ok(result.Settings);
    }

    public async Task<IResult> UpdateBiometricSettings(
        ISender sender,
        Guid tenantId,
        [FromBody] UpdateTenantBiometricSettingsCommand request)
    {
        var command = request with { TenantId = tenantId };
        var result = await sender.Send(command);

        if (!result.IsSuccess)
        {
            return Results.BadRequest(new { Message = result.Message });
        }

        return Results.Ok(result);
    }

    public async Task<IResult> GetGeolocationSettings(ISender sender, Guid tenantId)
    {
        var query = new GetTenantGeolocationSettingsQuery(tenantId);
        var result = await sender.Send(query);

        if (!result.IsSuccess)
        {
            return Results.BadRequest(new { Message = result.Message });
        }

        return Results.Ok(result.Settings);
    }

    public async Task<IResult> UpdateGeolocationSettings(
        ISender sender,
        Guid tenantId,
        [FromBody] UpdateTenantGeolocationSettingsCommand request)
    {
        var command = request with { TenantId = tenantId };
        var result = await sender.Send(command);

        if (!result.IsSuccess)
        {
            return Results.BadRequest(new { Message = result.Message });
        }

        return Results.Ok(result);
    }

    public async Task<IResult> GetAllModeSettings(ISender sender, Guid tenantId)
    {
        var query = new GetTenantModeSettingsQuery(tenantId);
        var result = await sender.Send(query);

        if (!result.IsSuccess)
        {
            return Results.BadRequest(new { Message = result.Message });
        }

        return Results.Ok(result.ModeSettings);
    }

    public async Task<IResult> GetModeSettings(ISender sender, Guid tenantId, string modeKey)
    {
        var query = new GetTenantModeSettingQuery(tenantId, modeKey);
        var result = await sender.Send(query);

        if (!result.IsSuccess)
        {
            return Results.BadRequest(new { Message = result.Message });
        }

        return Results.Ok(result.ModeSetting);
    }

    public async Task<IResult> UpdateModeSettings(
        ISender sender,
        Guid tenantId,
        string modeKey,
        [FromBody] UpdateModeSpecificSettingsCommand request)
    {
        var command = request with { TenantId = tenantId, ModeKey = modeKey };
        var result = await sender.Send(command);

        if (!result.IsSuccess)
        {
            return Results.BadRequest(new { Message = result.Message });
        }

        return Results.Ok(result);
    }


    public async Task<IResult> UpdateTenant(
    ISender sender,
    Guid id,
    UpdateTenantDto dto)
    {
        var command = new UpdateTenantCommand
        {
            TenantId = id,
            Data = dto
        };

        await sender.Send(command);
        return Results.NoContent();
    }

    /// <summary>
    /// Analiza la planilla sin escribir nada. Spec seccion 2.
    /// </summary>
    // El tenantId se declara aunque el handler no lo use: el tenant real sale del JWT.
    // Sin el parametro, NSwag genera el spec desde la FIRMA y no desde la ruta, y emitia
    // /api/tenants/import/preview sin el segmento: cualquier cliente generado desde ese
    // spec pegaba 404 contra las cuatro rutas de Puesta en marcha.
    public static async Task<IResult> PreviewImport(
        ISender sender, [FromRoute] Guid tenantId, IFormFile file)
    {
        var contenido = await LeerPlanillaAsync(file);
        if (contenido.Error is not null)
        {
            return Results.BadRequest(new { error = new { code = "ARCHIVO_INVALIDO", message = contenido.Error } });
        }

        var resultado = await sender.Send(new PreviewImportCommand { Contenido = contenido.Bytes! });

        return resultado.EsValida
            ? Results.Ok(resultado)
            : Results.BadRequest(new { error = new { code = "PLANILLA_INVALIDA", message = resultado.Error } });
    }

    /// <summary>
    /// Escribe lo que el preview mostro. Spec seccion 2.
    /// </summary>
    public static async Task<IResult> ConfirmImport(
        ISender sender, [FromRoute] Guid tenantId, IFormFile file, [FromForm] string token)
    {
        var contenido = await LeerPlanillaAsync(file);
        if (contenido.Error is not null)
        {
            return Results.BadRequest(new { error = new { code = "ARCHIVO_INVALIDO", message = contenido.Error } });
        }

        var resultado = await sender.Send(new ConfirmImportCommand
        {
            Contenido = contenido.Bytes!,
            TokenDeConfirmacion = token,
        });

        return resultado.EsValida
            ? Results.Ok(resultado)
            : Results.BadRequest(new { error = new { code = "IMPORTACION_RECHAZADA", message = resultado.Error } });
    }

    /// <summary>La lista para imprimir y repartir. Spec seccion 3.</summary>
    public static async Task<IResult> GetActivationCodes(ISender sender, [FromRoute] Guid tenantId)
        => Results.Ok(await sender.Send(new GetActivationCodesQuery()));

    /// <summary>La planilla modelo que descarga el cliente. Spec seccion 1.</summary>
    public static async Task<IResult> GetImportTemplate(ISender sender, [FromRoute] Guid tenantId)
    {
        var archivo = await sender.Send(new GetImportTemplateQuery());

        return Results.File(
            archivo,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "puntualito-personas.xlsx");
    }

    private const long LimiteDePlanillaEnBytes = 10 * 1024 * 1024;

    /// <summary>
    /// Solo .xlsx. El endpoint viejo decia aceptar .xls y .csv, pero ClosedXML no los lee:
    /// explotaban adentro del parser y salian como un error generico que no ayudaba a nadie.
    /// </summary>
    private static async Task<(byte[]? Bytes, string? Error)> LeerPlanillaAsync(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            return (null, "Falta el archivo.");
        }

        if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return (null, "El archivo tiene que ser un Excel (.xlsx).");
        }

        if (file.Length > LimiteDePlanillaEnBytes)
        {
            return (null, $"El archivo supera el limite de {LimiteDePlanillaEnBytes / 1024 / 1024} MB.");
        }

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        return (ms.ToArray(), null);
    }
}
