using MediatR;

namespace CleanArchitecture.Application.EmployeeCategories.Commands.CreateEmployeeCategory;

public class CreateEmployeeCategoryCommand : IRequest<EmployeeCategoryResult>
{
    public Guid? TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int Level { get; set; } = 1;
    public string? Color { get; set; }
}
