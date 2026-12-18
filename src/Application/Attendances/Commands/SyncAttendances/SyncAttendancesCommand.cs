public class SyncAttendancesCommand : IRequest<AttendanceSyncResponse>
{
    public Guid UserId { get; set; }
    public AttendanceSyncRequest Request { get; set; } = new();
}
