# Kadrift. Copyright (C) 2026 [Gyarumay]
# Свободное ПО: вы можете распространять и изменять его на
# условиях GNU GPL версии 3 или (по вашему выбору) любой более
# поздней. Программа распространяется без каких-либо гарантий.
# Подробности в файле LICENSE.

[CmdletBinding()]
param(
    [string]$TrackDirectory,
    [switch]$SmokeTest
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) {
    throw 'Install .NET Framework 4.8 on Windows x64.'
}
$full = ![string]::IsNullOrWhiteSpace($TrackDirectory)
if ($full) { $TrackDirectory = (Resolve-Path -LiteralPath $TrackDirectory).Path }
Push-Location -LiteralPath $PSScriptRoot
try {
    $bin = Join-Path $PSScriptRoot 'bin'
    [void][IO.Directory]::CreateDirectory($bin)
    $name = if ($full) { 'Kadrift' } else { 'Kadrift-Lite' }
    $options = @(
        '/nologo', '/platform:x64', '/optimize+', '/codepage:65001',
        '/win32icon:assets\Kadrift.ico',
        '/resource:src\main.xaml,main.xaml',
        '/resource:src\Library.xaml,Library.xaml',
        '/resource:src\tracks.json,tracks.json',
        '/resource:src\bridge.jsx,bridge.jsx',
        "/reference:$framework\WPF\PresentationFramework.dll",
        "/reference:$framework\WPF\PresentationCore.dll",
        "/reference:$framework\WPF\WindowsBase.dll",
        '/reference:System.Xaml.dll', '/reference:System.Web.Extensions.dll',
        '/reference:Microsoft.CSharp.dll', '/reference:System.Net.Http.dll', '/reference:System.Windows.Forms.dll'
    )
    if ($full) {
        # The catalog is an array of arrays. Read rows without unrolling nested arrays.
        $catalog = Get-Content -Raw -Encoding UTF8 -LiteralPath 'src\tracks.json' | ConvertFrom-Json
        $resources = foreach ($row in $catalog) {
            $assetName = [string]$row[2]
            if ($assetName -notmatch '^[A-Za-z0-9._-]+$') { throw "Invalid resource name $assetName" }
            $asset = Join-Path $TrackDirectory $assetName
            $algorithm = if ($row[3].Length -eq 40) { 'SHA1' } else { 'SHA256' }
            if ((Get-FileHash -LiteralPath $asset -Algorithm $algorithm).Hash -ne $row[3]) {
                throw "Track checksum mismatch for $assetName"
            }
            '/resource:"{0}",{1}' -f $asset,$assetName
        }
        $rsp = Join-Path $bin 'music.rsp'
        [IO.File]::WriteAllLines($rsp,[string[]]$resources,[Text.UTF8Encoding]::new($true))
        $options += "@$rsp"
    }
    $sources = @(Get-ChildItem -LiteralPath src -Filter *.cs -File | Sort-Object Name | ForEach-Object { "src\" + $_.Name })
    & $compiler @options '/target:winexe' "/out:bin\$name.exe" @sources
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
    Write-Output "Built bin\$name.exe"
    if ($SmokeTest) {
        & $compiler @options '/target:exe' '/define:SMOKE' '/out:bin\Kadrift.Tests.exe' @sources 'tests\Smoke.cs'
        if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
        & (Join-Path $bin 'Kadrift.Tests.exe') '--smoke'
        if ($LASTEXITCODE -ne 0) { throw 'Smoke test failed.' }
    }
} finally {
    Pop-Location
}
