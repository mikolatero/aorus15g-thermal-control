# Build, test and package AORUS 15G Thermal Control.
# Works with Windows PowerShell 5.1 and PowerShell 7.
[CmdletBinding()]
param(
    [string]$Dotnet = "",
    [string]$Csc = "",
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

if (-not $Dotnet) {
    $local = Join-Path $root "analysis\dotnet-sdk\dotnet.exe"
    if (Test-Path -LiteralPath $local) {
        $Dotnet = $local
    } else {
        $cmd = Get-Command dotnet.exe -ErrorAction SilentlyContinue
        if (-not $cmd) { throw "No se encontro dotnet. Instala el SDK de .NET 8 o pasa -Dotnet <ruta>." }
        $Dotnet = $cmd.Source
    }
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"
$project = Join-Path $root "src\Aorus15GThermal\Aorus15GThermal.csproj"
$tests = Join-Path $root "tests\Aorus15GThermal.Tests\Aorus15GThermal.Tests.csproj"
$appTests = Join-Path $root "tests\Aorus15GThermal.AppTests\Aorus15GThermal.AppTests.csproj"
[xml]$projectXml = Get-Content -LiteralPath $project -Raw
$version = [string]($projectXml.Project.PropertyGroup |
    ForEach-Object { $_.Version } |
    Where-Object { $_ } |
    Select-Object -First 1)
if ($version -notmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$') {
    throw "La version del proyecto no tiene el formato X.Y.Z: $version"
}

if (-not $SkipTests) {
    Write-Host "== Ejecutando pruebas de logica =="
    & $Dotnet run --project $tests -c Release
    if ($LASTEXITCODE -ne 0) { throw "Las pruebas fallaron." }
    Write-Host "== Ejecutando pruebas de integracion de UI =="
    & $Dotnet run --project $appTests -c Release
    if ($LASTEXITCODE -ne 0) { throw "Las pruebas de UI fallaron." }
}

$distRoot = Join-Path $root "dist"
$dist = Join-Path $distRoot "Aorus15GThermal"
$zip = Join-Path $distRoot "Aorus15GThermal-$version-win-x64.zip"
$setup = Join-Path $distRoot "Aorus15GThermal-Setup-$version.exe"
$updateManifest = Join-Path $distRoot "update.json"
$releaseChecksums = Join-Path $distRoot "SHA256SUMS-$version.txt"
$installerBuilt = $false

# Solo se recrea nuestra carpeta generada de distribucion.
if (Test-Path -LiteralPath $dist) {
    $resolved = (Resolve-Path -LiteralPath $dist).Path
    $expected = [IO.Path]::GetFullPath($dist)
    if ($resolved -ne $expected -or -not $resolved.StartsWith($distRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Ruta de distribucion inesperada: $resolved"
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $dist | Out-Null

Write-Host "== Publicando ejecutable autocontenido =="
& $Dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false `
    -o $dist
if ($LASTEXITCODE -ne 0) { throw "Fallo la publicacion." }

Write-Host "== Compilando ayudante de actualizacion =="
if (-not $Csc) {
    foreach ($candidate in @(
        (Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
        (Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"))) {
        if (Test-Path -LiteralPath $candidate) {
            $Csc = $candidate
            break
        }
    }
    if (-not $Csc) {
        $cmd = Get-Command csc.exe -ErrorAction SilentlyContinue
        if ($cmd) { $Csc = $cmd.Source }
    }
}
if (-not $Csc -or -not (Test-Path -LiteralPath $Csc)) {
    throw "No se encontro csc.exe de .NET Framework 4.x, necesario para compilar el ayudante de actualizacion."
}
$updaterSource = Join-Path $root "src\Aorus15GThermal.Updater\Program.cs"
$updaterExe = Join-Path $dist "Aorus15GThermal.Updater.exe"
& $Csc /nologo /target:winexe /codepage:65001 /optimize+ "/out:$updaterExe" /reference:System.Windows.Forms.dll $updaterSource
if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion del ayudante de actualizacion." }
if (-not (Test-Path -LiteralPath $updaterExe)) { throw "No se genero el ayudante de actualizacion." }

Write-Host "== Copiando documentacion y licencias =="
Copy-Item -LiteralPath (Join-Path $root "LICENSE.txt") -Destination (Join-Path $dist "LICENSE.txt") -Force
Copy-Item -LiteralPath (Join-Path $root "AVISOS-TERCEROS.txt") -Destination (Join-Path $dist "AVISOS-TERCEROS.txt") -Force
Copy-Item -LiteralPath (Join-Path $root "LEEME.txt") -Destination (Join-Path $dist "LEEME.txt") -Force
Copy-Item -LiteralPath (Join-Path $root "README.md") -Destination (Join-Path $dist "README.md") -Force
Copy-Item -LiteralPath (Join-Path $root "tools\Diagnostico-WMI.ps1") -Destination (Join-Path $dist "Diagnostico-WMI.ps1") -Force
Copy-Item -LiteralPath (Join-Path $root "docs") -Destination (Join-Path $dist "docs") -Recurse -Force
Copy-Item -LiteralPath (Join-Path $root "licenses") -Destination (Join-Path $dist "licenses") -Recurse -Force

$hashFile = Join-Path $dist "SHA256SUMS.txt"
$exeHash = (Get-FileHash -LiteralPath (Join-Path $dist "Aorus15GThermal.exe") -Algorithm SHA256).Hash
"$exeHash  Aorus15GThermal.exe" | Set-Content -LiteralPath $hashFile -Encoding ASCII

Write-Host "== Creando ZIP =="
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -LiteralPath $dist -DestinationPath $zip -CompressionLevel Optimal
$zipHash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
"$zipHash  Aorus15GThermal-$version-win-x64.zip" | Set-Content -LiteralPath "$zip.sha256" -Encoding ASCII
Write-Host ("OK: " + $zip)
Write-Host ("SHA256 EXE: " + $exeHash)
Write-Host ("SHA256 ZIP: " + $zipHash)

# Instalador Inno Setup. Se compila con el ISCC local extraido en analysis\
# o con un ISCC.exe disponible en el PATH.
$iscc = Join-Path $root "analysis\innosetup6-extracted\app\ISCC.exe"
if (-not (Test-Path -LiteralPath $iscc)) {
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}
if (Test-Path -LiteralPath $iscc) {
    Write-Host "== Compilando instalador =="
    & $iscc (Join-Path $root "installer\Aorus15GThermal.iss")
    if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion del instalador." }
    $setupHash = (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash
    "$setupHash  Aorus15GThermal-Setup-$version.exe" | Set-Content -LiteralPath "$setup.sha256" -Encoding ASCII
    $installerBuilt = $true
    Write-Host ("SHA256 SETUP: " + $setupHash)
} else {
    Write-Host "AVISO: no se encontro ISCC.exe; se omite el instalador. Instala Inno Setup 6 o usa analysis\innosetup6-extracted\app\ISCC.exe."
}

# Manifiesto que consume el autoactualizador y hashes de la release.
if ($installerBuilt) {
    Write-Host "== Generando manifiesto de actualizacion =="
    & (Join-Path $root "tools\New-UpdateManifest.ps1") -Version $version -DistDirectory $distRoot -OutputPath $updateManifest
    if (-not (Test-Path -LiteralPath $updateManifest)) {
        throw "No se genero update.json."
    }

    $releaseAssets = @(
        $setup,
        $zip,
        (Join-Path $dist "Aorus15GThermal.exe"),
        $updateManifest
    )
    $checksumLines = foreach ($asset in $releaseAssets) {
        if (-not (Test-Path -LiteralPath $asset -PathType Leaf)) {
            throw "Falta un activo para la release: $asset"
        }
        $assetHash = (Get-FileHash -LiteralPath $asset -Algorithm SHA256).Hash
        "$assetHash  $(Split-Path -Leaf $asset)"
    }
    $checksumLines | Set-Content -LiteralPath $releaseChecksums -Encoding ASCII
    Write-Host ("OK: " + $updateManifest)
    Write-Host ("OK: " + $releaseChecksums)
} else {
    Write-Host "AVISO: no se genero update.json ni los checksums de release porque no se compilo el instalador."
}
