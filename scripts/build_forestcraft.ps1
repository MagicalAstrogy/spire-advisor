# Offline build. No deployment, workshop upload, Python invocation or game modification.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Sts2Dir,
    [string]$Model,
    [string]$RuneModel,
    [string]$ClearModel,
    [switch]$Zip
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$game = (Resolve-Path -LiteralPath $Sts2Dir).Path
$data = Join-Path $game 'data_sts2_windows_x86_64'
$project = Join-Path $root 'shadowverse'
$refs = Join-Path $project 'obj/game-refs'
$audit = Join-Path $project 'Tests/Audit/Audit.csproj'
$name = 'SpireAdvisorForestcraft'
$dest = Join-Path $root "dist/$name"
if (!$Model) { $Model = Join-Path $root 'models/forestcraft-r3.safetensors' }
if (!$ClearModel) { $ClearModel = Join-Path $root 'models/forestcraft-clear.safetensors' }
$clear = (Resolve-Path -LiteralPath $ClearModel).Path
if (!$RuneModel) { $RuneModel = Join-Path $root 'models/runecraft-v36.safetensors' }
$rune = (Resolve-Path -LiteralPath $RuneModel).Path
$policy = (Resolve-Path -LiteralPath $Model).Path
$gameVersion = (Get-Content -LiteralPath (Join-Path $game 'release_info.json') -Raw | ConvertFrom-Json).version
if ($gameVersion -ne 'v0.115.0') {
    Write-Warning "Validated for v0.115.0, local game is $gameVersion"
}
foreach ($item in @('data_sts2_windows_x86_64/sts2.dll', 'mods/shadowversebydmod/shadowversebydmod.dll',
        'mods/MinionLib/MinionLib.dll', 'mods/STS2-RitsuLib/compat/0.114.0/STS2-RitsuLib.Runtime.dll')) {
    if (!(Test-Path -LiteralPath (Join-Path $game $item) -PathType Leaf)) { throw "Missing $item" }
}
dotnet run --project $audit -c Release -- refs $data $refs
if ($LASTEXITCODE -ne 0) { throw 'Unable to generate compile-time references.' }
dotnet build (Join-Path $project "$name.csproj") -c Release "-p:Sts2Dir=$game" "-p:Sts2RefsDir=$refs"
if ($LASTEXITCODE -ne 0) { throw 'Shadowverse Advisor build failed.' }
New-Item -ItemType Directory -Force -Path $dest | Out-Null
Copy-Item -LiteralPath (Join-Path $project "bin/Release/net9.0/$name.dll") -Destination $dest
Copy-Item -LiteralPath (Join-Path $project "$name.json") -Destination $dest
Copy-Item -LiteralPath $clear -Destination (Join-Path $dest 'forestcraft-clear.safetensors')
Copy-Item -LiteralPath $policy -Destination (Join-Path $dest 'forestcraft-r3.safetensors')
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $dest 'LICENSE.txt')
Copy-Item -LiteralPath (Join-Path $project 'Observation/LICENSE.AlphaDefect.txt') -Destination $dest
Copy-Item -LiteralPath (Join-Path $project 'Observation/LICENSE.SpireNet.txt') -Destination $dest
Copy-Item -LiteralPath $rune -Destination (Join-Path $dest 'runecraft-v36.safetensors')
$catalog = [ordered]@{
    'alphadefect-r3' = [ordered]@{
        file = 'forestcraft-r3.safetensors'
        sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $policy).Hash
    }
    'forestcraft-clear' = [ordered]@{
        file = 'forestcraft-clear.safetensors'
        sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $clear).Hash
    }
    'spirenet-v36' = [ordered]@{
        file = 'runecraft-v36.safetensors'
        sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $rune).Hash
    }
}
$catalog | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath (Join-Path $dest 'models.json') -Encoding utf8NoBOM

dotnet run --no-build --project $audit -c Release -- audit $dest
if ($LASTEXITCODE -ne 0) { throw 'Distribution check failed.' }
if ($Zip) {
    $archive = Join-Path $root "dist/$name.zip"
    Compress-Archive -LiteralPath $dest -DestinationPath $archive -Force
    Write-Host "Zip: $archive"
}
Write-Host "Local mod folder: $dest"
