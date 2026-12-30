using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Focus.Agent.Sync;
using Focus.Appearance;
using Focus.Desktop.Services;
using Focus.Desktop.ViewModels;

namespace Focus.Desktop.Tests;

public sealed class ClientTests
{
    [Fact]
    public void NamedThemePresetsAreDistinctAndReadable()
    {
        Assert.Equal(5, AppearancePreset.All.Count);
        foreach (var preset in AppearancePreset.All)
        {
            var palette = preset.Settings.Palette();
            Assert.True(ThemeColors.IsReadable(palette.Background, palette.Surface, palette.Text, palette.Accent));
            Assert.Same(preset, Assert.Single(AppearancePreset.All,
                item => item.Matches(preset.Settings with { Revision = 42 })));
        }
    }

    [Fact]
    public async Task LoginRefreshAndRevocationUseTheSameServerCredentials()
    {
        const string account = "00000000-0000-0000-0000-000000000001";
        using var handler = new Replies(
            Reply(HttpStatusCode.OK, """{"accessToken":"first","refreshToken":"refresh-first","expiresIn":900}"""),
            Reply(HttpStatusCode.OK, $$"""{"id":"{{account}}","displayName":"Fixture","email":"user@example.invalid"}"""),
            Reply(HttpStatusCode.Unauthorized),
            Reply(HttpStatusCode.OK, """{"accessToken":"second","refreshToken":"refresh-second","expiresIn":900}"""),
            Reply(HttpStatusCode.OK, """{"items":[],"totalCount":0}"""),
            Reply(HttpStatusCode.NoContent));
        using var api = Open(handler);
        var saved = new List<string>();
        api.Agent.RefreshTokenChanged = saved.Add;

        Assert.Equal(Guid.Parse(account), (await api.SignInAsync("user@example.invalid", "synthetic input", default)).Id);
        Assert.Empty((await api.SessionsAsync(1, default)).Items);
        await api.Agent.SignOutAsync(default);

        Assert.Equal(new[] { "refresh-first", "refresh-second" }, saved);
        Assert.Equal(new[] { null, "first", "first", null, "second", "second" }, handler.Credentials);
        Assert.Equal("/api/v1/auth/logout", handler.Paths[^1]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => api.Agent.GetAsync<DesktopAccount>("api/v1/auth/me", default));
    }

    [Fact]
    public async Task UnauthorizedLoginAndUnavailableServerAreDifferentFailures()
    {
        using var rejected = Open(new Replies(Reply(HttpStatusCode.Unauthorized)));
        Assert.True(DesktopApi.IsUnauthorized(await Assert.ThrowsAsync<RemoteFailure>(() =>
            rejected.SignInAsync("user@example.invalid", "synthetic input", default))));
        using var offline = Open(new Replies(Reply(HttpStatusCode.ServiceUnavailable)));
        var error = await Assert.ThrowsAsync<RemoteFailure>(() => offline.CheckReadyAsync(default));
        Assert.False(DesktopApi.IsUnauthorized(error));
        Assert.True(error.IsTransient);
    }

    [Fact]
    public async Task CloudLoginWaitsForReadinessAndDoesNotReplayCredentials()
    {
        using var handler = new Replies(
            new TaskCanceledException("Cold connection"),
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>Starting</html>", Encoding.UTF8, "text/html") },
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("Healthy") },
            Reply(HttpStatusCode.Unauthorized));
        using var api = Open(handler);
        var directory = Directory.CreateTempSubdirectory("focus-cold-start-");
        try
        {
            var connection = new DesktopConnection(api, new RememberedLogin(directory.FullName, new Uri("https://fixture.example.invalid/")));
            var error = await Assert.ThrowsAsync<RemoteFailure>(() =>
                connection.SignInAsync("user@example.invalid", "synthetic input", remember: false, default));
            Assert.Equal(HttpStatusCode.Unauthorized, error.Status);
            Assert.Equal(new[] { "/health/ready", "/health/ready", "/health/ready", "/api/v1/auth/login" }, handler.Paths);
            Assert.All(handler.Bodies.Take(3), body => Assert.Null(body));
        }
        finally { directory.Delete(); }
    }

    [Fact]
    public async Task LocalReadinessFailureReturnsImmediately()
    {
        using var handler = new Replies(Reply(HttpStatusCode.ServiceUnavailable));
        using var api = new DesktopApi(new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:8080/") }, TimeProvider.System);
        var error = await Assert.ThrowsAsync<RemoteFailure>(() => api.WaitForReadyAsync(default));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.Status);
        Assert.Single(handler.Paths);
    }

    [Fact]
    public async Task ATimeoutDoesNotReplaySessionCreation()
    {
        using var handler = new Replies(
            Reply(HttpStatusCode.OK, """{"accessToken":"access","refreshToken":"refresh","expiresIn":900}"""),
            Reply(HttpStatusCode.OK, """{"id":"00000000-0000-0000-0000-000000000001"}"""),
            new TaskCanceledException("Unconfirmed fixture response"));
        using var api = Open(handler);
        await api.Agent.SignInAsync("user@example.invalid", "synthetic input", default);
        await Assert.ThrowsAsync<TaskCanceledException>(() => api.CreateAsync(60, null, [], default));
        Assert.Single(handler.Paths, path => path == "/api/v1/sessions");
    }

    [Fact]
    public async Task PollKeepsDesktopControlsEnabledAndSerializesSessionCreation()
    {
        const string session = "00000000-0000-0000-0000-000000000002";
        const string page = """{"items":[],"totalCount":0}""";
        const string avatar = """{"visibility":"Hidden","intensity":"Balanced"}""";
        const string appearance = """{"mode":"Light","custom":null,"revision":0}""";
        var finishRefresh = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var handler = new Replies(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("Healthy") },
            Reply(HttpStatusCode.OK, """{"accessToken":"access","refreshToken":"refresh","expiresIn":900}"""),
            Reply(HttpStatusCode.OK, """{"id":"00000000-0000-0000-0000-000000000001"}"""),
            Reply(HttpStatusCode.OK, "{}"),
            Reply(HttpStatusCode.OK, avatar),
            Reply(HttpStatusCode.OK, appearance),
            Reply(HttpStatusCode.OK, page),
            Reply(HttpStatusCode.OK, page),
            (Func<CancellationToken, Task<HttpResponseMessage>>)(async ct =>
            {
                await finishRefresh.Task.WaitAsync(ct);
                return Reply(HttpStatusCode.OK, "{}");
            }),
            Reply(HttpStatusCode.OK, avatar),
            Reply(HttpStatusCode.OK, appearance),
            Reply(HttpStatusCode.Created, $$"""{"id":"{{session}}","status":"Planned","goals":[]}"""),
            Reply(HttpStatusCode.OK, page),
            Reply(HttpStatusCode.NoContent));
        var directory = Directory.CreateTempSubdirectory("focus-polling-");
        var workspace = new DesktopWorkspace(directory.FullName, _ => Open(handler));
        var model = new DesktopViewModel(workspace, new SettingsFile(directory.FullName));
        try
        {
            await model.SignInAsync("user@example.invalid", "synthetic input", new DesktopSettings(RememberLogin: false));
            Assert.True(model.SignedIn);
            var refresh = model.PollAsync();
            Assert.False(refresh.IsCompleted);
            Assert.True(model.CanOpenSettings);
            Assert.True(model.CanCreate);
            Assert.True(model.CanUse);
            Assert.Same(Task.CompletedTask, model.PollAsync());
            var requestsBeforeCreate = handler.Paths.Count;

            var create = model.CreateAsync();
            Assert.False(create.IsCompleted);
            Assert.False(model.CanCreate);
            Assert.Same(Task.CompletedTask, model.CreateAsync());
            Assert.Equal(requestsBeforeCreate, handler.Paths.Count);
            finishRefresh.TrySetResult();
            await Task.WhenAll(refresh, create).WaitAsync(limit.Token);

            Assert.Equal(Guid.Parse(session), model.Session?.Id);
            Assert.True(model.CanCreate);
            Assert.True(model.CanOpenSettings);
            Assert.Equal("Connected", model.ConnectionStatus);
            Assert.Equal("", model.Message);
        }
        finally
        {
            finishRefresh.TrySetResult();
            await model.CloseAsync();
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RevokingCameraUsesOnlyTheCameraField()
    {
        using var handler = new Replies(
            Reply(HttpStatusCode.OK, """{"accessToken":"access","refreshToken":"refresh","expiresIn":900}"""),
            Reply(HttpStatusCode.OK, """{"id":"00000000-0000-0000-0000-000000000001"}"""),
            Reply(HttpStatusCode.OK, """{"telemetryEnabled":true,"cameraEnabled":false}"""));
        using var api = Open(handler);
        await api.Agent.SignInAsync("user@example.invalid", "synthetic input", default);
        var response = await api.UpdatePrivacyAsync(camera: true, enabled: false, default);
        using var body = JsonDocument.Parse(handler.Bodies[^1]!);
        Assert.Single(body.RootElement.EnumerateObject());
        Assert.False(body.RootElement.GetProperty("cameraEnabled").GetBoolean());
        Assert.True(response.TelemetryEnabled);
    }

    [Fact]
    public void RememberedCredentialIsProtectedAndScopedToTheEndpoint()
    {
        var directory = Directory.CreateTempSubdirectory("focus-login-tests-");
        try
        {
            var origin = new Uri("https://one.example.invalid/");
            const string sample = "synthetic fixture for the Windows vault";
            var saved = new RememberedLogin(directory.FullName, origin);
            saved.Write(sample);
            Assert.Equal(sample, saved.Read());
            Assert.DoesNotContain(sample, File.ReadAllText(Assert.Single(directory.GetFiles("*.bin")).FullName));
            Assert.Null(new RememberedLogin(directory.FullName, new Uri("https://two.example.invalid/")).Read());
            saved.Clear();
            Assert.Null(saved.Read());
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("http://server.example.invalid/")]
    [InlineData("https://server.example.invalid/api")]
    [InlineData("https://user@server.example.invalid/")]
    public void EndpointRejectsCredentialsPathsAndInsecureRemoteHttp(string address) =>
        Assert.Throws<ArgumentException>(() => AgentApi.ParseOrigin(address));

    private static DesktopApi Open(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://fixture.example.invalid/") }, TimeProvider.System);

    private static HttpResponseMessage Reply(HttpStatusCode status, string? json = null) =>
        new(status) { Content = json is null ? null : new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class Replies(params object[] responses) : HttpMessageHandler
    {
        internal List<string> Paths { get; } = [];
        internal List<string?> Credentials { get; } = [];
        internal List<string?> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = responses[Paths.Count];
            Paths.Add(request.RequestUri!.AbsolutePath);
            Credentials.Add(request.Headers.Authorization?.Parameter);
            Bodies.Add(request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken));
            return response switch
            {
                Exception error => throw error,
                Func<CancellationToken, Task<HttpResponseMessage>> respond => await respond(cancellationToken),
                _ => (HttpResponseMessage)response
            };
        }
    }
}
