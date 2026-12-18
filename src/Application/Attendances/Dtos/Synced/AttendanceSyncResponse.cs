using CleanArchitecture.Application.Personas.Dtos;

public class AttendanceSyncResponse
{
    // MEJORA 3: Descarga optimizada
    public List<AttendanceDownloadDto> NewAttendances { get; set; } = new();
    public List<AttendanceDownloadDto> UpdatedAttendances { get; set; } = new();
    public List<Guid> DeletedAttendanceIds { get; set; } = new();

    public List<SyncResultDto> UploadResults { get; set; } = new();
    public DateTime ServerTimestamp { get; set; }

    // Métricas para Flutter
    public SyncMetricsDto Metrics { get; set; } = new();

    // Approval notifications - tell mobile app about approved/rejected attendances
    public List<ApprovalNotificationDto> ApprovalNotifications { get; set; } = new();

    // Updated schedule assignments (if changed since last sync)
    public List<MyScheduleAssignmentDto> ScheduleAssignments { get; set; } = new();
    public bool ScheduleChanged { get; set; } = false;
}

public class ApprovalNotificationDto
{
    public Guid AttendanceId { get; set; }
    public int Status { get; set; } // 7=Approved, 8=Rejected
    public string StatusName { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public int AttendanceType { get; set; }
    public string? ApprovalNotes { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? ApprovedByName { get; set; }
}
