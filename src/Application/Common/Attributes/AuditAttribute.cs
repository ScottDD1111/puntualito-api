using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Common.Attributes;

/// <summary>
/// Personaliza el logging de auditoría para un command
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public class AuditAttribute : Attribute
{
    public LogLevel LogLevel { get; set; } = LogLevel.Info;
    public EventType EventType { get; set; } = EventType.Business;
    public string? EntityType { get; set; }
}
