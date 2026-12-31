using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aorus15GThermal.Core;

public class UpdateException : Exception
{
    public UpdateException(string message) : base(message)
    {
    }

    public UpdateException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

public sealed class UpdateAsset
{
    public string FileName { get; init; } = string.Empty;
    public string Url { get; init; } = string.Empty;
    public long Size { get; init; }
    public string Sha256 { get; init; } = string.Empty;
}

public sealed class UpdateManifest
{
    public int SchemaVersion { get; init; }
    public string AppId { get; init; } = string.Empty;
    public Version Version { get; init; } = new(0, 0, 0);
    public string VersionText => UpdateProtocol.VersionText(Version);
    public string Tag { get; init; } = string.Empty;
    public string Channel { get; init; } = string.Empty;
    public DateTimeOffset PublishedAt { get; init; }
    public string ReleasePage { get; init; } = string.Empty;
    public UpdateAsset Installer { get; init; } = new();
    public UpdateAsset PortableZip { get; init; } = new();
    public UpdateAsset PortableExe { get; init; } = new();
}

public static class UpdateManifestParser
{
    private static readonly Regex VersionPattern =
        new("^(0|[1-9][0-9]*)\\.(0|[1-9][0-9]*)\\.(0|[1-9][0-9]*)$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex PublishedAtPattern =
        new("^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static UpdateManifest Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new UpdateException("El manifiesto de actualización está vacío.");
        if (Encoding.UTF8.GetByteCount(json) > UpdateProtocol.MaxManifestBytes)
            throw new UpdateException("El manifiesto supera el tamaño máximo permitido.");

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 16
            });
        }
        catch (JsonException ex)
        {
            throw new UpdateException("El manifiesto no es JSON válido: " + ex.Message, ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new UpdateException("El manifiesto debe ser un objeto JSON.");

            var schema = RequireProperty(root, "schemaVersion", "El manifiesto");
            if (schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out var schemaVersion))
                throw new UpdateException("'schemaVersion' debe ser un número entero.");
            if (schemaVersion != UpdateProtocol.ManifestSchemaVersion)
                throw new UpdateException(
                    $"Versión de manifiesto no soportada ({schemaVersion}); esta app solo entiende la {UpdateProtocol.ManifestSchemaVersion}.");

            var appId = RequireString(root, "appId", "El manifiesto");
            if (!string.Equals(appId, UpdateProtocol.AppId, StringComparison.Ordinal))
                throw new UpdateException("El manifiesto pertenece a otra aplicación.");

            var versionText = RequireString(root, "version", "El manifiesto");
            if (!VersionPattern.IsMatch(versionText) || !Version.TryParse(versionText, out var parsedVersion))
                throw new UpdateException("La versión del manifiesto debe tener la forma X.Y.Z.");
            var version = UpdateProtocol.Normalize(parsedVersion);

            var tag = RequireString(root, "tag", "El manifiesto");
            var expectedTag = UpdateProtocol.TagFor(version);
            if (!string.Equals(tag, expectedTag, StringComparison.Ordinal))
                throw new UpdateException("La etiqueta del manifiesto no coincide con la versión.");

            var channel = RequireString(root, "channel", "El manifiesto");
            if (!string.Equals(channel, UpdateProtocol.StableChannel, StringComparison.Ordinal))
                throw new UpdateException("Canal de actualización no soportado.");

            var publishedAtText = RequireString(root, "publishedAt", "El manifiesto");
            if (!PublishedAtPattern.IsMatch(publishedAtText) ||
                !DateTimeOffset.TryParseExact(
                    publishedAtText,
                    "yyyy-MM-dd'T'HH:mm:ss'Z'",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var publishedAt))
                throw new UpdateException("La fecha del manifiesto no tiene el formato UTC esperado.");

            var releasePage = RequireString(root, "releasePage", "El manifiesto");
            if (!string.Equals(releasePage, UpdateProtocol.ReleasePageUrl(tag), StringComparison.Ordinal))
                throw new UpdateException("La página de la release no apunta al repositorio oficial.");

            var assets = RequireProperty(root, "assets", "El manifiesto");
            if (assets.ValueKind != JsonValueKind.Object)
                throw new UpdateException("'assets' debe ser un objeto JSON.");

            var installer = ParseAsset(
                assets, "installer", UpdateProtocol.ExpectedInstallerFileName(version), tag, version);
            var portableZip = ParseAsset(
                assets, "portableZip", UpdateProtocol.ExpectedZipFileName(version), tag, version);
            var portableExe = ParseAsset(
                assets, "portableExe", UpdateProtocol.ExpectedPortableExeFileName(), tag, version);

            return new UpdateManifest
            {
                SchemaVersion = schemaVersion,
                AppId = appId,
                Version = version,
                Tag = tag,
                Channel = channel,
                PublishedAt = publishedAt,
                ReleasePage = releasePage,
                Installer = installer,
                PortableZip = portableZip,
                PortableExe = portableExe
            };
        }
    }

    private static UpdateAsset ParseAsset(
        JsonElement assets,
        string property,
        string expectedFileName,
        string tag,
        Version version)
    {
        var asset = RequireProperty(assets, property, "'assets'");
        if (asset.ValueKind != JsonValueKind.Object)
            throw new UpdateException($"El activo '{property}' debe ser un objeto JSON.");

        var fileName = RequireString(asset, "fileName", $"El activo '{property}'");
        if (!UpdateProtocol.IsValidFileName(fileName) ||
            !string.Equals(fileName, expectedFileName, StringComparison.Ordinal))
            throw new UpdateException(
                $"El activo '{property}' debe llamarse '{expectedFileName}' para la versión {UpdateProtocol.VersionText(version)}.");

        var url = RequireString(asset, "url", $"El activo '{property}'");
        var expectedUrl = UpdateProtocol.DownloadUrl(tag, expectedFileName);
        if (!string.Equals(url, expectedUrl, StringComparison.Ordinal) ||
            !Uri.TryCreate(url, UriKind.Absolute, out var parsedUrl) ||
            !UpdateProtocol.IsAllowedGitHubUri(parsedUrl))
            throw new UpdateException(
                $"La URL del activo '{property}' no es la descarga oficial esperada.");

        var sizeElement = RequireProperty(asset, "size", $"El activo '{property}'");
        if (sizeElement.ValueKind != JsonValueKind.Number || !sizeElement.TryGetInt64(out var size) ||
            size <= 0 || size > UpdateProtocol.MaxAssetBytes)
            throw new UpdateException(
                $"El tamaño del activo '{property}' no es válido o supera el máximo permitido.");

        var sha256 = RequireString(asset, "sha256", $"El activo '{property}'");
        if (!UpdateProtocol.IsValidSha256(sha256))
            throw new UpdateException(
                $"El SHA-256 del activo '{property}' no tiene 64 caracteres hexadecimales en minúsculas.");

        return new UpdateAsset
        {
            FileName = fileName,
            Url = url,
            Size = size,
            Sha256 = sha256
        };
    }

    private static JsonElement RequireProperty(JsonElement parent, string name, string context)
    {
        if (!parent.TryGetProperty(name, out var value))
            throw new UpdateException($"{context} no contiene '{name}'.");
        return value;
    }

    private static string RequireString(JsonElement parent, string name, string context)
    {
        var value = RequireProperty(parent, name, context);
        if (value.ValueKind != JsonValueKind.String)
            throw new UpdateException($"{context}: '{name}' debe ser una cadena.");
        var text = value.GetString();
        if (string.IsNullOrEmpty(text))
            throw new UpdateException($"{context}: '{name}' no puede estar vacío.");
        return text;
    }
}
