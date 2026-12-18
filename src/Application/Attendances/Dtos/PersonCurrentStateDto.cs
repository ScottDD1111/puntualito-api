public class PersonCurrentStateDto
{
    public Guid PersonId { get; set; }
    public string PersonName { get; set; } = string.Empty;
    public string PersonDocumentNumber { get; set; } = string.Empty;
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string CurrentState { get; set; } = string.Empty;
    public DateTime LastUpdate { get; set; }
    public int SessionCount { get; set; }
    public int TotalWorkedMinutes { get; set; }
    public DateTime? LastCheckInTime { get; set; }
    public DateTime? LastCheckOutTime { get; set; }
    public DateOnly WorkDate { get; set; }
}
