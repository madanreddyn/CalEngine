namespace CalEngine.Application.Common;

public record PagedResult<T>(List<T> Items, int TotalCount, int Offset, int Limit);
