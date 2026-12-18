public class CreateGroupTypeDefinitionResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public Guid? GroupTypeDefinitionId { get; set; }
    public GroupTypeDefinitionDto? GroupTypeDefinition { get; set; }

    public static CreateGroupTypeDefinitionResult Success(Guid id, GroupTypeDefinitionDto dto)
        => new() { IsSuccess = true, Message = "Tipo de grupo creado exitosamente", GroupTypeDefinitionId = id, GroupTypeDefinition = dto };

    public static CreateGroupTypeDefinitionResult Failure(string message)
        => new() { IsSuccess = false, Message = message };
}
