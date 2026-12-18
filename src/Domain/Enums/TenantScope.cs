namespace CleanArchitecture.Domain.Enums;

public enum TenantScope
{
    Self = 0,     // Solo sobre sí mismo
    Group = 1,    // Sobre su grupo/equipo
    Tenant = 2,   // Sobre todo el tenant
    Global = 3    // Sobre todo el sistema
}
