using RevEx.Application.Content;
using RevEx.Application.Abstractions.Persistence;
using RevEx.Application.Abstractions.Storage;
using RevEx.Application.Abstractions.Identity;
using RevEx.Domain.Contracts.Content;
using RevEx.Domain.Contracts.ContentHistory;
using RevEx.Domain.Entities;

sealed class ContentVersionRepository : IContentVersionRepository
{
    public Task<IReadOnlyCollection<ContentVersion>> GetForVersionCheckAsync(int[] contentIds, Guid[] vids, CancellationToken token)
    {
        return Task.FromResult<IReadOnlyCollection<ContentVersion>>(Items.Where(item => contentIds.Contains(item.ContentId)
            || (item.Vid.HasValue && vids.Contains(item.Vid.Value))).ToArray());
    }

    public List<ContentVersion> Items { get; } = [];
    public Task<IReadOnlyCollection<ContentVersion>> GetAllAsync(CancellationToken token) => Task.FromResult<IReadOnlyCollection<ContentVersion>>(Items);
    public Task<ContentVersion?> GetByIdAsync(int id, CancellationToken token) => Task.FromResult(Items.FirstOrDefault(x => x.Id == id));
    public Task<ContentVersion?> GetByVidAsync(Guid vid, CancellationToken token) => Task.FromResult(Items.FirstOrDefault(x => x.Vid == vid));
    public Task<IReadOnlyCollection<ContentVersion>> GetByContentIdAsync(int contentId, CancellationToken token) =>
        Task.FromResult<IReadOnlyCollection<ContentVersion>>(Items.Where(item => item.ContentId == contentId).ToArray());
    public Task<ContentVersion?> GetByContentIdAndNameAsync(int contentId, string name, CancellationToken token) =>
        Task.FromResult(Items.FirstOrDefault(item => item.ContentId == contentId && item.Name == name));
    public Task<ContentVersion> AddAsync(ContentVersion entity, CancellationToken token) { entity.Id = Items.Count + 1; Items.Add(entity); return Task.FromResult(entity); }
    public Task UpdateAsync(ContentVersion entity, CancellationToken token) => Task.CompletedTask;
    public Task DeleteAsync(ContentVersion entity, CancellationToken token) { Items.Remove(entity); return Task.CompletedTask; }
}
