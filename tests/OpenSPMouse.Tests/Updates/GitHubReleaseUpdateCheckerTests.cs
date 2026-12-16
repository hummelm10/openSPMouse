using System.Net;
using System.Net.Http;
using System.Text;
using OpenSPMouse.App.Updates;

namespace OpenSPMouse.Tests.Updates;

public sealed class GitHubReleaseUpdateCheckerTests
{
    [Fact]
    public async Task NewerPublicReleaseOffersItsGitHubPageWithoutCredentials()
    {
        var handler = new StubHandler(_ => JsonResponse(
            """{"tag_name":"v1.3.0","html_url":"https://github.com/hummelm10/openSPMouse/releases/tag/v1.3.0"}"""));
        using var client = new HttpClient(handler);

        var update = await new GitHubReleaseUpdateChecker(client).CheckAsync(Version("1.2.9"));

        Assert.NotNull(update);
        Assert.Equal("v1.3.0", update.Tag);
        Assert.Equal("1.3.0", update.Version.ToString());
        Assert.Equal("https://github.com/hummelm10/openSPMouse/releases/tag/v1.3.0",
            update.ReleasePage.AbsoluteUri);
        Assert.Equal(GitHubReleaseUpdateChecker.LatestReleaseEndpoint, handler.RequestUri);
        Assert.True(handler.HasUserAgent);
        Assert.True(handler.AcceptsGitHubJson);
        Assert.False(handler.HasAuthorization);
    }

    [Theory]
    [InlineData("v1.2.9")]
    [InlineData("v1.2.8")]
    public async Task CurrentOrOlderReleaseDoesNotPrompt(string tag)
    {
        using var client = new HttpClient(new StubHandler(_ => JsonResponse(
            $$"""{"tag_name":"{{tag}}","html_url":"https://github.com/hummelm10/openSPMouse/releases/tag/{{tag}}"}""")));

        Assert.Null(await new GitHubReleaseUpdateChecker(client).CheckAsync(Version("1.2.9")));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"tag_name\":\"release-five\",\"html_url\":\"https://github.com/hummelm10/openSPMouse/releases/tag/release-five\"}")]
    [InlineData("{\"tag_name\":\"v1.3.0\",\"html_url\":\"https://example.com/download\"}")]
    [InlineData("{\"tag_name\":\"v1.3.0\",\"html_url\":\"https://github.com/another/repo/releases/tag/v1.3.0\"}")]
    public async Task MalformedOrWrongReleaseDataDoesNotPrompt(string body)
    {
        using var client = new HttpClient(new StubHandler(_ => JsonResponse(body)));

        Assert.Null(await new GitHubReleaseUpdateChecker(client).CheckAsync(Version("1.2.9")));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task PrivateOrInaccessibleReleaseDoesNotPrompt(HttpStatusCode status)
    {
        using var client = new HttpClient(new StubHandler(_ => new HttpResponseMessage(status)));

        Assert.Null(await new GitHubReleaseUpdateChecker(client).CheckAsync(Version("1.2.9")));
    }

    [Fact]
    public async Task NotificationIsPostedToUiContextRatherThanCalledOnNetworkThread()
    {
        using var client = new HttpClient(new StubHandler(_ => JsonResponse(
            """{"tag_name":"v1.3.0","html_url":"https://github.com/hummelm10/openSPMouse/releases/tag/v1.3.0"}""")));
        var checker = new GitHubReleaseUpdateChecker(client);
        var ui = new QueuedSynchronizationContext();
        var uiThread = 0;
        var offered = false;

        await Task.Run(() => UpdatePromptCoordinator.CheckAndPostAsync(checker,
            Version("1.2.9"), ui, _ =>
            {
                Assert.Equal(uiThread, Environment.CurrentManagedThreadId);
                offered = true;
            }));

        Assert.False(offered);
        Assert.Equal(1, ui.PendingCount);
        uiThread = Environment.CurrentManagedThreadId;
        ui.DrainOnCurrentThread();
        Assert.True(offered);
    }

    [Fact]
    public async Task ClosingBeforeUiDeliverySuppressesThePrompt()
    {
        using var client = new HttpClient(new StubHandler(_ => JsonResponse(
            """{"tag_name":"v1.3.0","html_url":"https://github.com/hummelm10/openSPMouse/releases/tag/v1.3.0"}""")));
        using var stop = new CancellationTokenSource();
        var ui = new QueuedSynchronizationContext();
        var offered = false;

        await UpdatePromptCoordinator.CheckAndPostAsync(new GitHubReleaseUpdateChecker(client),
            Version("1.2.9"), ui, _ => offered = true, stop.Token);
        Assert.Equal(1, ui.PendingCount);
        stop.Cancel();
        ui.DrainOnCurrentThread();

        Assert.False(offered);
    }

    [Fact]
    public void OnlyExplicitStableBuildsWithSemanticVersionsCheckReleases()
    {
        Assert.False(InstalledBuild.TryGetStableVersion("development", "5.0.0", out _));
        Assert.False(InstalledBuild.TryGetStableVersion(null, "5.0.0", out _));
        Assert.False(InstalledBuild.TryGetStableVersion("stable", "1.0.0.0", out _));
        Assert.True(InstalledBuild.TryGetStableVersion("stable", "0.1.0+commit", out var version));
        Assert.Equal("0.1.0", version.ToString());
    }

    [Fact]
    public void SemanticVersionsOrderPreReleasesAndIgnoreBuildMetadata()
    {
        Assert.True(Version("1.0.0-alpha.2").CompareTo(Version("1.0.0-alpha.10")) < 0);
        Assert.True(Version("1.0.0-alpha.10").CompareTo(Version("1.0.0-rc.1")) < 0);
        Assert.True(Version("1.0.0-rc.1").CompareTo(Version("1.0.0")) < 0);
        Assert.Equal(0, Version("1.0.0+local").CompareTo(Version("v1.0.0+release")));
        Assert.False(SemanticVersion.TryParse("v1.2", out _));
        Assert.False(SemanticVersion.TryParse("v01.2.3", out _));
    }

    private static SemanticVersion Version(string text)
    {
        Assert.True(SemanticVersion.TryParse(text, out var version));
        return version;
    }

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        internal Uri? RequestUri { get; private set; }
        internal bool HasUserAgent { get; private set; }
        internal bool AcceptsGitHubJson { get; private set; }
        internal bool HasAuthorization { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            HasUserAgent = request.Headers.UserAgent.Count > 0;
            AcceptsGitHubJson = request.Headers.Accept.Any(value =>
                value.MediaType == "application/vnd.github+json");
            HasAuthorization = request.Headers.Authorization is not null;
            return Task.FromResult(response(request));
        }
    }

    private sealed class QueuedSynchronizationContext : SynchronizationContext
    {
        private readonly Queue<(SendOrPostCallback Callback, object? State)> _pending = new();
        internal int PendingCount { get { lock (_pending) return _pending.Count; } }

        public override void Post(SendOrPostCallback callback, object? state)
        {
            lock (_pending) _pending.Enqueue((callback, state));
        }

        internal void DrainOnCurrentThread()
        {
            while (true)
            {
                (SendOrPostCallback Callback, object? State) next;
                lock (_pending)
                {
                    if (_pending.Count == 0) return;
                    next = _pending.Dequeue();
                }
                next.Callback(next.State);
            }
        }
    }
}
