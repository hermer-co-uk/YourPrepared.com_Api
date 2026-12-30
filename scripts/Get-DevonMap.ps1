[CmdletBinding()]
param(
    [string]$Source,
    [ValidateRange(0,15)][int]$MaxZoom = 13,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '../data/maps'),
    [switch]$ReplaceExisting
)
$ErrorActionPreference = 'Stop'
$cliVersion = '1.31.2'
$workspaceRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$toolDirectory = Join-Path $workspaceRoot ".tools/pmtiles/$cliVersion"
$executable = Join-Path $toolDirectory 'pmtiles.exe'
if (-not (Test-Path -LiteralPath $executable)) {
    [void][IO.Directory]::CreateDirectory($toolDirectory)
    $zipPath = Join-Path $toolDirectory 'pmtiles.zip'
    Invoke-WebRequest "https://github.com/protomaps/go-pmtiles/releases/download/v$cliVersion/go-pmtiles_${cliVersion}_Windows_x86_64.zip" -OutFile $zipPath
    Expand-Archive -LiteralPath $zipPath -DestinationPath $toolDirectory -Force
}
$version = 'local-' + (Get-Date -Format 'yyyyMMdd')
if (-not $Source) {
    $availableBuilds = Invoke-RestMethod 'https://build-metadata.protomaps.dev/builds.json'
    $build = $availableBuilds | Sort-Object key -Descending | Select-Object -First 1
    $Source = 'https://build.protomaps.com/' + $build.key
    $version = $build.version + '-' + $build.key.Replace('.pmtiles','')
}
$outputRoot = [IO.Path]::GetFullPath($OutputDirectory)
[void][IO.Directory]::CreateDirectory($outputRoot)
$output = Join-Path $outputRoot 'devon.pmtiles'
if ((Test-Path -LiteralPath $output) -and -not $ReplaceExisting) { throw 'Devon already exists. Use -ReplaceExisting to replace it after a successful extract.' }
$temporary = Join-Path $outputRoot ('devon-' + [guid]::NewGuid().ToString('N') + '.partial.pmtiles')
# Approximate Devon test coverage including neighbouring land/coast, not an exact county boundary.
Write-Host "Extracting Devon and surroundings from $Source (zooms 0-$MaxZoom)."
& $executable extract $Source $temporary '--bbox=-4.8,50.15,-2.85,51.3' "--maxzoom=$MaxZoom" '--download-threads=4'
if ($LASTEXITCODE -ne 0) { throw 'Extraction failed. Any existing map pack is unchanged.' }
& $executable verify $temporary
if ($LASTEXITCODE -ne 0) { throw 'PMTiles verification failed. Any existing map pack is unchanged.' }
$hash = (Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash.ToLowerInvariant()
Move-Item -LiteralPath $temporary -Destination $output -Force
$definition = [ordered]@{
    id='devon'; name='Devon and surroundings, UK'; fileName='devon.pmtiles'; version=$version
    sha256=$hash; bounds=@{ west=-4.8; south=50.15; east=-2.85; north=51.3 }
    minZoom=0; maxZoom=$MaxZoom; attribution='© OpenStreetMap contributors'; sourceUrl=$Source
}
$manifest = Join-Path $outputRoot 'catalogue.json'
$regions = @()
if (Test-Path -LiteralPath $manifest) { $regions = @(Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json | Where-Object id -ne 'devon') }
$regions += $definition
$manifestTemp = Join-Path $outputRoot ('catalogue-' + [guid]::NewGuid().ToString('N') + '.tmp')
ConvertTo-Json -InputObject @($regions) -Depth 6 | Set-Content -LiteralPath $manifestTemp -Encoding utf8
Move-Item -LiteralPath $manifestTemp -Destination $manifest -Force
Write-Host "Ready: $output"
Get-Item -LiteralPath $output | Select-Object Name,Length
