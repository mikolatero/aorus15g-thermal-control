# Genera el activo update.json que se adjunta a una release.
# No descarga ni instala nada: solo describe y verifica los archivos de dist\.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [Parameter(Mandatory = $true)]
    [string]$DistDirectory,

    [string]$OutputPath = "",

    [string]$Tag = "",

    [string]$PublishedAt = "",

    [string]$Repository = "mikolatero/aorus15g-thermal-control"
)

$ErrorActionPreference = "Stop"
$culture = [Globalization.CultureInfo]::InvariantCulture

if ($Version -notmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$') {
    throw "Version debe ser semantica X.Y.Z sin prefijo v: $Version"
}
if (-not $Tag) { $Tag = "v$Version" }
if ($Tag -cne "v$Version") { throw "Tag ($Tag) no coincide con Version ($Version)." }
if ($Repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$') {
    throw "Repository debe tener el formato propietario/nombre: $Repository"
}

if (-not $PublishedAt) {
    $PublishedAt = [DateTime]::UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", $culture)
} else {
    try {
        $parsed = [DateTime]::Parse($PublishedAt, $culture, [Globalization.DateTimeStyles]::RoundtripKind)
    } catch {
        throw "PublishedAt no es una fecha valida: $PublishedAt"
    }
    $PublishedAt = $parsed.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", $culture)
}

$dist = (Resolve-Path -LiteralPath $DistDirectory).Path
if (-not (Test-Path -LiteralPath $dist -PathType Container)) {
    throw "DistDirectory no es una carpeta: $DistDirectory"
}
if (-not $OutputPath) { $OutputPath = Join-Path $dist "update.json" }

$baseUrl = "https://github.com/$Repository/releases/download/$Tag"
$releasePage = "https://github.com/$Repository/releases/tag/$Tag"
$definitions = @(
    @{ Property = "installer"; FileName = "Aorus15GThermal-Setup-$Version.exe"; SourcePath = "Aorus15GThermal-Setup-$Version.exe" },
    @{ Property = "portableZip"; FileName = "Aorus15GThermal-$Version-win-x64.zip"; SourcePath = "Aorus15GThermal-$Version-win-x64.zip" },
    @{ Property = "portableExe"; FileName = "Aorus15GThermal.exe"; SourcePath = "Aorus15GThermal\Aorus15GThermal.exe" }
)

$assets = [ordered]@{}
foreach ($definition in $definitions) {
    $path = Join-Path $dist $definition.SourcePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Falta el activo requerido: $path"
    }
    $file = Get-Item -LiteralPath $path
    if ($file.Length -le 0) { throw "Activo vacio: $path" }
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hash -notmatch '^[0-9a-f]{64}$') { throw "SHA-256 invalido para $path" }

    $assets[$definition.Property] = [ordered]@{
        fileName = $definition.FileName
        url = "$baseUrl/$($definition.FileName)"
        size = [long]$file.Length
        sha256 = $hash
    }
}

$manifest = [ordered]@{
    schemaVersion = 1
    appId = "Aorus15GThermal"
    version = $Version
    tag = $Tag
    channel = "stable"
    publishedAt = $PublishedAt
    releasePage = $releasePage
    assets = $assets
}

$json = $manifest | ConvertTo-Json -Depth 6
$parent = Split-Path -Parent $OutputPath
if ($parent -and -not (Test-Path -LiteralPath $parent)) {
    New-Item -ItemType Directory -Force -Path $parent | Out-Null
}
$encoding = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText($OutputPath, $json + [Environment]::NewLine, $encoding)
Write-Host "OK: $OutputPath"
