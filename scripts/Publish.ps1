param([string]$Configuration = "Release")
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
& (Join-Path $PSScriptRoot "Generate-RdpInterop.ps1")
dotnet publish (Join-Path $root "src\RdpYoneticisi\RdpYoneticisi.csproj") -c $Configuration -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o (Join-Path $root "artifacts\publish")
if ($LASTEXITCODE -ne 0) { throw "Yayın işlemi başarısız oldu." }
Write-Host "Yayın hazır: $root\artifacts\publish" -ForegroundColor Green
