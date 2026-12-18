namespace CleanArchitecture.Application.Common.Interfaces;

public interface IUser
{
    string? PersonaId { get; }
    string? Name { get; }
    string? Email { get; }
}
