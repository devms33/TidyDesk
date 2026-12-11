# Capture l'écran complet (multi-écrans) dans un PNG, en pixels physiques.
# Usage : pwsh -File tools/shot.ps1 -Out shot.png

param(
    [string]$Out = "shot.png"
)

Add-Type -AssemblyName System.Drawing

Add-Type -TypeDefinition @"
using System.Runtime.InteropServices;
public static class ScreenInfo
{
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int nIndex);
}
"@

[ScreenInfo]::SetProcessDPIAware() | Out-Null

$x = [ScreenInfo]::GetSystemMetrics(76)   # SM_XVIRTUALSCREEN
$y = [ScreenInfo]::GetSystemMetrics(77)   # SM_YVIRTUALSCREEN
$w = [ScreenInfo]::GetSystemMetrics(78)   # SM_CXVIRTUALSCREEN
$h = [ScreenInfo]::GetSystemMetrics(79)   # SM_CYVIRTUALSCREEN

$bitmap = New-Object System.Drawing.Bitmap $w, $h
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.CopyFromScreen($x, $y, 0, 0, (New-Object System.Drawing.Size $w, $h))

$full = [System.IO.Path]::GetFullPath($Out)
$bitmap.Save($full, [System.Drawing.Imaging.ImageFormat]::Png)

$graphics.Dispose()
$bitmap.Dispose()

Write-Output "$full ($w x $h)"
