namespace CleanArchitecture.Application.Common.Attributes;

/// <summary>
/// Marca un command para que NO sea auditado automáticamente
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public class NoAuditAttribute : Attribute
{
}
