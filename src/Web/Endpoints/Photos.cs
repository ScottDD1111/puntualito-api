using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Endpoints;

public class Photos : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        // Sigue SIN pedir el header Authorization, y es a proposito: el frontend carga las
        // fotos con <img src="..."> en seis componentes y un <img> no manda headers. La
        // autorizacion viaja EN la URL, firmada. Ver IFirmaDeFotos.
        //
        // Antes esto era anonimo de verdad: servia la cara de cualquier persona del sistema
        // a quien tuviera un path, sin chequear empresa ni sesion.
        var publicGroup = app.MapGroup("/api/photos");
        publicGroup.MapGet(GetPhoto, "{*photoPath}");

        // Otros endpoints con autorización
        var authGroup = app.MapGroup(this).RequireAuthorization();
        // ... otros endpoints
    }

    public async Task<IResult> GetPhoto(
        IPhotoStorageService photoStorageService,
        IFirmaDeFotos firma,
        IAppLogger logger,
        string photoPath,
        [FromQuery] long exp = 0,
        [FromQuery] string? sig = null)
    {
        try
        {
            logger.LogInformation("Serving photo: {PhotoPath}", typeof(Photos), photoPath);

            // Validar que el path no sea malicioso
            if (string.IsNullOrEmpty(photoPath) ||
                photoPath.Contains("..") ||
                photoPath.StartsWith("/") ||
                photoPath.StartsWith("\\"))
            {
                logger.LogWarning("Invalid photo path requested: {PhotoPath}", typeof(Photos), photoPath);
                return Results.BadRequest(new
                {
                    title = "Invalid path",
                    detail = "The requested photo path is invalid",
                    status = StatusCodes.Status400BadRequest
                });
            }

            // La firma ES la autorizacion. Se verifica DESPUES de la guarda de path para
            // que un path malicioso no llegue ni a compararse, y ANTES de tocar el disco.
            if (!firma.EsValida(photoPath, exp, sig ?? string.Empty))
            {
                logger.LogWarning("Photo requested with an invalid or expired signature: {PhotoPath}",
                    typeof(Photos), photoPath);

                // 404 y no 403: una firma invalida no tiene por que revelar si la foto
                // existe. Mismo criterio que el resto de los recursos ajenos.
                return Results.NotFound(new
                {
                    title = "Photo not found",
                    detail = "The requested photo was not found",
                    status = StatusCodes.Status404NotFound
                });
            }

            // Obtener el stream de la foto usando IPhotoStorageService
            var photoStream = await photoStorageService.GetPhotoAsync(photoPath);

            // Determinar content type según extensión
            var contentType = GetContentType(photoPath);

            logger.LogInformation("Photo served successfully: {PhotoPath}", typeof(Photos), photoPath);

            // Retornar el archivo con headers apropiados
            return Results.File(
                photoStream,
                contentType,
                enableRangeProcessing: true);
        }
        catch (FileNotFoundException)
        {
            logger.LogWarning("Photo not found: {PhotoPath}", typeof(Photos), photoPath);
            return Results.NotFound(new
            {
                title = "Photo not found",
                detail = $"The requested photo '{photoPath}' was not found",
                status = StatusCodes.Status404NotFound
            });
        }
        catch (UnauthorizedAccessException)
        {
            logger.LogWarning("Unauthorized access to photo: {PhotoPath}", typeof(Photos), photoPath);
            return Results.Forbid();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error serving photo: {PhotoPath}", typeof(Photos), photoPath);
            return Results.Problem(
                title: "Error serving photo",
                detail: "An internal error occurred while retrieving the photo",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    private static string GetContentType(string photoPath)
    {
        var extension = Path.GetExtension(photoPath).ToLowerInvariant();

        return extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };
    }
}
