using MediatR;

namespace CleanArchitecture.Application.EmployeeCategories.Commands.UpdateEmployeeCategory;

public class UpdateEmployeeCategoryCommand : IRequest<EmployeeCategoryResult>
{
    public Guid EmployeeCategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int Level { get; set; } = 1;
    public string? Color { get; set; }
    public bool IsActive { get; set; } = true;
}
