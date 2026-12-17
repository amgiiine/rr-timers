# Builds RRTimers.exe with the C# compiler that ships with Windows. No installs needed.
#   powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
param()

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root "dist"
New-Item -ItemType Directory -Force $dist | Out-Null

$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
if (-not (Test-Path "$fw\csc.exe")) { $fw = "C:\Windows\Microsoft.NET\Framework\v4.0.30319" }
if (-not (Test-Path "$fw\csc.exe")) { throw "No .NET Framework 4 csc.exe found. This build uses the compiler that ships with Windows." }
$speech = Get-ChildItem -Path $fw -Recurse -Filter System.Speech.dll -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $speech) { $speech = Get-ChildItem "C:\Windows\Microsoft.NET\assembly\GAC_MSIL\System.Speech" -Recurse -Filter System.Speech.dll -ErrorAction SilentlyContinue | Select-Object -First 1 }
if (-not $speech) { throw "No System.Speech.dll found. Enable .NET Framework 4.8 in Windows Features (it is on by default on Windows 10 and 11)." }

$out = Join-Path $dist "RRTimers.exe"
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu "/out:$out" `
    "/win32icon:$(Join-Path $root 'assets\rr.ico')" "/resource:$(Join-Path $root 'assets\rr.ico'),RRTimers.rr.ico" `
    "/r:$($speech.FullName)" /r:System.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll (Join-Path $root "src\RRTimers.cs")
if ($LASTEXITCODE -ne 0) { throw "compile failed" }
Write-Host ("built: " + $out + "  (" + [math]::Round((Get-Item $out).Length / 1KB) + " KB)")
