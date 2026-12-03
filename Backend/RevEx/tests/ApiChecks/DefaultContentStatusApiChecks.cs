using System.Net;
using System.Net.Http.Json;
using RevEx.Domain.Contracts.Content;
using RevEx.Domain.Entities;

internal static class DefaultContentStatusApiChecks
{
    public static async Task VerifyAsync(HttpClient client, int categoryId)
    {
        using var created = await client.PostAsJsonAsync("/api/content", new CreateContentDto
        {
            Name = "Empty content",
            Description = "No status dictionary is required.",
            CategoryId = categoryId
        });
        created.EnsureSuccessStatusCode();
        var content = await created.Content.ReadFromJsonAsync<ContentDto>()
            ?? throw new InvalidOperationException("Content response is empty.");
        if (content.ContentStatus != ContentStatus.Draft)
        {
            throw new InvalidOperationException("New content must default to Draft.");
        }

        foreach (var status in Enum.GetValues<ContentStatus>())
        {
            using var updated = await client.PutAsJsonAsync($"/api/content/{content.Id}", new UpdateContentDto
            {
                Name = content.Name,
                Description = content.Description,
                CategoryId = categoryId,
                ContentStatus = status
            });
            updated.EnsureSuccessStatusCode();
            var stored = await client.GetFromJsonAsync<ContentDto>($"/api/content/{content.Id}");
            if (stored?.ContentStatus != status)
            {
                throw new InvalidOperationException($"Enum status {status} was not persisted.");
            }
        }

        using var invalid = await client.PostAsJsonAsync("/api/content", new CreateContentDto
        {
            Name = "Invalid status",
            Description = "Must not be created.",
            CategoryId = categoryId,
            ContentStatus = (ContentStatus)999
        });
        if (invalid.StatusCode != HttpStatusCode.BadRequest)
        {
            throw new InvalidOperationException("Undefined content status must return HTTP 400.");
        }

        using var dictionary = await client.GetAsync("/api/content-statuses");
        if (dictionary.StatusCode != HttpStatusCode.NotFound)
        {
            throw new InvalidOperationException("The dynamic content status dictionary must be removed.");
        }

        Console.WriteLine("PASS: empty content HTTP creation, fixed enum statuses, PostgreSQL persistence and invalid value rejection.");
    }
}
