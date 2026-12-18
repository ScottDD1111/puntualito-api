namespace CleanArchitecture.Domain.Enums;

public enum EventType
{
    Business = 0,        // Acciones de negocio (MARK_ATTENDANCE, CREATE_PERSON)
    System = 1,          // Operaciones de sistema (SYNC_DEVICE, BACKUP)
    Security = 2,        // Eventos de seguridad (PERMISSION_CHANGE)
    Authentication = 3   // Login/logout específicamente
}
