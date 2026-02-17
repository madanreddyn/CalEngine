using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;

namespace CalEngine.Application.Commands;

public record CreateJobCommand(
    string ModelId,
    byte[] FileContent,
    string? FileName,
    string? ReferenceNumber = null,
    Dictionary<string, object>? Metadata = null
) : IRequest<Result<JobResultDto>>;
