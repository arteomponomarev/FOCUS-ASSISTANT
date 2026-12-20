using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Focus.Domain.Entities;
using Focus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Focus.Api.IntegrationTests.SessionWorkflowTests;

namespace Focus.Api.IntegrationTests;

public sealed class AppearanceTests
{
    [PostgresFact]
    public async Task PersistsThemePerAccountAndRejectsStaleAndUnreadableUpdates()
    {
        const string endpoint = "/api/v1/settings/appearance";
        const string account = "theme-a@example.invalid";
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
        await using var api = new PostgresApi();
        await api.MigrateAsync("20261123161834_AddCameraObservation");
        using var a = api.CreateClient();
        using var other = api.CreateClient();
        using var anonymous = api.CreateClient();
        await RegisterAsync(a, account);
        Authorize(a, await LoginAsync(a, account));
        var owner = (await JsonAsync(await ExpectAsync(HttpStatusCode.OK, a.GetAsync("/api/v1/auth/me"))))
            .GetProperty("id").GetGuid();
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<FocusDbContext>().Database;
            await database.ExecuteSqlInterpolatedAsync($$"""
                INSERT INTO "UserPreferences"
                    ("UserId", "FocusMinutes", "ShortBreakMinutes", "LongBreakMinutes", "IntervalsBeforeLongBreak", "Visibility", "Intensity")
                VALUES ({{owner}}, 25, 5, 15, 4, {{(int)AvatarSettings.Default.Visibility}}, {{(int)AvatarSettings.Default.Intensity}})
                """);
        }
        await api.MigrateAsync();
        await ExpectAsync(HttpStatusCode.Unauthorized, anonymous.GetAsync(endpoint));
        Assert.Equal(AppearanceSettings.Default, await a.GetFromJsonAsync<AppearanceSettings>(endpoint, json));
        var dark = new AppearanceSettings(ThemeMode.Dark, null, 0);
        await ExpectAsync(HttpStatusCode.OK, a.PutAsJsonAsync(endpoint, dark, json));

        await RegisterAsync(other, "theme-b@example.invalid");
        Authorize(other, await LoginAsync(other, "theme-b@example.invalid"));
        Assert.Equal(AppearanceSettings.Default, await other.GetFromJsonAsync<AppearanceSettings>(endpoint, json));
        using var secondClient = api.CreateClient();
        Authorize(secondClient, await LoginAsync(secondClient, account));
        Assert.Equal(dark with { Revision = 1 }, await secondClient.GetFromJsonAsync<AppearanceSettings>(endpoint, json));
        await ExpectAsync(HttpStatusCode.Conflict, secondClient.PutAsJsonAsync(endpoint, dark, json));
        var custom = new AppearanceSettings(ThemeMode.Custom, dark.Palette(), 1);
        await ExpectAsync(HttpStatusCode.BadRequest, a.PutAsJsonAsync(endpoint,
            custom with { Custom = custom.Custom! with { Text = "#171421" } }, json));
        await ExpectAsync(HttpStatusCode.OK, secondClient.PutAsJsonAsync(endpoint, custom, json));
        Assert.Equal(custom with { Revision = 2 }, await a.GetFromJsonAsync<AppearanceSettings>(endpoint, json));
        Assert.Equal(AvatarSettings.Default, await a.GetFromJsonAsync<AvatarSettings>("/api/v1/settings/avatar", json));
        await using var restarted = api.Reopen();
        using var reopened = restarted.CreateClient();
        Authorize(reopened, await LoginAsync(reopened, account));
        Assert.Equal(custom with { Revision = 2 }, await reopened.GetFromJsonAsync<AppearanceSettings>(endpoint, json));
    }
}
