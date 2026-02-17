using CalEngine.Domain.Entities;

namespace CalEngine.Domain.Interfaces;

public interface IModelRegistry
{
    ReactorModel Create(ReactorModel model);
    ReactorModel? Get(string modelId);
    List<ReactorModel> GetAll();
    ReactorModel? Update(string modelId, Action<ReactorModel> updateAction);
    bool Delete(string modelId);
    List<ReactorModel> Search(string? name = null, List<string>? tags = null, string? processorType = null);
    bool Exists(string modelId);
}
