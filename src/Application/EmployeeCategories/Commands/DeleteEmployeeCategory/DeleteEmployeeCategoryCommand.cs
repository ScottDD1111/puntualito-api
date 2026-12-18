using MediatR;

namespace CleanArchitecture.Application.EmployeeCategories.Commands.DeleteEmployeeCategory;

public class DeleteEmployeeCategoryCommand : IRequest<EmployeeCategoryResult>
{
    public Guid EmployeeCategoryId { get; set; }
}
