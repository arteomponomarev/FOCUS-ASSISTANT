using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Focus.Application.Settings;
using Focus.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using static Focus.Api.IntegrationTests.SessionWorkflowTests;

namespace Focus.Api.IntegrationTests;

public sealed class AvatarPreferenceCacheTests
{
    [PostgresFact]
    public async Task ReusesAnOwnedReadAndInvalidatesAfterAnApiWrite()
    {
        const string endpoint = "/api/v1/settings/avatar";
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
        await using var api = new PostgresApi();
        await api.MigrateAsync();
        using var a = api.CreateClient();
        using var b = api.CreateClient();
        using var anonymous = api.CreateClient();
        await RegisterAsync(a, "avatar-cache-a@example.invalid");
        await RegisterAsync(b, "avatar-cache-b@example.invalid");
        Authorize(a, await LoginAsync(a, "avatar-cache-a@example.invalid"));
        Authorize(b, await LoginAsync(b, "avatar-cache-b@example.invalid"));
        var user = (await JsonAsync(await ExpectAsync(HttpStatusCode.OK, a.GetAsync("/api/v1/auth/me"))))
            .GetProperty("id").GetGuid();

        var original = AvatarSettings.Default with { AvatarId = "first" };
        await ExpectAsync(HttpStatusCode.OK, a.PutAsJsonAsync(endpoint, original, json));
        using (var loaded = await ExpectAsync(HttpStatusCode.OK, a.GetAsync(endpoint)))
        {
            Assert.True(loaded.Headers.CacheControl is { Private: true, NoStore: true });
            Assert.Equal(original, await loaded.Content.ReadFromJsonAsync<AvatarSettings>(json));
        }

        // Change just the disposable store, bypassing the HTTP write path, to observe an actual cache hit.
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var settings = scope.ServiceProvider.GetRequiredService<SettingsService>();
            await settings.SetAvatarAsync(user, original with { AvatarId = "out-of-band" }, default);
        }
        Assert.Equal(original, await a.GetFromJsonAsync<AvatarSettings>(endpoint, json));
        Assert.Equal(AvatarSettings.Default, await b.GetFromJsonAsync<AvatarSettings>(endpoint, json));
        await ExpectAsync(HttpStatusCode.Unauthorized, anonymous.GetAsync(endpoint));

        var changed = original with { AvatarId = "second" };
        await ExpectAsync(HttpStatusCode.OK, a.PutAsJsonAsync(endpoint, changed, json));
        Assert.Equal(changed, await a.GetFromJsonAsync<AvatarSettings>(endpoint, json));
        Assert.Equal(AvatarSettings.Default, await b.GetFromJsonAsync<AvatarSettings>(endpoint, json));
    }
}
