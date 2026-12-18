<#
.SYNOPSIS
Genera una migración para un proyecto en la carpeta src.

.DESCRIPTION
Ejecuta `dotnet ef migrations add` en la carpeta src con la convención:
  cd src
  dotnet ef migrations add <Name> --project Infrastructure --startup-project Web
Añade un hash al nombre de la migración para orden consistente y hace commit automático
de los archivos de migración generados en Git.

.PARAMETER MigrationBaseName
Nombre base para la migración (obligatorio).

.PARAMETER BuildConfig
Configuración de compilación. Por defecto es "Debug".

.PARAMETER SolutionRoot
Ruta raíz de la solución. Por defecto es el directorio del script.

.PARAMETER Help
Muestra la ayuda.

.EXAMPLE
.\add-migrations.ps1 -MigrationBaseName "AddFields"  # Crea "AddFields_<hash>"
#>

param (
    [Parameter(Mandatory=$true)]
    [string]$MigrationBaseName,
    [string]$BuildConfig = "Debug",
    [string]$SolutionRoot = $PSScriptRoot,
    [switch]$Help
)

if ($Help) {
    Get-Help $PSCommandPath -Full
    exit 0
}

# Rutas
$SrcDir = Join-Path $SolutionRoot "src"

# Helpers
function Ensure-DotnetEf {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        Write-Error "❌ dotnet CLI no encontrada."
        exit 1
    }
    if (-not (dotnet tool list -g | Select-String "dotnet-ef")) {
        Write-Host "⬇️  Instalando dotnet-ef…"
        & dotnet tool install -g dotnet-ef
    }
}

function Hash-Timestamp {
    $timestamp = [DateTime]::Now.ToString("yyyyMMddHHmmssfff")
    $hash = [System.Security.Cryptography.SHA1]::Create().ComputeHash([System.Text.Encoding]::UTF8.GetBytes($timestamp))
    return [BitConverter]::ToString($hash).Replace("-", "").Substring(0, 8).ToLower()
}

function Add-Migration {
    param (
        [string]$SrcPath,
        [string]$MigrationName
    )
    Write-Host "`n⚙️  Proyecto en: $SrcPath"
    Write-Host "    Migración : $MigrationName"
    Push-Location $SrcPath

    # <-- línea corregida:
    & dotnet ef migrations add $MigrationName `
        --project Infrastructure `
        --startup-project Web `
        --configuration $BuildConfig

    $migrationFolder = Join-Path $SrcPath "Infrastructure/Data/Migrations"
    if (git rev-parse --is-inside-work-tree 2>$null) {
        if (Test-Path $migrationFolder) {
            git add $migrationFolder
            git commit -m "🧬 Nueva migración '$MigrationName'"
        }
    }
    Pop-Location
}

# Main
Write-Host @"
════════════════ MIGRATION GENERATOR ═════════════════
Solution root : $SolutionRoot
Source dir    : $SrcDir
Build config  : $BuildConfig
Migration base: $MigrationBaseName
═════════════════════════════════════════════════════
"@

# Validar estructura
if (-not (Test-Path (Join-Path $SrcDir "Infrastructure")) -or -not (Test-Path (Join-Path $SrcDir "Web"))) {
    Write-Error "❌ No se encontraron los proyectos Infrastructure o Web en $SrcDir."
    exit 1
}

Ensure-DotnetEf

# Generar migración
$hash = Hash-Timestamp
$migrationName = "${MigrationBaseName}_${hash}"
Add-Migration -SrcPath $SrcDir -MigrationName $migrationName

Write-Host "`n✅ Migración generada y versionada."
