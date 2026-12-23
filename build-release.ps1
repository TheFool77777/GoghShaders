param(
    [string]$GoghDir = $env:GOGH_DIR
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($GoghDir)) {
    throw '請提供 gogh 路徑，例如：.\build-release.ps1 -GoghDir "D:\SteamLibrary\steamapps\common\gogh Focus with Your Avatar"'
}

dotnet build .\GoghShaders.csproj -c Release -p:GoghDir=$GoghDir

$stage = Join-Path $PSScriptRoot 'artifacts\GoghShaders'
$zip = Join-Path $PSScriptRoot 'artifacts\GoghShaders.zip'

New-Item -ItemType Directory -Force -Path $stage | Out-Null
Copy-Item .\bin\Release\GoghShaders.dll $stage -Force
Copy-Item .\README.md $stage -Force
Copy-Item .\LICENSE $stage -Force

if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path "$stage\*" -DestinationPath $zip -Force
Write-Host "Release package: $zip"
