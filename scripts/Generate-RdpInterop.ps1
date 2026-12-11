param([string]$ProjectDir = (Join-Path $PSScriptRoot "..\src\RdpYoneticisi"))
$ErrorActionPreference = "Stop"
$ocx = Join-Path $env:WINDIR "System32\mstscax.dll"
if (-not (Test-Path $ocx)) { throw "mstscax.dll bulunamadı. Bu proje yalnız Windows 10/11 üzerinde derlenebilir." }

$candidates = @(
    (Join-Path ${env:ProgramFiles(x86)} "Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools"),
    (Join-Path ${env:ProgramFiles(x86)} "Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8.1 Tools"),
    (Join-Path ${env:ProgramFiles(x86)} "Microsoft SDKs\Windows\v8.1A\bin\NETFX 4.8 Tools"),
    (Join-Path ${env:ProgramFiles(x86)} "Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.7.2 Tools")
)
$toolDir = $candidates | Where-Object { (Test-Path (Join-Path $_ "AxImp.exe")) -and (Test-Path (Join-Path $_ "TlbImp.exe")) } | Select-Object -First 1
$aximp = if ($toolDir) { Get-Item (Join-Path $toolDir "AxImp.exe") } else { $null }
$tlbimp = if ($toolDir) { Get-Item (Join-Path $toolDir "TlbImp.exe") } else { $null }
if (-not $aximp -or -not $tlbimp) {
    throw "AxImp.exe/TlbImp.exe bulunamadı. Visual Studio Installer'dan '.NET masaüstü geliştirme' ve Windows 10/11 SDK bileşenlerini kurun."
}

$output = [System.IO.Path]::GetFullPath((Join-Path $ProjectDir "Interop"))
New-Item -ItemType Directory -Force $output | Out-Null
& $tlbimp.FullName $ocx "/out:$output\MSTSCLib.dll" /namespace:MSTSCLib /silent
if ($LASTEXITCODE -ne 0) { throw "TlbImp başarısız oldu: $LASTEXITCODE" }
& $aximp.FullName $ocx "/out:$output\AxMSTSCLib.dll" "/rcw:$output\MSTSCLib.dll" /nologo
if ($LASTEXITCODE -ne 0) { throw "AxImp başarısız oldu: $LASTEXITCODE" }
Write-Host "RDP ActiveX ara katmanları üretildi: $output" -ForegroundColor Green
