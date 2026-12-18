using MediatR;

namespace CleanArchitecture.Application.ShiftTemplates.Commands.DeleteShiftTemplate;

public class DeleteShiftTemplateCommand : IRequest<DeleteShiftTemplateResult>
{
    public Guid ShiftTemplateId { get; set; }
}

public class DeleteShiftTemplateResult
{
    public bool IsSuccess { get; }
    public string ErrorMessage { get; }

    private DeleteShiftTemplateResult(bool isSuccess, string errorMessage)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
    }

    public static DeleteShiftTemplateResult Success()
    {
        return new DeleteShiftTemplateResult(true, string.Empty);
    }

    public static DeleteShiftTemplateResult Failure(string errorMessage)
    {
        return new DeleteShiftTemplateResult(false, errorMessage);
    }
}
