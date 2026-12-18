namespace CleanArchitecture.Application.ShiftTemplates;

public class ShiftTemplateDto
{
    public Guid ShiftTemplateId { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int ExitToleranceMinutes { get; set; }
    public int EntryToleranceMinutes { get; set; }
    public int BreakMinutes { get; set; }
    public bool IsFlexible { get; set; }
    public decimal? MinHoursRequired { get; set; }
    public decimal RateMultiplier { get; set; } = 1.0m;
    public bool IsActive { get; set; }
    public string? Color { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset Created { get; set; }
    public DateTimeOffset LastModified { get; set; }
}

public class ShiftTemplateResult
{
    public bool IsSuccess { get; }
    public string ErrorMessage { get; }
    public Guid? ShiftTemplateId { get; }
    public ShiftTemplateDto? ShiftTemplate { get; }

    private ShiftTemplateResult(bool isSuccess, string errorMessage, Guid? shiftTemplateId, ShiftTemplateDto? shiftTemplate)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
        ShiftTemplateId = shiftTemplateId;
        ShiftTemplate = shiftTemplate;
    }

    public static ShiftTemplateResult Success(Guid shiftTemplateId, ShiftTemplateDto shiftTemplate)
    {
        return new ShiftTemplateResult(true, string.Empty, shiftTemplateId, shiftTemplate);
    }

    public static ShiftTemplateResult Failure(string errorMessage)
    {
        return new ShiftTemplateResult(false, errorMessage, null, null);
    }
}
