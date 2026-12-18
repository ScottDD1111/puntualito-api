namespace CleanArchitecture.Application.EmployeeCategories;

public class EmployeeCategoryDto
{
    public Guid EmployeeCategoryId { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int Level { get; set; }
    public string? Color { get; set; }
    public bool IsActive { get; set; }
    public int PersonasCount { get; set; }
    public int HourlyRatesCount { get; set; }
    public DateTimeOffset Created { get; set; }
    public DateTimeOffset LastModified { get; set; }
}

public class EmployeeCategoryResult
{
    public bool IsSuccess { get; }
    public string ErrorMessage { get; }
    public Guid? EmployeeCategoryId { get; }
    public EmployeeCategoryDto? EmployeeCategory { get; }

    private EmployeeCategoryResult(bool isSuccess, string errorMessage, Guid? employeeCategoryId, EmployeeCategoryDto? employeeCategory)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
        EmployeeCategoryId = employeeCategoryId;
        EmployeeCategory = employeeCategory;
    }

    public static EmployeeCategoryResult Success(Guid employeeCategoryId, EmployeeCategoryDto employeeCategory) =>
        new(true, string.Empty, employeeCategoryId, employeeCategory);

    public static EmployeeCategoryResult Failure(string errorMessage) =>
        new(false, errorMessage, null, null);
}

/// <summary>
/// Simplified DTO for dropdowns and selectors.
/// </summary>
public class EmployeeCategorySelectDto
{
    public Guid EmployeeCategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public int Level { get; set; }
    public string? Color { get; set; }
}
