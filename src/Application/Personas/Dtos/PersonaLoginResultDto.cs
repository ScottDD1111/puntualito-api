using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Personas.Dtos;

/// <summary>
/// Result DTO for persona login operation.
/// </summary>
public class PersonaLoginResultDto
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public string? Token { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public PersonaAuthDto? Persona { get; set; }
}

/// <summary>
/// DTO with persona information returned after authentication.
/// </summary>
public class PersonaAuthDto
{
    public Guid PersonaId { get; set; }
    public Guid? TenantId { get; set; }
    public string? TenantName { get; set; }
    public string? TenantSlug { get; set; }

    // Personal
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }

    /// <summary>
    /// El documento. Va en el payload porque es el dato con el que la persona vuelve a
    /// entrar: /api/personas/login-pin pide documento + PIN, y lo busca contra
    /// DocumentNumber. Sin esto el movil no tiene de donde sacarlo —no lo recibe en ningun
    /// lado— y terminaba mandando el MAIL como documento, asi que cualquiera que viniera de
    /// la planilla con mail quedaba sin poder reingresar despues de activarse.
    /// </summary>
    public string? DocumentNumber { get; set; }
    public string? ProfilePhotoUrl { get; set; }
    public string? ThumbnailUrl { get; set; }

    // Roles
    public string PrimaryRoleKey { get; set; } = string.Empty;
    public string PrimaryRoleName { get; set; } = string.Empty;
    public List<string> ActiveRoles { get; set; } = new();

    // Group (for workers)
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }
    public string? GroupModeKey { get; set; }

    // Assigned Groups (for directors/leaders)
    public List<AssignedGroupDto> AssignedGroups { get; set; } = new();

    // Access Control
    public bool CanMarkOwnAttendance { get; set; }
    public bool HasMobileAccess { get; set; }
    public EnrollmentStatus EnrollmentStatus { get; set; }

    // Localization
    public string Locale { get; set; } = "es-AR";
    public string Timezone { get; set; } = "America/Argentina/Buenos_Aires";

    /// <summary>
    /// La zona horaria de la EMPRESA (Tenants.Timezone, IANA). Es la que hay que usar para
    /// mostrar cualquier timestamp: la DB guarda todo en UTC y el unico huso con el que esos
    /// instantes significan algo para quien mira la pantalla es el de la empresa.
    ///
    /// Existe aparte de Timezone, que es la columna de la persona, porque esa columna no la
    /// mantiene nadie: hoy las 18 personas de la base dicen America/Argentina/Buenos_Aires,
    /// incluidas las seis de un tenant en Europe/Madrid. Leer Timezone para formatear daba
    /// la hora de otro pais sin tirar ningun error.
    /// </summary>
    public string? TenantTimezone { get; set; }

    // Tenant Configuration (for mobile apps)
    public TenantConfigDto? TenantConfig { get; set; }

    // Schedule Assignments (for attendance validation)
    public List<MyScheduleAssignmentDto> ScheduleAssignments { get; set; } = new();

    // All active locations for the worker's group
    public List<GroupLocationLoginDto> GroupLocations { get; set; } = new();

    // Device binding status: "NONE" (no device registered), "MATCH" (correct device), "MISMATCH" (different device)
    public string DeviceStatus { get; set; } = "NONE";
}

/// <summary>
/// Tenant configuration for mobile apps.
/// </summary>
/// <summary>
/// Los 7 feature flags de la empresa, tal como los consume el cliente.
///
/// Contrato CONGELADO: docs/07-contrato-feature-flags.md (carpeta padre). Los nombres de
/// estas propiedades definen las claves JSON (camelCase, sin el sufijo "Enabled" de las
/// columnas). Renombrar una rompe al frontend y al movil en silencio: no tirarian error,
/// leerian undefined y caerian a su default. Hay un test que verifica los 7 nombres
/// literales justamente para que eso no pase inadvertido.
/// </summary>
public class TenantFeaturesDto
{
    public bool LaborCosts { get; set; }
    public bool FacialRecognition { get; set; }
    public bool SupervisorMode { get; set; }
    public bool BiometricDevices { get; set; }
    public bool OvertimeApprovalWorkflow { get; set; }
    public bool DirectorRole { get; set; }
    public bool PublicApi { get; set; }

    /// <summary>
    /// Mapea desde la entidad. Es el UNICO lugar donde se traduce columna -> clave, para
    /// que el login, el detalle de tenant y GET /tenants/me/features no puedan divergir.
    /// </summary>
    public static TenantFeaturesDto From(Domain.Entities.Tenant tenant) => new()
    {
        LaborCosts = tenant.LaborCostsEnabled,
        FacialRecognition = tenant.FacialRecognitionEnabled,
        SupervisorMode = tenant.SupervisorModeEnabled,
        BiometricDevices = tenant.BiometricDevicesEnabled,
        OvertimeApprovalWorkflow = tenant.OvertimeApprovalWorkflowEnabled,
        DirectorRole = tenant.DirectorRoleEnabled,
        PublicApi = tenant.PublicApiEnabled
    };

    /// <summary>
    /// Defaults de v1, para cuando no hay tenant (un SUPER_ADMIN, por ejemplo). El objeto
    /// se emite SIEMPRE, nunca null: el contrato dice que el cliente puede confiar en que
    /// esta ahi.
    /// </summary>
    public static TenantFeaturesDto V1Defaults() => new() { LaborCosts = true };
}

public class TenantConfigDto
{
    public bool RequiresFaceRecognition { get; set; }
    public bool RequiresGeolocation { get; set; }
    public bool AllowsOfflineMode { get; set; }
    public int MaxOfflineHours { get; set; }
    public string? LogoUrl { get; set; }
    public string? PrimaryColor { get; set; }
    public DefaultLocationDto? DefaultLocation { get; set; }

    /// <summary>
    /// Los feature flags de la empresa. Nunca null.
    /// </summary>
    public TenantFeaturesDto Features { get; set; } = new();
}

/// <summary>
/// Default location for attendance marking.
/// </summary>
public class DefaultLocationDto
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int RadiusMeters { get; set; }
}

/// <summary>
/// Group location for multi-location attendance validation.
/// </summary>
public class GroupLocationLoginDto
{
    public Guid LocationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int RadiusMeters { get; set; }
    public bool IsDefault { get; set; }
}
