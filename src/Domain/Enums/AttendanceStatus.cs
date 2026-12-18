namespace CleanArchitecture.Domain.Enums;

public enum AttendanceStatus
{
    Pending = 1,
    Synced = 2,
    Flagged = 3,
    PendingReview = 4,
    Cancelled = 5,
    PendingApproval = 6,  // Fuera de horario, espera aprobación de Director/Admin
    Approved = 7,          // Aprobada por Director/Admin
    Rejected = 8           // Rechazada por Director/Admin
}
