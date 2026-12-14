# Builds Lithstrap into the shared output folder.
#   .\build.ps1                      framework-dependent, one file, needs .NET 6 desktop runtime
#   .\build.ps1 -SelfContained       bundles the runtime, ~150 MB, runs anywhere
#   .\build.ps1 -Debug               debug build, no publish profile
#   .\build.ps1 -Output <dir>        override the destination (default ..\Build\Lithstrap)
param(
    [switch]$SelfContained,
    [switch]$Debug,
    [string]$Output
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'Bloxstrap\Bloxstrap.csproj'
$configuration = if ($Debug) { 'Debug' } else { 'Release' }

if (-not $Output) {
    $Output = Join-Path (Split-Path $root -Parent) 'Build\Lithstrap'
}

$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { throw 'dotnet not found on PATH' }

# The solution pins the SDK in global.json; the wpfui submodule is a project
# reference, so it has to be present before restore.
if (-not (Test-Path (Join-Path $root 'wpfui\src\Wpf.Ui\Wpf.Ui.csproj'))) {
    throw 'wpfui submodule missing - run: git submodule update --init --recursive'
}

Push-Location $root
try {
    if ($Debug) {
        & $dotnet build $project -c $configuration -v minimal
        if ($LASTEXITCODE) { throw "build failed ($LASTEXITCODE)" }
        $publishDir = Join-Path $root "Bloxstrap\bin\Debug\net6.0-windows"
    }
    elseif ($SelfContained) {
        $publishDir = Join-Path $root 'Bloxstrap\bin\Release\net6.0-windows\publish\win-x64-selfcontained'
        & $dotnet publish $project -c Release -r win-x64 --self-contained true `
            -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
            -p:PublishReadyToRun=false -o $publishDir -v minimal
        if ($LASTEXITCODE) { throw "publish failed ($LASTEXITCODE)" }
    }
    else {
        & $dotnet publish $project -c Release -p:PublishProfile=Publish-x64 -v minimal
        if ($LASTEXITCODE) { throw "publish failed ($LASTEXITCODE)" }
        $publishDir = Join-Path $root 'Bloxstrap\bin\Release\net6.0-windows\publish\win-x64'
    }
}
finally {
    Pop-Location
}

New-Item -ItemType Directory -Path $Output -Force | Out-Null

# pdb files stay behind; the licenses ship next to the binary because the build
# bundles WPF UI's fonts.
Get-ChildItem $publishDir -File | Where-Object { $_.Extension -ne '.pdb' } | ForEach-Object {
    Copy-Item $_.FullName $Output -Force
}

# Setup is the same single-file binary, launched with -install so it opens the
# wizard even where Lithstrap already lives. Nothing else differs, so it stays
# exactly one file to distribute.
$app = Join-Path $Output 'Lithstrap.exe'
if (Test-Path $app) {
    Copy-Item $app (Join-Path $Output 'LithstrapSetup.exe') -Force
}

Write-Host ''
Write-Host "Lithstrap ($configuration):"
Get-ChildItem $Output -File | Sort-Object Name | ForEach-Object {
    '{0,-36} {1,13:N0} B  {2}' -f $_.Name, $_.Length, (Get-FileHash $_.FullName -Algorithm SHA256).Hash.Substring(0, 16)
}
Write-Host ''
Write-Host ('run: ' + (Join-Path $Output 'Lithstrap.exe'))
