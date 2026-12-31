using System.Text;

namespace Aorus15GThermal.Core;

internal static class UpdateHttp
{
    private const int MaxRedirects = 5;

    public static HttpClient CreateClient(HttpMessageHandler? handler = null)
    {
        var httpHandler = handler ?? new HttpClientHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = System.Net.DecompressionMethods.All,
            UseCookies = false
        };
        return new HttpClient(httpHandler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromMinutes(10)
        };
    }

    public static async Task<HttpResponseMessage> GetAsync(
        HttpClient client,
        Uri initialUri,
        string accept,
        CancellationToken cancellationToken)
    {
        var current = initialUri;
        for (var redirect = 0; redirect <= MaxRedirects; redirect++)
        {
            if (!UpdateProtocol.IsAllowedGitHubUri(current))
                throw new UpdateException("La URL de actualización no pertenece a GitHub por HTTPS.");

            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            request.Headers.TryAddWithoutValidation("User-Agent", UpdateProtocol.UserAgent);
            request.Headers.TryAddWithoutValidation("Accept", accept);
            request.Headers.TryAddWithoutValidation("Cache-Control", "no-cache");

            var response = await client.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);

            var status = (int)response.StatusCode;
            if (status is 301 or 302 or 303 or 307 or 308)
            {
                var location = response.Headers.Location;
                response.Dispose();
                if (location is null)
                    throw new UpdateException("GitHub devolvió una redirección sin destino.");
                current = location.IsAbsoluteUri ? location : new Uri(current, location);
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                var code = status;
                response.Dispose();
                throw new UpdateException($"GitHub respondió HTTP {code}.");
            }

            return response;
        }

        throw new UpdateException("Demasiadas redirecciones al consultar GitHub.");
    }
}

public sealed class UpdateFeedClient
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly HttpClient _http;
    private readonly Uri _feedUri;
    private readonly TimeSpan _timeout;

    public UpdateFeedClient(HttpClient http, Uri? feedUri = null, TimeSpan? timeout = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _feedUri = feedUri ?? new Uri(UpdateProtocol.FeedUrl);
        _timeout = timeout ?? TimeSpan.FromSeconds(20);
    }

    public async Task<UpdateManifest> GetManifestAsync(CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        try
        {
            using var response = await UpdateHttp.GetAsync(
                _http, _feedUri, "application/json", timeout.Token).ConfigureAwait(false);

            if (response.Content.Headers.ContentLength is long declared &&
                declared > UpdateProtocol.MaxManifestBytes)
                throw new UpdateException("El manifiesto supera el tamaño máximo permitido.");

            await using var stream = await response.Content
                .ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var block = new byte[16 * 1024];
            int read;
            while ((read = await stream.ReadAsync(block, timeout.Token).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > UpdateProtocol.MaxManifestBytes)
                    throw new UpdateException("El manifiesto supera el tamaño máximo permitido.");
                buffer.Write(block, 0, read);
            }

            string json;
            try
            {
                json = StrictUtf8.GetString(buffer.GetBuffer(), 0, checked((int)buffer.Length));
            }
            catch (DecoderFallbackException ex)
            {
                throw new UpdateException("El manifiesto no está codificado en UTF-8 válido.", ex);
            }
            return UpdateManifestParser.Parse(json);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new UpdateException("La comprobación tardó demasiado. Inténtalo de nuevo.");
        }
    }
}
