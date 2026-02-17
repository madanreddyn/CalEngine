using MediatR;
using CalEngine.Application.Common;

namespace CalEngine.Application.Queries;

public record DownloadJobOutputQuery(string ReferenceNumber) : IRequest<Result<byte[]>>;
