using RevEx.Domain.Contracts.ContentSet;
using Microsoft.EntityFrameworkCore;
using RevEx.Application.Abstractions.Persistence;
using RevEx.Domain.Entities;
using RevEx.Infrastructure.Persistence;

namespace RevEx.Infrastructure.Repositories;

public sealed class PostgresContentSetRepository(PostgresDbContext context)
    : PostgresRepository<ContentSet>(context), IContentSetRepository
{
    public async Task<IReadOnlyCollection<ContentSetContentDto>> GetContentsAsync(int setId, CancellationToken token)
    {
        var result = await Context.Set<ContentSetItem>()
            .Where(item => item.ContentSetId == setId)
            .OrderBy(item => item.ContentId)
            .Select(item => new ContentSetContentDto(item.ContentId, item.Content.Name, item.Content.Description))
            .ToArrayAsync(token);
        return result;
    }

    public async Task AddContentAsync(int setId, int contentId, CancellationToken token)
    {
        await Context.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO content_set_items (content_set_id, content_id) VALUES ({setId}, {contentId}) ON CONFLICT DO NOTHING",
            token);
    }

    public async Task RemoveContentAsync(int setId, int contentId, CancellationToken token)
    {
        await Context.Set<ContentSetItem>()
            .Where(item => item.ContentSetId == setId && item.ContentId == contentId)
            .ExecuteDeleteAsync(token);
    }
}
