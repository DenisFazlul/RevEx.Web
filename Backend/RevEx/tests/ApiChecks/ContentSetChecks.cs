using System.Net;
using System.Net.Http.Json;
using RevEx.Domain.Contracts.Content;
using RevEx.Domain.Contracts.ContentSet;

internal static class ContentSetChecks
{
    public static async Task VerifyAsync(HttpClient client, int contentId)
    {
        client.DefaultRequestHeaders.Add("X-Check-User", "true");
        client.DefaultRequestHeaders.Add("X-Check-Author", "set-author");
        try
        {
            await Expect(await client.PostAsJsonAsync("/api/content-sets", new SaveContentSetDto(" ", "Description")), HttpStatusCode.BadRequest);
            await Expect(await client.PostAsJsonAsync("/api/content-sets", new SaveContentSetDto("Name", " ")), HttpStatusCode.BadRequest);
            var first = await Create(client);
            var second = await Create(client);
            Require(first.Id != second.Id && first.Name == second.Name, "Duplicate names must be allowed.");
            var empty = await client.GetFromJsonAsync<ContentSetContentDto[]>($"/api/content-sets/{first.Id}/contents");
            Require(empty?.Length == 0, "An empty set must be valid.");

            foreach (var set in new[] { first, second })
            {
                await Expect(await client.PutAsync($"/api/content-sets/{set.Id}/contents/{contentId}", null), HttpStatusCode.NoContent);
                await Expect(await client.PutAsync($"/api/content-sets/{set.Id}/contents/{contentId}", null), HttpStatusCode.NoContent);
                var items = await client.GetFromJsonAsync<ContentSetContentDto[]>($"/api/content-sets/{set.Id}/contents");
                Require(items?.Length == 1 && items[0].Id == contentId, "Membership must be unique within each set.");
            }

            client.DefaultRequestHeaders.Remove("X-Check-Author");
            client.DefaultRequestHeaders.Add("X-Check-Author", "another-user");
            await Expect(await client.PutAsJsonAsync($"/api/content-sets/{first.Id}", new SaveContentSetDto("Changed", "Changed description")), HttpStatusCode.NoContent);
            var updated = await client.GetFromJsonAsync<ContentSetDto>($"/api/content-sets/{first.Id}");
            Require(updated?.Author == "set-author" && updated.Name == "Changed", "Editing by another user must preserve the creator.");
            await Expect(await client.DeleteAsync($"/api/content-sets/{first.Id}/contents/{contentId}"), HttpStatusCode.NoContent);
            var otherItems = await client.GetFromJsonAsync<ContentSetContentDto[]>($"/api/content-sets/{second.Id}/contents");
            Require(otherItems?.Length == 1, "Removing membership must preserve membership in another set.");
            await Expect(await client.PutAsync($"/api/content-sets/{first.Id}/contents/{contentId}", null), HttpStatusCode.NoContent);
            await Expect(await client.PutAsync($"/api/content-sets/{first.Id}/contents/{int.MaxValue}", null), HttpStatusCode.NotFound);
            await Expect(await client.DeleteAsync($"/api/content-sets/{first.Id}"), HttpStatusCode.NoContent);
            await Expect(await client.GetAsync($"/api/content-sets/{first.Id}"), HttpStatusCode.NotFound);
            var content = await client.GetFromJsonAsync<ContentDto>($"/api/content/{contentId}");
            Require(content?.Id == contentId, "Deleting a set must preserve its content.");
            otherItems = await client.GetFromJsonAsync<ContentSetContentDto[]>($"/api/content-sets/{second.Id}/contents");
            Require(otherItems?.Length == 1, "Deleting a set must preserve other sets.");
            await Expect(await client.DeleteAsync($"/api/content-sets/{second.Id}"), HttpStatusCode.NoContent);
            Console.WriteLine("Content sets: shared CRUD, validation, immutable author, many-to-many membership and safe deletion passed.");
        }
        finally
        {
            client.DefaultRequestHeaders.Remove("X-Check-User");
            client.DefaultRequestHeaders.Remove("X-Check-Author");
        }
    }

    private static async Task<ContentSetDto> Create(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/content-sets", new SaveContentSetDto("Same name", "Required description"));
        await Expect(response, HttpStatusCode.Created);
        var result = await response.Content.ReadFromJsonAsync<ContentSetDto>()
            ?? throw new InvalidOperationException("Missing set response.");
        return result;
    }

    private static async Task Expect(HttpResponseMessage response, HttpStatusCode status)
    {
        if (response.StatusCode != status)
        {
            throw new InvalidOperationException($"Expected {status}, got {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
