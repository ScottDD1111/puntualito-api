public class SyncMetricsDto
{
    public int TotalUploaded { get; set; }
    public int SuccessfulUploads { get; set; }
    public int FailedUploads { get; set; }
    public int DuplicateUploads { get; set; }
    public int NewDownloaded { get; set; }
    public int UpdatedDownloaded { get; set; }
    public int DeletedDownloaded { get; set; }
}
