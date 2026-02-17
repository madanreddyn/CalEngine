using CalEngine.Domain.Entities;
using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Interfaces;

public interface IJobStore
{
    ReactorJob Create(string modelId, string? referenceNumber = null, Dictionary<string, object>? metadata = null);
    ReactorJob? GetById(string jobId);
    ReactorJob? GetByReference(string referenceNumber);
    ReactorJob? Update(string jobId, Action<ReactorJob> updateAction);
    bool Delete(string jobId);
    bool DeleteByReference(string referenceNumber);
    List<ReactorJob> Search(string? referenceNumber = null, string? modelId = null, JobStatus? status = null, int limit = 100, int offset = 0);
    int Count();
    ReactorJob? SetJobProcessing(string jobId);
    ReactorJob? SetJobCompleted(string jobId, double processingTimeMs, List<string>? warnings = null);
    ReactorJob? SetJobFailed(string jobId, string errorMessage, List<string>? errors = null);
    Dictionary<string, object> GetStats();
}
