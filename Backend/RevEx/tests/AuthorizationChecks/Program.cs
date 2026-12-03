using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RevEx.Api.Extensions;

var configuration = new ConfigurationBuilder()
    .AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Authentication:Provider"] = "Keycloak",
        ["Authentication:Providers:Keycloak:Authority"] = "https://identity.example/realms/revex",
        ["Authentication:Providers:Keycloak:Audience"] = "revex-api"
    })
    .Build();
var services = new ServiceCollection();
services.AddLogging();
services.AddConfiguredAuthentication(configuration);
await using var provider = services.BuildServiceProvider();
var authorization = provider.GetRequiredService<IAuthorizationService>();
var policies = provider.GetRequiredService<IAuthorizationPolicyProvider>();
var readPolicy = await policies.GetFallbackPolicyAsync()
    ?? throw new InvalidOperationException("Missing API fallback policy.");

foreach (var role in new[]
{
    "revex-user", "revex-moderator", "revex-administrator",
    "user", "moderator", "administrator", "unrelated-role"
})
{
    var identity = new ClaimsIdentity(
        new[] { new Claim("roles", role) }, "Checks", "name", "roles");
    var principal = new ClaimsPrincipal(identity);
    var read = await authorization.AuthorizeAsync(principal, null, readPolicy);
    var edit = await authorization.AuthorizeAsync(principal, null, "EditContent");
    var administer = await authorization.AuthorizeAsync(principal, null, "AdministerCatalog");
    var expectedRead = role is "revex-user" or "revex-moderator" or "revex-administrator";
    var expectedEdit = role is "revex-moderator" or "revex-administrator";
    var expectedAdminister = role == "revex-administrator";
    if (read.Succeeded != expectedRead || edit.Succeeded != expectedEdit || administer.Succeeded != expectedAdminister)
    {
        throw new InvalidOperationException($"Unexpected authorization for role {role}.");
    }

    Console.WriteLine($"PASS: {role}: read={read.Succeeded}, edit={edit.Succeeded}, administer={administer.Succeeded}");
}

var anonymous = await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), null, readPolicy);
if (anonymous.Succeeded)
{
    throw new InvalidOperationException("Anonymous access must be denied.");
}

Console.WriteLine("PASS: anonymous access denied.");
