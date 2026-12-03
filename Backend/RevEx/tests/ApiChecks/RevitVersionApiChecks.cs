using System.Net.Http.Json;
using RevEx.Domain.Contracts.Content;
using RevEx.Domain.Contracts.ContentVersion;
using RevEx.Domain.Entities;
using RevEx.Domain.Identifiers;

internal static class RevitVersionApiChecks
{
    public static async Task VerifyAsync(HttpClient client, ContentDto content, CommandCounterInterceptor counter)
    {
        var vid = Uuid7.Create();
        using var created = await client.PostAsJsonAsync("/api/content-versions", new CreateContentVersionDto
        {
            ContentId = content.Id,
            Cid = content.Cid,
            Vid = vid,
            Name = "Ready for Revit",
            Platform = Platform.Revit,
            PublishStatus = PublishStatus.Ready,
            ApplicationVersion = "2020"
        });
        created.EnsureSuccessStatusCode();
        var version = await created.Content.ReadFromJsonAsync<ContentVersionDto>()
            ?? throw new InvalidOperationException("Empty created version.");
        if (!version.PublishedAt.HasValue)
        {
            throw new InvalidOperationException("Ready publication date was not persisted.");
        }

        // PostgreSQL stores timestamps at microsecond precision; compare persisted responses.
        version = await client.GetFromJsonAsync<ContentVersionDto>($"/api/content-versions/{version.Id}")
            ?? throw new InvalidOperationException("Version was not persisted.");

        var requests = Enumerable.Range(1, 200)
            .Select(id => new VersionCheckRequest((long)int.MaxValue + id, content.Cid.ToString(), vid.ToString())).ToArray();
        counter.Reset();
        using var response = await client.PostAsJsonAsync("/api/content-versions/check", requests);
        response.EnsureSuccessStatusCode();
        var queryCount = counter.CommandCount;
        var results = await response.Content.ReadFromJsonAsync<VersionCheckResult[]>();
        if (results is null || results.Length != 200
            || !results.Select(result => result.FamilyId).SequenceEqual(requests.Select(request => request.FamilyId))
            || results.Any(result => result.Status != "Актуальная версия" || result.PublishedAt != version.PublishedAt)
            || queryCount > 2)
        {
            throw new InvalidOperationException($"Batch check failed: {results?.FirstOrDefault()?.Status}; used {queryCount} queries.");
        }

        using var withdraw = await client.PutAsJsonAsync($"/api/content-versions/{version.Id}/publish-status",
            new UpdatePublishStatusDto { PublishStatus = PublishStatus.Withdrawn });
        withdraw.EnsureSuccessStatusCode();
        var stored = await client.GetFromJsonAsync<ContentVersionDto>($"/api/content-versions/{version.Id}");
        if (stored?.PublishedAt != version.PublishedAt)
        {
            throw new InvalidOperationException("Withdrawal changed the persisted publication date.");
        }

        using var withdrawnResponse = await client.PostAsJsonAsync("/api/content-versions/check", requests.Take(1).ToArray());
        withdrawnResponse.EnsureSuccessStatusCode();
        var withdrawn = await withdrawnResponse.Content.ReadFromJsonAsync<VersionCheckResult[]>();
        if (withdrawn?.Single().Status != "Неактуальная версия")
        {
            throw new InvalidOperationException("Withdrawn version was reported as current.");
        }

        Console.WriteLine($"PASS: Revit HTTP batch, persisted publication date and {queryCount} queries for 200 families.");
    }
}
