using MediatR;

namespace CleanArchitecture.Application.Features.Groups.Commands.DeleteGroup;

public record DeleteGroupCommand(Guid GroupId) : IRequest<DeleteGroupResult>;
