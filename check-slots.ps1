param([string[]]$AdditionalSave = @())

$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot 'tools/cli-home'
$env:NUGET_PACKAGES = Join-Path $PSScriptRoot 'tools/nuget'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$sdk = Join-Path $PSScriptRoot 'tools/dotnet/dotnet.exe'
$project = Join-Path $PSScriptRoot 'plugin/SmokeTests'
$root = Split-Path -Parent $PSScriptRoot
$folders = @($root)
if (Test-Path -LiteralPath (Join-Path $root 'sav') -PathType Container) {
    $folders += Join-Path $root 'sav'
}
$paths = @(Get-ChildItem -LiteralPath $folders -File |
    Where-Object { $_.Name -match '^(main(?:_.*)?|.*\.(sav|bin))$' } |
    ForEach-Object { $_.FullName })
foreach ($save in $AdditionalSave) { $paths += (Resolve-Path -LiteralPath $save).Path }

$outputDir = Join-Path $PSScriptRoot 'output'
New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
$log = Join-Path $outputDir 'slot-audit.log'
& $sdk build $project -c Release
if ($LASTEXITCODE -ne 0) { throw 'Cannot build slot tests.' }
& $sdk run --project $project -c Release --no-build -- --audit-slots @paths | Tee-Object -FilePath $log
if ($LASTEXITCODE -ne 0) { throw "Slot audit failed. See $log" }
Write-Host "Slot audit passed. See $log"
