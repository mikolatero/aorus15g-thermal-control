using System.Text.RegularExpressions;

namespace Aorus15GThermal.Core;

/// <summary>
/// Contrato público de actualizaciones. La URL del manifiesto y el repositorio
/// están fijados en código: el cliente nunca acepta un origen arbitrario.
/// </summary>
public static class UpdateProtocol
{
    public const string Repository = "mikolatero/aorus15g-thermal-control";
    public const string AppId = "Aorus15GThermal";
    public const string StableChannel = "stable";
    public const string FeedUrl =
        "https://github.com/" + Repository + "/releases/latest/download/update.json";
    public const string ReleasesLatestUrl =
        "https://github.com/" + Repository + "/releases/latest";

    public const int ManifestSchemaVersion = 1;
    public const int MaxManifestBytes = 256 * 1024;
    public const long MaxAssetBytes = 256L * 1024 * 1024;
    public const string UserAgent = "Aorus15GThermal-Updater";
    public const string UpdaterFileName = "Aorus15GThermal.Updater.exe";
    public static readonly TimeSpan AutoCheckInterval = TimeSpan.FromHours(24);

    private static readonly Regex Sha256Pattern =
        new("^[0-9a-f]{64}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex FileNamePattern =
        new("^[A-Za-z0-9][A-Za-z0-9._-]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool IsValidSha256(string? value) =>
        value is not null && Sha256Pattern.IsMatch(value);

    public static bool IsValidFileName(string? value) =>
        value is not null && FileNamePattern.IsMatch(value);

    public static string VersionText(Version version)
    {
        var normalized = Normalize(version);
        return $"{normalized.Major}.{normalized.Minor}.{normalized.Build}";
    }

    /// <summary>Reduce una versión de ensamblado (1.5.0.0) a la forma del manifiesto (1.5.0).</summary>
    public static Version Normalize(Version? version)
    {
        if (version is null) return new Version(0, 0, 0);
        return new Version(
            Math.Max(0, version.Major),
            Math.Max(0, version.Minor),
            Math.Max(0, version.Build));
    }

    public static int CompareVersions(Version candidate, Version current)
    {
        var left = Normalize(candidate);
        var right = Normalize(current);
        var major = left.Major.CompareTo(right.Major);
        if (major != 0) return major;
        var minor = left.Minor.CompareTo(right.Minor);
        if (minor != 0) return minor;
        return left.Build.CompareTo(right.Build);
    }

    public static bool IsNewer(Version candidate, Version current) =>
        CompareVersions(candidate, current) > 0;

    public static string TagFor(Version version) => "v" + VersionText(version);

    public static string ReleasePageUrl(string tag) =>
        "https://github.com/" + Repository + "/releases/tag/" + tag;

    public static string DownloadUrl(string tag, string fileName) =>
        "https://github.com/" + Repository + "/releases/download/" + tag + "/" + fileName;

    public static string ExpectedInstallerFileName(Version version) =>
        "Aorus15GThermal-Setup-" + VersionText(version) + ".exe";

    public static string ExpectedZipFileName(Version version) =>
        "Aorus15GThermal-" + VersionText(version) + "-win-x64.zip";

    public static string ExpectedPortableExeFileName() => "Aorus15GThermal.exe";

    /// <summary>Solo HTTPS en GitHub o en sus hosts de descarga, sin usuario ni puerto alternativo.</summary>
    public static bool IsAllowedGitHubUri(Uri uri)
    {
        if (uri is null || !uri.IsAbsoluteUri) return false;
        if (!uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        if (!uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo)) return false;
        var host = uri.IdnHost.ToLowerInvariant();
        return host == "github.com" ||
               host.EndsWith(".github.com", StringComparison.Ordinal) ||
               host == "githubusercontent.com" ||
               host.EndsWith(".githubusercontent.com", StringComparison.Ordinal);
    }
}
