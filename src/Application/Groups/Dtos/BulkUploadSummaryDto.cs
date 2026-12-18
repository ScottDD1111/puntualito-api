namespace CleanArchitecture.Application.Groups.Dtos;

public class BulkUploadSummaryDto
{
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public int TotalPhotos { get; set; }
    public int SuccessfulUploads { get; set; }
    public int FailedUploads { get; set; }
    public DateTime ProcessedAt { get; set; }
    public List<PhotoUploadResultDto> Results { get; set; } = [];
}
