using System.Diagnostics;
using MediatR;
using CalEngine.Application.Commands;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;
using CalEngine.Application.Interfaces;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class CreateJobHandler : IRequestHandler<CreateJobCommand, Result<JobResultDto>>
{
    private readonly IModelRegistry _modelRegistry;
    private readonly IJobStore _jobStore;
    private readonly IProcessorFactory _processorFactory;

    public CreateJobHandler(IModelRegistry modelRegistry, IJobStore jobStore, IProcessorFactory processorFactory)
    {
        _modelRegistry = modelRegistry;
        _jobStore = jobStore;
        _processorFactory = processorFactory;
    }

    public Task<Result<JobResultDto>> Handle(CreateJobCommand request, CancellationToken cancellationToken)
    {
        var model = _modelRegistry.Get(request.ModelId);
        if (model is null)
            return Task.FromResult(Result<JobResultDto>.Failure($"Model '{request.ModelId}' not found"));

        var job = _jobStore.Create(request.ModelId, request.ReferenceNumber, request.Metadata);

        IProcessor processor;
        try
        {
            processor = _processorFactory.GetProcessor(model);
        }
        catch (InvalidOperationException ex)
        {
            _jobStore.SetJobFailed(job.JobId, ex.Message, new List<string> { ex.Message });
            return Task.FromResult(Result<JobResultDto>.Failure(ex.Message));
        }

        // Validate input
        var validationErrors = processor.ValidateInput(request.FileContent);
        if (validationErrors.Count > 0)
        {
            _jobStore.SetJobFailed(job.JobId, "Validation failed", validationErrors);
            var failedJob = _jobStore.GetById(job.JobId)!;
            return Task.FromResult(Result<JobResultDto>.Success(JobResultDto.FromJob(failedJob)));
        }

        // Process
        _jobStore.SetJobProcessing(job.JobId);
        var sw = Stopwatch.StartNew();
        var result = processor.Process(request.FileContent, job);
        sw.Stop();

        if (result.Success)
        {
            _jobStore.SetJobCompleted(job.JobId, sw.Elapsed.TotalMilliseconds, result.Warnings);
        }
        else
        {
            _jobStore.SetJobFailed(job.JobId, "Processing failed", result.Errors);
        }

        var updatedJob = _jobStore.GetById(job.JobId)!;
        if (request.FileName is not null)
            updatedJob.Metadata["original_filename"] = request.FileName;
        updatedJob.Metadata["file_size"] = request.FileContent.Length;

        return Task.FromResult(Result<JobResultDto>.Success(JobResultDto.FromJob(updatedJob)));
    }
}
