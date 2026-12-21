using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Dtos.HttpClientOptions;
using Soenneker.Extensions.Configuration;
using Soenneker.Cursor.CloudAgents.HttpClients.Abstract;
using Soenneker.Utils.HttpClientCache.Abstract;

namespace Soenneker.Cursor.CloudAgents.HttpClients;

///<inheritdoc cref="ICursorCloudAgentsOpenApiHttpClient"/>
public sealed class CursorCloudAgentsOpenApiHttpClient : ICursorCloudAgentsOpenApiHttpClient
{
    private readonly IHttpClientCache _httpClientCache;
    private readonly IConfiguration _config;
    private const string _cacheKeyPrefix = nameof(CursorCloudAgentsOpenApiHttpClient) + ":";
    private readonly string _cacheKey = string.Create(_cacheKeyPrefix.Length + 32, Guid.NewGuid(), static (buffer, id) =>
    {
        _cacheKeyPrefix.AsSpan().CopyTo(buffer);
        id.TryFormat(buffer[_cacheKeyPrefix.Length..], out _, "N");
    });

    private static readonly Uri _prodBaseAddress = new("https://api.cursor.com/");

    public CursorCloudAgentsOpenApiHttpClient(IHttpClientCache httpClientCache, IConfiguration config)
    {
        _httpClientCache = httpClientCache;
        _config = config;
    }

    public ValueTask<HttpClient> Get(CancellationToken cancellationToken = default)
    {
        return _httpClientCache.Get(_cacheKey, _config, static config =>
        {
            string? baseUrl = config["CloudAgents:ClientBaseUrl"];
            if (baseUrl is not null && (!baseUrl.EndsWith('/') || baseUrl.EndsWith("//", StringComparison.Ordinal)))
                baseUrl = string.Concat(baseUrl.AsSpan().TrimEnd('/'), "/");

            var apiKey = config.GetStringStrict("Cursor:ApiKey");
            string authHeaderName = config["CloudAgents:AuthHeaderName"] ?? "Authorization";
            string? template = config["CloudAgents:AuthHeaderValueTemplate"];
            string authHeaderValue = template is null ? "Bearer " + apiKey : template.Replace("{token}", apiKey, StringComparison.Ordinal);

            return new HttpClientOptions
            {
                BaseAddress = baseUrl is null ? _prodBaseAddress : new Uri(baseUrl),
                DefaultRequestHeaders = new Dictionary<string, string>
                {
                    {authHeaderName, authHeaderValue},
                }
            };
        }, cancellationToken);
    }

    public void Dispose()
    {
        _httpClientCache.RemoveSync(_cacheKey);
    }

    public ValueTask DisposeAsync()
    {
        return _httpClientCache.Remove(_cacheKey);
    }
}
