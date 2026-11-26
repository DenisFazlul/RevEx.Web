using RevEx.Domain.Contracts.ContentSet;
using RevEx.Domain.Entities;

namespace RevEx.Application.Abstractions.Persistence;

public interface IContentSetRepository : IRepository<ContentSet>
{
    Task<IReadOnlyCollection<ContentSetContentDto>> GetContentsAsync(int setId, CancellationToken token);
    Task AddContentAsync(int setId, int contentId, CancellationToken token);
    Task RemoveContentAsync(int setId, int contentId, CancellationToken token);
}
