namespace CleanArchitecture.Application.Common.Settings;

public class AwsEmailSettings
{
    public required string SmtpHost { get; set; }
    public required int SmtpPort { get; set; }
    public required string SmtpUser { get; set; }
    public required string SmtpPass { get; set; }
    public required string SenderEmail { get; set; }
    public required string SenderName { get; set; }
}
