using CleanArchitecture.Application.Common.Models;
using MediatR;

namespace CleanArchitecture.Application.Features.Groups.Commands.BulkCreatePersons;

public class BulkCreatePersonsCommand : IRequest<BulkCreatePersonsResult>
{
    public FileUpload ExcelFile { get; set; } = null!;
    public bool OverwriteExisting { get; set; }
}
