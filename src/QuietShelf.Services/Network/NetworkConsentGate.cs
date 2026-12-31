using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using QuietShelf.Core.Interfaces;

namespace QuietShelf.Services.Network;

public sealed class NetworkBlockedException(string message, NetworkFeatureScope scope)
    : InvalidOperationException(message)
{
    public NetworkFeatureScope Scope { get; } = scope;
}

/// <summary>
/// Enforces QuietShelf's offline-by-default privacy contract: blocks all requests until global and feature-scoped
/// consent are granted, requires HTTPS and disables automatic HTTP redirects.
/// </summary>
public sealed class NetworkConsentGate : INetworkConsentGate
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<NetworkConsentGate>? _logger;
    private readonly Func<NetworkRequestContext, CancellationToken, Task<bool>>? _requestPrompt;
    private readonly ConcurrentDictionary<NetworkFeatureScope, bool> _allowedScopes = new();
    private volatile bool _globalNetworkEnabled;

    public NetworkConsentGate(
        HttpClient httpClient,
        ILogger<NetworkConsentGate>? logger = null,
        Func<NetworkRequestContext, CancellationToken, Task<bool>>? requestPrompt = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
        _logger = logger;
        _requestPrompt = requestPrompt;
    }

    public bool IsGlobalNetworkEnabled => _globalNetworkEnabled;

    public void SetGlobalNetworkEnabled(bool enabled)
    {
        _globalNetworkEnabled = enabled;
    }

    public bool IsScopeAllowed(NetworkFeatureScope scope)
    {
        return _allowedScopes.TryGetValue(scope, out bool allowed) && allowed;
    }

    public void SetScopeAllowed(NetworkFeatureScope scope, bool allowed)
    {
        _allowedScopes[scope] = allowed;
    }

    public async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        NetworkRequestContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!_globalNetworkEnabled)
        {
            throw new NetworkBlockedException(
                "Network access is disabled. Turn on Allow Network Lookups to send this request.",
                context.Scope);
        }

        if (!IsScopeAllowed(context.Scope))
        {
            throw new NetworkBlockedException(
                $"Network access for {context.Scope} is disabled in settings.",
                context.Scope);
        }

        Uri? target = request.RequestUri ?? context.TargetUri;
        if (target is null || !string.Equals(target.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new NetworkBlockedException(
                "QuietShelf allows outbound HTTPS requests only.",
                context.Scope);
        }

        if (_requestPrompt is not null)
        {
            bool approved = await _requestPrompt(context, cancellationToken);
            if (!approved)
            {
                throw new NetworkBlockedException(
                    "Outbound network request was declined by the user.",
                    context.Scope);
            }
        }

        if (_logger?.IsEnabled(LogLevel.Information) == true)
        {
            _logger.LogInformation("Sending approved {Scope} HTTPS request to {Host}.", context.Scope, target.Host);
        }
        return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
    }

    public static HttpClient CreateDefaultHttpClient(string appVersion)
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
        };

        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"quietshelf/{appVersion}");
        return client;
    }
}
