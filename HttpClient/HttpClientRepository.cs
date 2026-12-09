using HttpClient.Exceptions;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace HttpClient;

public class HttpClientRepository(IHttpClientFactory httpClientFactory)
{
    // OSM and Nominatim require a User-Agent that identifies the app; generic or
    // spoofed ones get blocked (see osm.wiki/Blocked for the tile policy).
    public const string AppUserAgent =
        "OpenSpritpreise/1.0 (https://github.com/q-g-j/OpenSpritpreise)";

    public async Task<string> GetAsync(string url, CancellationToken cancellationToken = default)
    {
        var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Add("User-Agent",
            AppUserAgent);
        client.Timeout = TimeSpan.FromMilliseconds(8000);

        HttpResponseMessage? response = null;

        try
        {
            response = await client.GetAsync(url, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Cancellation is not a connection error — let it through as-is.
            throw;
        }
        catch (Exception ex)
        {
            throw new HttpClientException(ex.Message, ex);
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new BadStatuscodeException(response.StatusCode, response.ReasonPhrase!);
        }

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }
}