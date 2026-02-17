using MediatR;
using CalEngine.Application.Common;

namespace CalEngine.Application.Queries;

public record DownloadTemplateQuery(string ModelId) : IRequest<Result<byte[]>>;
