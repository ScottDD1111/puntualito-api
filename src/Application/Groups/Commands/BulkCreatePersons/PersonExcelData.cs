namespace CleanArchitecture.Application.Features.Groups.Commands.BulkCreatePersons;

/// <summary>
/// Una fila de la planilla, ya leida. La lectura vive en
/// <see cref="CleanArchitecture.Application.Common.Planillas.PlanillaDePersonas"/>.
///
/// La columna Password se ELIMINO: choca con el modelo de activacion por codigo + PIN.
/// Nadie deberia escribir contrasenas en una planilla que circula por mail y queda en la
/// carpeta de Descargas de media empresa. Spec: specs/puesta-en-marcha/design.md seccion 1.
/// </summary>
public class PersonExcelData
{
    public string DocumentNumber { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Position { get; set; } = string.Empty;
    public string? Email { get; set; }

    /// <summary>Nombre del grupo tal como vino en la planilla. Si no existe, se crea.</summary>
    public string Grupo { get; set; } = string.Empty;

    public decimal? TarifaPorHora { get; set; }

    /// <summary>Fila del Excel de la que salio. Para poder reportar problemas por fila.</summary>
    public int NumeroDeFila { get; set; }

    public bool ShouldCreateUser => !string.IsNullOrWhiteSpace(Email);
    public bool HasValidUserData => !string.IsNullOrWhiteSpace(Email);
}
