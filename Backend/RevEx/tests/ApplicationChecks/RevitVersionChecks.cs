using RevEx.Application.Catalog;
using RevEx.Domain.Contracts.ContentVersion;
using RevEx.Domain.Entities;
using RevEx.Domain.Identifiers;

internal static class RevitVersionChecks
{
    public static async Task RunAsync()
    {
        const long familyId = 4294967296L;
        var contents = new ContentRepository();
        var versions = new ContentVersionRepository();
        var content = new Content
        {
            Id = 1,
            Cid = Uuid7.Create(),
            Name = "Door",
            Description = "Test"
        };
        contents.Items.Add(content);
        var service = new ContentVersionsService(new User(), contents, versions,
            new ContentFileRepository(), new History(), new Storage());
        var first = await CreateAsync(service, content, "First", PublishStatus.Ready);
        Require(first.PublishedAt.HasValue, "Creating a ready version must set its publication date.");
        var entity = versions.Items.Single();
        var oldDate = DateTimeOffset.UtcNow.AddDays(-2);
        entity.PublishedAt = oldDate;
        await service.UpdatePublishStatus(first.Id, new UpdatePublishStatusDto { PublishStatus = PublishStatus.Ready }, default);
        Require(entity.PublishedAt == oldDate, "Saving the same status must preserve publication date.");

        var second = await CreateAsync(service, content, "Second", PublishStatus.Ready);
        var draft = await CreateAsync(service, content, "Draft", PublishStatus.Draft);
        Require(draft.PublishedAt is null, "Draft must not have a publication date.");
        versions.Items.Single(item => item.Id == draft.Id).Date = DateTimeOffset.UtcNow.AddYears(5);
        var requests = new[]
        {
            new VersionCheckRequest(familyId, content.Cid.ToString(), first.Vid.ToString()),
            new VersionCheckRequest(2, content.Cid.ToString(), second.Vid.ToString()),
            new VersionCheckRequest(3, content.Cid.ToString(), draft.Vid.ToString()),
            new VersionCheckRequest(4, content.Cid.ToString(), Uuid7.Create().ToString()),
            new VersionCheckRequest(5, null, null),
            new VersionCheckRequest(6, "invalid", "invalid"),
            new VersionCheckRequest(7, Uuid7.Create().ToString(), first.Vid.ToString())
        };
        var results = (await service.CheckVersions(requests, default)).ToDictionary(item => item.FamilyId);
        Require(results[familyId].Status == "Возможно обновление" && results[familyId].AvailableVid == second.Vid,
            "A later ready publication must be offered; a newer draft must be ignored.");
        Require(results[2].Status == "Актуальная версия", "Latest ready version must be current.");
        Require(results[3].Status == "Черновик", "Draft status must be preserved.");
        Require(results[4].Status == "VID не известен", "Unknown VID must be reported.");
        Require(results[5].Status == "Нет идентификаторов", "Missing identifiers must be reported.");
        Require(results[6].Status == "Некорректные идентификаторы", "Invalid GUIDs must be reported.");
        Require(results[7].Status == "CID не известен", "Unknown CID must be reported.");

        var other = new Content { Id = 2, Cid = Uuid7.Create(), Name = "Other", Description = "Test" };
        contents.Items.Add(other);
        var mismatch = (await service.CheckVersions(
            [new VersionCheckRequest(8, other.Cid.ToString(), first.Vid.ToString())], default)).Single();
        Require(mismatch.Status == "Несоответствие CID и VID", "VID from another content must not match.");

        await service.UpdatePublishStatus(first.Id, new UpdatePublishStatusDto { PublishStatus = PublishStatus.Withdrawn }, default);
        Require(entity.PublishedAt == oldDate, "Withdrawal must preserve the publication date.");
        var withdrawn = (await service.CheckVersions([requests[0]], default)).Single();
        Require(withdrawn.Status == "Неактуальная версия" && withdrawn.AvailableVid == second.Vid,
            "Withdrawal status and ready replacement must be independent.");
        await service.UpdatePublishStatus(first.Id, new UpdatePublishStatusDto { PublishStatus = PublishStatus.Ready }, default);
        Require(entity.PublishedAt > oldDate, "Republication must write a new date.");
        var republished = (await service.CheckVersions([requests[0]], default)).Single();
        Require(republished.Status == "Актуальная версия", "Republishing an old version must make it current.");

        entity.PublishedAt = oldDate;
        await service.Update(first.Id, new UpdateContentVersionDto
        {
            Name = "Renamed",
            Date = entity.Date,
            PublishStatus = PublishStatus.Ready,
            Platform = Platform.Revit,
            ApplicationVersion = "2020"
        }, default);
        Require(entity.PublishedAt == oldDate, "Editing metadata must preserve the date of a ready version.");
        await service.UpdatePublishStatus(first.Id, new UpdatePublishStatusDto { PublishStatus = PublishStatus.Draft }, default);
        await service.Update(first.Id, new UpdateContentVersionDto
        {
            Name = "Renamed",
            Date = entity.Date,
            PublishStatus = PublishStatus.Ready,
            Platform = Platform.Revit,
            ApplicationVersion = "2020"
        }, default);
        Require(entity.PublishedAt > oldDate, "General update must also stamp transition to ready.");
        Require((await service.CheckVersions([], default)).Count == 0, "Empty checks must succeed.");
        Console.WriteLine("PASS: Revit batch statuses, CID/VID ownership, ready-only updates and publication transitions.");
    }

    private static Task<ContentVersionDto> CreateAsync(
        ContentVersionsService service, Content content, string name, PublishStatus status)
    {
        return service.Create(new CreateContentVersionDto
        {
            ContentId = content.Id,
            Cid = content.Cid,
            Vid = Uuid7.Create(),
            Name = name,
            PublishStatus = status,
            Platform = Platform.Revit,
            ApplicationVersion = "2020"
        }, default);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
