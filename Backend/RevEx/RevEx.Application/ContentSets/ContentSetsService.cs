using RevEx.Application.Abstractions.Identity;
using RevEx.Application.Abstractions.Persistence;
using RevEx.Application.Content;
using RevEx.Domain.Contracts.ContentSet;
using RevEx.Domain.Entities;

namespace RevEx.Application.ContentSets;

public sealed class ContentSetsService(
    IContentSetRepository sets,
    IContentRepository contents,
    ICurrentUser currentUser)
{
    public async Task<IReadOnlyCollection<ContentSetDto>> GetAll(CancellationToken token)
    {
        var entities = await sets.GetAllAsync(token);
        return entities.OrderBy(item => item.Name).ThenBy(item => item.Id).Select(Map).ToArray();
    }

    public async Task<ContentSetDto> GetById(int id, CancellationToken token)
    {
        var entity = await Find(id, token);
        return Map(entity);
    }

    public async Task<ContentSetDto> Create(SaveContentSetDto request, CancellationToken token)
    {
        Validate(request);
        var entity = new ContentSet
        {
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            Author = currentUser.Author
        };
        await sets.AddAsync(entity, token);
        return Map(entity);
    }

    public async Task Update(int id, SaveContentSetDto request, CancellationToken token)
    {
        Validate(request);
        var entity = await Find(id, token);
        entity.Name = request.Name.Trim();
        entity.Description = request.Description.Trim();
        await sets.UpdateAsync(entity, token);
    }

    public async Task Delete(int id, CancellationToken token)
    {
        var entity = await Find(id, token);
        await sets.DeleteAsync(entity, token);
    }

    public async Task<IReadOnlyCollection<ContentSetContentDto>> GetContents(int id, CancellationToken token)
    {
        await Find(id, token);
        var result = await sets.GetContentsAsync(id, token);
        return result;
    }

    public async Task AddContent(int id, int contentId, CancellationToken token)
    {
        await Find(id, token);
        var content = await contents.GetByIdAsync(contentId, token);
        if (content is null)
        {
            throw new ContentOperationException(ContentFailure.NotFound);
        }

        await sets.AddContentAsync(id, contentId, token);
    }

    public async Task RemoveContent(int id, int contentId, CancellationToken token)
    {
        await Find(id, token);
        await sets.RemoveContentAsync(id, contentId, token);
    }

    private async Task<ContentSet> Find(int id, CancellationToken token)
    {
        var entity = await sets.GetByIdAsync(id, token);
        if (entity is null)
        {
            throw new ContentOperationException(ContentFailure.NotFound);
        }

        return entity;
    }

    private static void Validate(SaveContentSetDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200 ||
            string.IsNullOrWhiteSpace(request.Description) || request.Description.Length > 10000)
        {
            throw new ContentOperationException(ContentFailure.Validation,
                "Название (до 200 символов) и описание (до 10000 символов) обязательны.");
        }
    }

    private static ContentSetDto Map(ContentSet entity)
    {
        return new ContentSetDto(entity.Id, entity.Name, entity.Description,
            entity.Author, entity.CreatedAt, entity.UpdatedAt);
    }
}
