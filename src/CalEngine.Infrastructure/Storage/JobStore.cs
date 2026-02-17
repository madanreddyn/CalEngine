using System.Collections.Concurrent;
using CalEngine.Domain.Entities;
using CalEngine.Domain.Enums;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Infrastructure.Storage;

public class JobStore : IJobStore
{
    private readonly ConcurrentDictionary<string, ReactorJob> _jobs = new();
    private readonly ConcurrentDictionary<string, string> _refIndex = new();
    private readonly int _maxJobs;
    private readonly TimeSpan _jobTtl;
    private DateTime _lastCleanup = DateTime.UtcNow;
    private int _totalCreated, _totalCompleted, _totalFailed, _totalEvicted;

    public JobStore(int maxJobs = 10000, int jobTtlHours = 24)
    {
        _maxJobs = maxJobs;
        _jobTtl = TimeSpan.FromHours(jobTtlHours);
    }

    public ReactorJob Create(string modelId, string? referenceNumber = null, Dictionary<string, object>? metadata = null)
    {
        MaybeCleanup();
        var refNumber = referenceNumber ?? GenerateReferenceNumber();

        if (_refIndex.ContainsKey(refNumber))
            throw new InvalidOperationException($"Reference number '{refNumber}' already exists");

        var job = new ReactorJob
        {
            ReferenceNumber = refNumber,
            ModelId = modelId,
            Metadata = metadata ?? new()
        };

        _jobs[job.JobId] = job;
        _refIndex[job.ReferenceNumber] = job.JobId;
        Interlocked.Increment(ref _totalCreated);
        EnforceMaxJobs();
        return job;
    }

    public ReactorJob? GetById(string jobId) =>
        _jobs.TryGetValue(jobId, out var job) ? job : null;

    public ReactorJob? GetByReference(string referenceNumber) =>
        _refIndex.TryGetValue(referenceNumber, out var jobId) ? GetById(jobId) : null;

    public ReactorJob? Update(string jobId, Action<ReactorJob> updateAction)
    {
        if (!_jobs.TryGetValue(jobId, out var job)) return null;
        updateAction(job);
        return job;
    }

    public bool Delete(string jobId)
    {
        if (!_jobs.TryRemove(jobId, out var job)) return false;
        _refIndex.TryRemove(job.ReferenceNumber, out _);
        return true;
    }

    public bool DeleteByReference(string referenceNumber) =>
        _refIndex.TryGetValue(referenceNumber, out var jobId) && Delete(jobId);

    public List<ReactorJob> Search(string? referenceNumber = null, string? modelId = null,
        JobStatus? status = null, int limit = 100, int offset = 0)
    {
        var results = _jobs.Values.AsEnumerable();

        if (referenceNumber is not null)
            results = results.Where(j => j.ReferenceNumber.Contains(referenceNumber, StringComparison.OrdinalIgnoreCase));
        if (modelId is not null)
            results = results.Where(j => j.ModelId == modelId);
        if (status.HasValue)
            results = results.Where(j => j.Status == status.Value);

        return results.OrderByDescending(j => j.CreatedAt).Skip(offset).Take(limit).ToList();
    }

    public int Count() => _jobs.Count;

    public ReactorJob? SetJobProcessing(string jobId) =>
        Update(jobId, j =>
        {
            j.Status = JobStatus.Processing;
            j.StartedAt = DateTime.UtcNow;
            j.StatusMessage = "Processing started";
        });

    public ReactorJob? SetJobCompleted(string jobId, double processingTimeMs, List<string>? warnings = null) =>
        Update(jobId, j =>
        {
            j.Status = JobStatus.Completed;
            j.Progress = 100.0;
            j.StatusMessage = "Completed successfully";
            j.ProcessingTimeMs = processingTimeMs;
            j.CompletedAt = DateTime.UtcNow;
            if (warnings is not null) j.Warnings.AddRange(warnings);
            Interlocked.Increment(ref _totalCompleted);
        });

    public ReactorJob? SetJobFailed(string jobId, string errorMessage, List<string>? errors = null) =>
        Update(jobId, j =>
        {
            j.Status = JobStatus.Failed;
            j.StatusMessage = errorMessage;
            j.CompletedAt = DateTime.UtcNow;
            if (errors is not null) j.Errors.AddRange(errors);
            Interlocked.Increment(ref _totalFailed);
        });

    public Dictionary<string, object> GetStats()
    {
        var statusCounts = _jobs.Values
            .GroupBy(j => j.Status.ToString().ToLower())
            .ToDictionary(g => g.Key, g => (object)g.Count());

        return new Dictionary<string, object>
        {
            ["total_jobs"] = _jobs.Count,
            ["max_jobs"] = _maxJobs,
            ["status_counts"] = statusCounts,
            ["total_created"] = _totalCreated,
            ["total_completed"] = _totalCompleted,
            ["total_failed"] = _totalFailed,
            ["total_evicted"] = _totalEvicted
        };
    }

    private static string GenerateReferenceNumber() =>
        $"JOB-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..8].ToUpper()}";

    private void MaybeCleanup()
    {
        if ((DateTime.UtcNow - _lastCleanup).TotalHours < 1) return;
        _lastCleanup = DateTime.UtcNow;

        var now = DateTime.UtcNow;
        var toRemove = _jobs.Values
            .Where(j => j.Status is JobStatus.Completed or JobStatus.Failed or JobStatus.Cancelled
                && j.CompletedAt.HasValue && (now - j.CompletedAt.Value) > _jobTtl)
            .Select(j => j.JobId).ToList();

        foreach (var id in toRemove)
        {
            Delete(id);
            Interlocked.Increment(ref _totalEvicted);
        }
    }

    private void EnforceMaxJobs()
    {
        while (_jobs.Count > _maxJobs)
        {
            var oldest = _jobs.Values
                .Where(j => j.Status is JobStatus.Completed or JobStatus.Failed or JobStatus.Cancelled)
                .OrderBy(j => j.CreatedAt).FirstOrDefault()
                ?? _jobs.Values.OrderBy(j => j.CreatedAt).First();
            Delete(oldest.JobId);
            Interlocked.Increment(ref _totalEvicted);
        }
    }
}
