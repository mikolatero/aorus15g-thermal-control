# Diagnóstico de solo lectura para AORUS 15G YC.
# Consulta las clases WMI de Gigabyte y llama únicamente a métodos "get".
# No envía ninguna orden a los ventiladores ni modifica la BIOS.
#
# Uso recomendado (PowerShell como administrador):
#   powershell -ExecutionPolicy Bypass -File .\Diagnostico-WMI.ps1
#
# Para guardar en una ruta concreta:
#   powershell -ExecutionPolicy Bypass -File .\Diagnostico-WMI.ps1 -OutFile C:\Temp\informe.txt

[CmdletBinding()]
param(
    [string]$OutFile
)

$ErrorActionPreference = "Continue"
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

if ([string]::IsNullOrWhiteSpace($OutFile)) {
    $desktop = [Environment]::GetFolderPath("Desktop")
    $base = if ($desktop) { $desktop } else { (Get-Location).Path }
    $OutFile = Join-Path $base ("Diagnostico-AORUS15G-" + (Get-Date -Format "yyyyMMdd-HHmmss") + ".txt")
}

$lines = New-Object System.Collections.Generic.List[string]
function Write-Report([string]$Text) {
    $lines.Add($Text)
    Write-Host $Text
}

Write-Report "AORUS 15G YC · DIAGNÓSTICO WMI (SOLO LECTURA)"
Write-Report "=============================================="
Write-Report ("Fecha: " + (Get-Date -Format "yyyy-MM-dd HH:mm:ss"))
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
$isAdmin = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
Write-Report ("PowerShell: " + $PSVersionTable.PSVersion.ToString() + " · Administrador: " + $isAdmin)
Write-Report ""

try {
    $cs = Get-CimInstance Win32_ComputerSystem -ErrorAction Stop
    $bios = Get-CimInstance Win32_BIOS -ErrorAction Stop
    $os = Get-CimInstance Win32_OperatingSystem -ErrorAction Stop
    Write-Report ("Fabricante: " + $cs.Manufacturer)
    Write-Report ("Modelo: " + $cs.Model)
    Write-Report ("BIOS: " + $bios.SMBIOSBIOSVersion + " · " + $bios.ReleaseDate)
    Write-Report ("Sistema: " + $os.Caption + " · versión " + $os.Version)
} catch {
    Write-Report ("No se pudo consultar el equipo: " + $_.Exception.Message)
}

Write-Report ""
Write-Report "=== CLASES WMI GIGABYTE (root\WMI) ==="
$classesPresent = @{}
foreach ($className in @("GB_WMIACPI_Set", "GB_WMIACPI_Get")) {
    Write-Report ""
    Write-Report ("--- " + $className + " ---")
    try {
        $instances = @(Get-WmiObject -Namespace "root\WMI" -Class $className -EnableAllPrivileges -Impersonation 3 -ErrorAction Stop)
        $classesPresent[$className] = $true
        Write-Report ("Presente · instancias: " + $instances.Count)
        foreach ($inst in $instances) {
            Write-Report ("  Instancia: " + $inst.__PATH)
        }
        try {
            $wm = [wmiclass]("\\.\root\WMI:" + $className)
            $methods = @($wm.Methods)
            Write-Report ("Métodos (" + $methods.Count + "):")
            foreach ($method in $methods) {
                $params = @()
                try {
                    if ($method.InParameters) {
                        foreach ($p in $method.InParameters.Properties) {
                            $params += ($p.Name + ":" + $p.Type)
                        }
                    }
                } catch { }
                Write-Report ("  " + $method.Name + "(" + ($params -join ", ") + ")")
            }
        } catch {
            Write-Report ("No se pudieron enumerar los métodos: " + $_.Exception.Message)
        }
    } catch {
        $classesPresent[$className] = $false
        Write-Report ("AUSENTE O SIN ACCESO: " + $_.Exception.Message)
    }
}

Write-Report ""
Write-Report "=== LECTURAS GET (SOLO LECTURA) ==="
if ($classesPresent["GB_WMIACPI_Get"]) {
    try {
        $getInstances = @(Get-WmiObject -Namespace "root\WMI" -Class "GB_WMIACPI_Get" -EnableAllPrivileges -Impersonation 3 -ErrorAction Stop)
        $getterNames = @(
            "getCpuTemp", "getGpuTemp1", "getGpuTemp2", "getRpm1", "getRpm2",
            "GetFanHealth", "GetAutoFanStatus", "GetFixedFanStatus",
            "GetFixedFanSpeed", "GetStepFanStatus", "GetFanAdjustStatus"
        )
        foreach ($name in $getterNames) {
            $done = $false
            $lastError = "sin instancias"
            foreach ($inst in $getInstances) {
                try {
                    $in = $inst.GetMethodParameters($name)
                    $out = $inst.InvokeMethod($name, $in, $null)
                    $values = @()
                    if ($out) {
                        foreach ($prop in $out.Properties) {
                            if ($prop.Name -ne "ReturnValue") {
                                $values += ($prop.Name + "=" + $prop.Value)
                            }
                        }
                    }
                    if ($values.Count -eq 0) { $values = @("(sin salida)") }
                    Write-Report ("  " + $name + ": " + ($values -join "; "))
                    $done = $true
                    break
                } catch {
                    $lastError = $_.Exception.Message
                }
            }
            if (-not $done) {
                Write-Report ("  " + $name + ": ERROR · " + $lastError)
            }
        }
    } catch {
        Write-Report ("No se pudieron leer los getters: " + $_.Exception.Message)
    }
} else {
    Write-Report "GB_WMIACPI_Get no está presente: este script no puede leer temperaturas ni RPM por WMI."
}

if (-not $classesPresent["GB_WMIACPI_Set"]) {
    Write-Report ""
    Write-Report "AVISO: falta GB_WMIACPI_Set; la aplicación no podrá controlar los ventiladores por WMI en este arranque."
}

Write-Report ""
Write-Report "Fin del diagnóstico. No se ha enviado ninguna orden de escritura."

try {
    $folder = Split-Path -Parent $OutFile
    if ($folder -and -not (Test-Path -LiteralPath $folder)) {
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
    }
    $lines | Out-File -LiteralPath $OutFile -Encoding utf8
    Write-Host ""
    Write-Host ("Informe guardado en: " + $OutFile)
} catch {
    Write-Host ("No se pudo guardar el informe: " + $_.Exception.Message)
    exit 1
}
