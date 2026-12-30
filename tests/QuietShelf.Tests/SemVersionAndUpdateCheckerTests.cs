using System.Net;
using System.Text;
using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Updates;
using QuietShelf.Core.Versioning;
using QuietShelf.Services.Network;
using QuietShelf.Services.Updates;

namespace QuietShelf.Tests;

public sealed class SemVersionAndUpdateCheckerTests : IDisposable
{
    private readonly string _tempDir;

    public SemVersionAndUpdateCheckerTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"quietshelf-update-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void SemVersion_ParsesAndOrdersCorrectly()
    {
        Assert.True(SemVersion.TryParse("v0.1.0", out SemVersion? a));
        Assert.True(SemVersion.TryParse("0.1.1", out SemVersion? b));
        Assert.True(SemVersion.TryParse("0.16.0-alpha.4", out SemVersion? alpha4));
        Assert.True(SemVersion.TryParse("0.16.0-alpha.5", out SemVersion? alpha5));
        Assert.True(SemVersion.TryParse("0.16.0", out SemVersion? stable));
        Assert.False(SemVersion.TryParse("junk", out _));
        Assert.False(SemVersion.TryParse("v01.0.0", out _));

        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.NotNull(alpha4);
        Assert.NotNull(alpha5);
        Assert.NotNull(stable);

        Assert.True(b > a);
        Assert.True(alpha5 > alpha4);
        Assert.True(stable > alpha5);
    }

    [Fact]
    public void IsNewer_MatchesUnifiedFamilyRules()
    {
        IReadOnlyList<string> tags = ["0.16.0-alpha.4", "0.16.0-alpha.3", "0.15.0"];

        Assert.False(UpdateCheckerService.IsNewer(tags, "0.16.0-alpha.4"));
        Assert.True(UpdateCheckerService.IsNewer(tags, "0.16.0-alpha.3"));
        Assert.False(UpdateCheckerService.IsNewer(tags, "0.17.0-dev.202612301600"));
        Assert.True(UpdateCheckerService.IsNewer(tags, "0.1.0"));
        Assert.False(UpdateCheckerService.IsNewer(tags, "0.16.0-alpha.5"));
        Assert.False(UpdateCheckerService.IsNewer([], "0.16.0-alpha.4"));
    }

    [Fact]
    public void StateFrom_SuppressesStaleCacheAfterUpgrade()
    {
        var defaultFile = new UpdateFile { Latest = "0.1.0" };
        Assert.False(UpdateCheckerService.StateFrom(defaultFile, "0.2.0").Newer);

        var upgradedFile = new UpdateFile { Latest = "0.2.0", Newer = true };
        Assert.False(UpdateCheckerService.StateFrom(upgradedFile, "0.2.0").Newer);

        var genuinelyNewer = new UpdateFile { Latest = "0.3.0", Newer = true };
        Assert.True(UpdateCheckerService.StateFrom(genuinelyNewer, "0.2.0").Newer);
    }

    [Fact]
    public async Task CheckNowAsync_WhenNetworkDisabled_NeverSendsHttpRequest()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        var gate = new NetworkConsentGate(client);
        var checker = new UpdateCheckerService(_tempDir, "0.1.0", gate, () => 1_700_000_000);

        UpdateState state = await checker.CheckNowAsync();

        Assert.Equal(0, handler.CallCount);
        Assert.False(state.Newer);
        Assert.NotNull(state.Error);
        Assert.Contains("Network access is disabled", state.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CheckNowAsync_IgnoresDraftsAndPersistsVerdictAtomically()
    {
        const string json = """
        [
          { "tag_name": "v0.3.0", "html_url": "https://github.com/NetworkOptional/QuietShelf/releases/tag/v0.3.0", "draft": true },
          { "tag_name": "v0.2.0", "html_url": "https://github.com/NetworkOptional/QuietShelf/releases/tag/v0.2.0", "draft": false },
          { "tag_name": "v0.1.0", "html_url": "https://github.com/NetworkOptional/QuietShelf/releases/tag/v0.1.0", "draft": false }
        ]
        """;

        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        using var client = new HttpClient(handler);
        var gate = new NetworkConsentGate(client);
        gate.SetGlobalNetworkEnabled(true);
        gate.SetScopeAllowed(NetworkFeatureScope.UpdateCheck, true);

        var checker = new UpdateCheckerService(_tempDir, "0.1.0", gate, () => 1_700_000_123);
        UpdateState state = await checker.CheckNowAsync();

        Assert.Equal(1, handler.CallCount);
        Assert.True(state.Newer);
        Assert.Equal("0.2.0", state.Latest);
        Assert.Equal("https://github.com/NetworkOptional/QuietShelf/releases/tag/v0.2.0", state.Url);
        Assert.Equal(1_700_000_123, state.CheckedAt);
        Assert.Null(state.Error);

        UpdateFile persisted = checker.LoadSettings();
        Assert.True(persisted.Newer);
        Assert.Equal("0.2.0", persisted.Latest);
    }

    [Fact]
    public void SaveConsentAndInterval_RejectsInvalidInterval()
    {
        using var client = new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        var gate = new NetworkConsentGate(client);
        var checker = new UpdateCheckerService(_tempDir, "0.1.0", gate);

        Assert.Throws<ArgumentOutOfRangeException>(() => checker.SaveConsentAndInterval(true, 42));
    }
}

internal sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
{
    public int CallCount { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        CallCount++;
        return Task.FromResult(responder(request));
    }
}
