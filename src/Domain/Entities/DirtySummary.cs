namespace CleanArchitecture.Domain.Entities;

public class DirtySummary
{
    public Guid DirtySummaryId { get; set; }
    public Guid PersonaId { get; set; }
    public DateOnly WorkDate { get; set; }
    public DateTime CreatedAt { get; set; }
}
