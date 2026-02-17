using System.Collections.Concurrent;
using System.Text.Json;
using CalEngine.Domain.Entities;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Infrastructure.Storage;

public class ModelRegistry : IModelRegistry
{
    private readonly ConcurrentDictionary<string, ReactorModel> _cache = new();
    private readonly string _storagePath;
    private readonly ReaderWriterLockSlim _lock = new();
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public ModelRegistry(string? storagePath = null)
    {
        _storagePath = storagePath ?? Path.Combine(AppContext.BaseDirectory, "data", "models");
        Directory.CreateDirectory(_storagePath);
        LoadAllModels();
        EnsurePresetModels();
    }

    public ReactorModel Create(ReactorModel model)
    {
        _lock.EnterWriteLock();
        try
        {
            if (_cache.ContainsKey(model.ModelId))
                throw new InvalidOperationException($"Model '{model.ModelId}' already exists");

            SaveModel(model);
            _cache[model.ModelId] = model;
            return model;
        }
        finally { _lock.ExitWriteLock(); }
    }

    public ReactorModel? Get(string modelId)
    {
        _lock.EnterReadLock();
        try { return _cache.TryGetValue(modelId, out var m) ? m : null; }
        finally { _lock.ExitReadLock(); }
    }

    public List<ReactorModel> GetAll()
    {
        _lock.EnterReadLock();
        try { return _cache.Values.ToList(); }
        finally { _lock.ExitReadLock(); }
    }

    public ReactorModel? Update(string modelId, Action<ReactorModel> updateAction)
    {
        _lock.EnterWriteLock();
        try
        {
            if (!_cache.TryGetValue(modelId, out var model)) return null;
            updateAction(model);
            SaveModel(model);
            return model;
        }
        finally { _lock.ExitWriteLock(); }
    }

    public bool Delete(string modelId)
    {
        if (modelId is "Model001" or "Model002")
            throw new InvalidOperationException($"Cannot delete preset model '{modelId}'");

        _lock.EnterWriteLock();
        try
        {
            if (!_cache.TryRemove(modelId, out _)) return false;
            var path = Path.Combine(_storagePath, $"{modelId}.json");
            if (File.Exists(path)) File.Delete(path);
            return true;
        }
        finally { _lock.ExitWriteLock(); }
    }

    public List<ReactorModel> Search(string? name = null, List<string>? tags = null, string? processorType = null)
    {
        _lock.EnterReadLock();
        try
        {
            var results = _cache.Values.AsEnumerable();
            if (name is not null)
                results = results.Where(m => m.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
            if (tags is not null)
                results = results.Where(m => tags.Any(t => m.Tags.Contains(t)));
            if (processorType is not null)
                results = results.Where(m => m.ProcessorType == processorType);
            return results.ToList();
        }
        finally { _lock.ExitReadLock(); }
    }

    public bool Exists(string modelId)
    {
        if (string.IsNullOrWhiteSpace(modelId)) return false;
        _lock.EnterReadLock();
        try { return _cache.ContainsKey(modelId); }
        finally { _lock.ExitReadLock(); }
    }

    private void LoadAllModels()
    {
        foreach (var file in Directory.GetFiles(_storagePath, "*.json"))
        {
            try
            {
                var json = File.ReadAllText(file);
                var model = JsonSerializer.Deserialize<ReactorModel>(json, JsonOptions);
                if (model is not null) _cache[model.ModelId] = model;
            }
            catch { /* skip invalid files */ }
        }
    }

    private void SaveModel(ReactorModel model)
    {
        var path = Path.Combine(_storagePath, $"{model.ModelId}.json");
        var json = JsonSerializer.Serialize(model, JsonOptions);
        File.WriteAllText(path, json);
    }

    private void EnsurePresetModels()
    {
        if (!_cache.ContainsKey("Model001")) Create(PresetModels.CreateSalesCompensationModel());
        if (!_cache.ContainsKey("Model002")) Create(PresetModels.CreateRDTaxModel());
    }
}
