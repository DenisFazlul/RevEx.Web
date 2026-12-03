using ContentEntity = RevEx.Domain.Entities.Content;

namespace RevEx.Application.Abstractions.Persistence;

public interface IContentRepository : IRepository<ContentEntity>
{
    Task<IReadOnlyCollection<ContentEntity>> GetByCidsAsync(Guid[] cids, CancellationToken token);

    Task<bool> SetFrozenAsync(int id, bool isFrozen, CancellationToken token);

    Task<ContentEntity?> GetByCidAsync(Guid cid, CancellationToken token);

    Task<bool> AnyWithCategoryIdAsync(int categoryId, CancellationToken token);

    Task RemoveTagFromAllAsync(int tagId, CancellationToken token);
}
