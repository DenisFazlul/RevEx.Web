using RevEx.Application.Content;
using RevEx.Domain.Contracts.Content;
using RevEx.Domain.Entities;

internal static class DefaultContentStatusChecks
{
    public static async Task RunAsync()
    {
        var contents = new ContentRepository();
        var categories = new CategoryRepository();
        categories.Items.Add(new Category { Id = 1, Name = "General" });
        var service = new ContentService(contents, categories, new TagRepository(),
            new ContentFileRepository(), new ContentVersionRepository(), new History(),
            new Storage(), new Queries(), new User());
        var created = await service.Create(Request(), default);
        Require(created.ContentStatus == ContentStatus.Draft,
            "Empty content must default to Draft without a status table.");
        foreach (var status in Enum.GetValues<ContentStatus>())
        {
            var selected = await service.Create(Request(status), default);
            Require(selected.ContentStatus == status, "Explicit enum status was not preserved.");
        }

        var before = contents.Items.Count;
        try
        {
            await service.Create(Request((ContentStatus)999), default);
            throw new InvalidOperationException("Unknown enum value must be rejected.");
        }
        catch (ContentOperationException exception) when (exception.Failure == ContentFailure.Validation)
        {
            Require(contents.Items.Count == before, "Invalid status must not create content.");
        }

        await service.Update(created.Id, new UpdateContentDto
        {
            Name = created.Name,
            Description = created.Description,
            CategoryId = created.CategoryId,
            ContentStatus = ContentStatus.InReview
        }, default);
        var updated = await service.GetById(created.Id, default);
        Require(updated.ContentStatus == ContentStatus.InReview, "Status update must be persisted.");
        await service.Update(created.Id, new UpdateContentDto
        {
            Name = created.Name,
            Description = created.Description,
            CategoryId = created.CategoryId
        }, default);
        Require((await service.GetById(created.Id, default)).ContentStatus == ContentStatus.InReview,
            "Omitting status during update must preserve it.");
        Console.WriteLine("PASS: content status enum, default Draft, all fixed values and invalid value rejection.");
    }

    private static CreateContentDto Request(ContentStatus? status = null)
    {
        return new CreateContentDto
        {
            Name = "Empty content",
            Description = "Without files",
            CategoryId = 1,
            ContentStatus = status
        };
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
