# TidyDesk — installateur
#
#   irm https://raw.githubusercontent.com/devms33/TidyDesk/main/install.ps1 | iex
#
# Telecharge la derniere release, verifie le runtime .NET 8 Desktop,
# installe dans %LOCALAPPDATA%\TidyDesk et lance l'application.
# Aucun droit administrateur n'est demande, sauf pour installer le runtime.

param(
    [string]$Repo = "devms33/TidyDesk"
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

function Write-Step($text) { Write-Host "  $text" -ForegroundColor DarkGray }
function Write-Ok($text)   { Write-Host "  $text" -ForegroundColor Green }
function Write-Err($text)  { Write-Host "  $text" -ForegroundColor Red }

Write-Host ""
Write-Host "  TidyDesk" -ForegroundColor Cyan
Write-Host "  Ranger son bureau Windows comme un ecran Android" -ForegroundColor DarkGray
Write-Host ""

# ---------------------------------------------------------------- runtime

$hasRuntime = $false
$runtimeRoot = Join-Path $env:ProgramFiles 'dotnet\shared\Microsoft.WindowsDesktop.App'

if (Test-Path $runtimeRoot) {
    $hasRuntime = @(Get-ChildItem $runtimeRoot -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -like '8.*' }).Count -gt 0
}

if (-not $hasRuntime) {
    Write-Step "Le runtime .NET 8 Desktop est requis (une seule fois)."

    $winget = Get-Command winget -ErrorAction SilentlyContinue

    if ($winget) {
        Write-Step "Installation via winget (une fenetre d'elevation peut apparaitre)..."
        & winget install --id Microsoft.DotNet.DesktopRuntime.8 --exact --silent `
            --accept-package-agreements --accept-source-agreements --disable-interactivity

        if ($LASTEXITCODE -ne 0) {
            Write-Err "L'installation du runtime a echoue."
            Write-Host "  Installe-le manuellement : https://dotnet.microsoft.com/download/dotnet/8.0" -ForegroundColor Yellow
            exit 1
        }

        Write-Ok "Runtime installe."
    }
    else {
        Write-Err "winget est introuvable et le runtime .NET 8 Desktop est absent."
        Write-Host "  Installe-le manuellement : https://dotnet.microsoft.com/download/dotnet/8.0" -ForegroundColor Yellow
        Write-Host "  (choisis '.NET Desktop Runtime 8.0' pour Windows x64)" -ForegroundColor DarkGray
        exit 1
    }
}

# ---------------------------------------------------------------- telechargement

$installDir = Join-Path $env:LOCALAPPDATA 'TidyDesk'
$exe = Join-Path $installDir 'TidyDesk.exe'

Get-Process TidyDesk -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

Write-Step "Recherche de la derniere version..."

try {
    $release = Invoke-RestMethod "https://api.github.com/repos/$Repo/releases/latest" `
        -Headers @{ 'User-Agent' = 'TidyDesk-Installer' }
}
catch {
    Write-Err "Impossible de joindre GitHub ($Repo)."
    Write-Host "  Verifie le nom du depot dans le parametre -Repo." -ForegroundColor Yellow
    exit 1
}

$asset = $release.assets | Where-Object { $_.name -like '*.zip' } | Select-Object -First 1

if (-not $asset) {
    Write-Err "Aucune archive .zip dans la release $($release.tag_name)."
    exit 1
}

Write-Step "Version $($release.tag_name) — telechargement..."

New-Item -ItemType Directory -Path $installDir -Force | Out-Null

$zip = Join-Path $env:TEMP "TidyDesk-$($release.tag_name).zip"
Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $zip

Write-Step "Installation dans $installDir"
Expand-Archive -Path $zip -DestinationPath $installDir -Force
Remove-Item $zip -Force -ErrorAction SilentlyContinue

if (-not (Test-Path $exe)) {
    Write-Err "L'archive ne contient pas TidyDesk.exe."
    exit 1
}

# ---------------------------------------------------------------- raccourci

try {
    $startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
    $link = Join-Path $startMenu 'TidyDesk.lnk'

    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($link)
    $shortcut.TargetPath = $exe
    $shortcut.WorkingDirectory = $installDir
    $shortcut.Description = 'TidyDesk'
    $shortcut.Save()
}
catch {
    Write-Host "  Raccourci non cree (sans gravite)." -ForegroundColor Yellow
}

Write-Host ""
Write-Ok "Installe."
Write-Host "  Le demarrage avec Windows est gere par l'application." -ForegroundColor DarkGray
Write-Host ""

Start-Process -FilePath $exe -WorkingDirectory $installDir

Write-Host "  TidyDesk est lance. Clique sur le nom dans la barre du haut pour l'aide." -ForegroundColor DarkGray
Write-Host ""
