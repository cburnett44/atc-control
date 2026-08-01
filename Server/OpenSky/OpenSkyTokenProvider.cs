using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Server.OpenSky;

public sealed class OpenSkyTokenProvider(HttpClient httpClient, IMemoryCache cache, IOptions<OpenSkyOptions> options, ILogger<OpenSkyTokenProvider> logger)
{
    private const string CacheKey = "OpenSkyAccessToken";
    private readonly HttpClient httpClient = httpClient;
    private readonly IMemoryCache cache = cache;
    private readonly OpenSkyOptions options = options.Value;
    private readonly ILogger<OpenSkyTokenProvider> logger = logger;
    private readonly SemaphoreSlim refreshGate = new(1, 1);

    public async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (!options.HasCredentials)
        {
            return null;
        }

        if (cache.TryGetValue(CacheKey, out string? token) && !string.IsNullOrWhiteSpace(token))
        {
            return token;
        }

        await refreshGate.WaitAsync(cancellationToken);
        try
        {
            if (cache.TryGetValue(CacheKey, out token) && !string.IsNullOrWhiteSpace(token))
            {
                return token;
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, options.AuthTokenUrl)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = options.ClientId!,
                    ["client_secret"] = options.ClientSecret!
                })
            };

            using var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var payload = await response.Content.ReadFromJsonAsync<OpenSkyTokenResponse>(cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException("OpenSky token response was empty.");

            if (string.IsNullOrWhiteSpace(payload.AccessToken))
            {
                throw new InvalidOperationException("OpenSky token response did not include an access token.");
            }

            var cacheDuration = TimeSpan.FromSeconds(Math.Max(payload.ExpiresIn - 30, 30));
            cache.Set(CacheKey, payload.AccessToken, cacheDuration);

            return payload.AccessToken;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Failed to obtain an OpenSky access token.");
            throw;
        }
        finally
        {
            refreshGate.Release();
        }
    }

    private sealed record OpenSkyTokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}