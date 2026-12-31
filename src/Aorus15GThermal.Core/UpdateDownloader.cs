using System.Security.Cryptography;

namespace Aorus15GThermal.Core;

public sealed record UpdateDownloadProgress(long BytesReceived, long TotalBytes)
{
    public double Fraction => TotalBytes > 0
        ? Math.Clamp((double)BytesReceived / TotalBytes, 0, 1)
        : 0;
}

public sealed class UpdateDownloader
{
    private readonly HttpClient _http;

    public UpdateDownloader(HttpClient http)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
    }

    /// <summary>
    /// Descarga un instalador ya validado por el manifiesto. Escribe en un .part,
    /// comprueba tamaño y SHA-256, y solo entonces lo mueve al destino final.
    /// </summary>
    public async Task DownloadAsync(
        UpdateManifest manifest,
        string destinationPath,
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (string.IsNullOrWhiteSpace(destinationPath))
            throw new ArgumentException("Ruta de destino vacía.", nameof(destinationPath));

        var installer = manifest.Installer;
        if (!UpdateProtocol.IsValidSha256(installer.Sha256) || installer.Size <= 0 ||
            installer.Size > UpdateProtocol.MaxAssetBytes)
            throw new UpdateException("El activo del instalador no es válido.");

        var fullPath = Path.GetFullPath(destinationPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var partialPath = fullPath + ".part";

        try
        {
            using var response = await UpdateHttp.GetAsync(
                _http, new Uri(installer.Url), "application/octet-stream", cancellationToken)
                .ConfigureAwait(false);

            if (response.Content.Headers.ContentLength is long declared && declared != installer.Size)
                throw new UpdateException(
                    $"El tamaño anunciado por el servidor ({declared}) no coincide con el manifiesto ({installer.Size}).");

            await using var source = await response.Content
                .ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var destination = new FileStream(
                partialPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                80 * 1024,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[80 * 1024];
            long total = 0;
            var lastPercent = -1;
            int read;
            while ((read = await source.ReadAsync(
                buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
            {
                total += read;
                if (total > installer.Size || total > UpdateProtocol.MaxAssetBytes)
                    throw new UpdateException("El servidor envió más datos de los indicados por el manifiesto.");
                await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                hash.AppendData(buffer, 0, read);

                var percent = (int)Math.Min(100L, total * 100L / installer.Size);
                if (percent != lastPercent)
                {
                    lastPercent = percent;
                    progress?.Report(new UpdateDownloadProgress(total, installer.Size));
                }
            }

            await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
            if (total != installer.Size)
                throw new UpdateException(
                    $"La descarga está incompleta: se recibieron {total} de {installer.Size} bytes.");

            var digest = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
            if (!string.Equals(digest, installer.Sha256, StringComparison.Ordinal))
                throw new UpdateException("El SHA-256 del instalador descargado no coincide con el manifiesto.");

            destination.Close();
            File.Move(partialPath, fullPath, overwrite: true);
            progress?.Report(new UpdateDownloadProgress(installer.Size, installer.Size));
        }
        catch
        {
            try
            {
                if (File.Exists(partialPath)) File.Delete(partialPath);
            }
            catch
            {
                // El archivo .part se limpiará en la siguiente descarga si no se pudo borrar.
            }
            throw;
        }
    }

    public static async Task<bool> VerifyFileAsync(
        string path,
        long expectedSize,
        string expectedSha256,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
        if (expectedSize <= 0 || !UpdateProtocol.IsValidSha256(expectedSha256)) return false;
        if (new FileInfo(path).Length != expectedSize) return false;

        var actual = await ComputeSha256Async(path, cancellationToken).ConfigureAwait(false);
        return string.Equals(actual, expectedSha256, StringComparison.Ordinal);
    }

    public static async Task<string> ComputeSha256Async(
        string path,
        CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            80 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[80 * 1024];
        int read;
        while ((read = await stream.ReadAsync(
            buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
            hash.AppendData(buffer, 0, read);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
}
