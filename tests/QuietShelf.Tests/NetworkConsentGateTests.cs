using System.Net;
using QuietShelf.Core.Interfaces;
using QuietShelf.Services.Network;

namespace QuietShelf.Tests;

public sealed class NetworkConsentGateTests
{
    [Fact]
    public async Task SendAsync_DefaultState_BlocksAllRequests()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        var gate = new NetworkConsentGate(client);

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/NetworkOptional/QuietShelf/releases");
        var context = new NetworkRequestContext(NetworkFeatureScope.UpdateCheck, request.RequestUri!, "Test");

        NetworkBlockedException ex = await Assert.ThrowsAsync<NetworkBlockedException>(
            () => gate.SendAsync(request, context));

        Assert.Equal(NetworkFeatureScope.UpdateCheck, ex.Scope);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task SendAsync_GlobalEnabledButScopeDisabled_BlocksRequest()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        var gate = new NetworkConsentGate(client);
        gate.SetGlobalNetworkEnabled(true);

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://www.doesitplay.org/");
        var context = new NetworkRequestContext(NetworkFeatureScope.DoesItPlayLookup, request.RequestUri!, "Test");

        await Assert.ThrowsAsync<NetworkBlockedException>(() => gate.SendAsync(request, context));
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task SendAsync_NonHttpsUri_IsRefusedEvenWhenAllowed()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        var gate = new NetworkConsentGate(client);
        gate.SetGlobalNetworkEnabled(true);
        gate.SetScopeAllowed(NetworkFeatureScope.MetadataLookup, true);

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://example.com/game");
        var context = new NetworkRequestContext(NetworkFeatureScope.MetadataLookup, request.RequestUri!, "Test");

        await Assert.ThrowsAsync<NetworkBlockedException>(() => gate.SendAsync(request, context));
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task SendAsync_PromptDeclined_BlocksRequest()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        var gate = new NetworkConsentGate(client, requestPrompt: (_, _) => Task.FromResult(false));
        gate.SetGlobalNetworkEnabled(true);
        gate.SetScopeAllowed(NetworkFeatureScope.UpdateCheck, true);

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/NetworkOptional/QuietShelf/releases");
        var context = new NetworkRequestContext(NetworkFeatureScope.UpdateCheck, request.RequestUri!, "Test");

        await Assert.ThrowsAsync<NetworkBlockedException>(() => gate.SendAsync(request, context));
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task SendAsync_ApprovedHttpsRequest_Succeeds()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        var gate = new NetworkConsentGate(client, requestPrompt: (_, _) => Task.FromResult(true));
        gate.SetGlobalNetworkEnabled(true);
        gate.SetScopeAllowed(NetworkFeatureScope.UpdateCheck, true);

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/NetworkOptional/QuietShelf/releases");
        var context = new NetworkRequestContext(NetworkFeatureScope.UpdateCheck, request.RequestUri!, "Test");

        using HttpResponseMessage response = await gate.SendAsync(request, context);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, handler.CallCount);
    }
}
