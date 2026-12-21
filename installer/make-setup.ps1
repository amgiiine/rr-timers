# Builds dist\RRTimers-Setup.exe with the C# compiler that ships with Windows.
# Run build.ps1 first (needs dist\RRTimers.exe). The setup stub (installer\Setup.cs)
# carries RRTimers.exe + GUIDE.md as embedded resources; running it installs both to
# %LOCALAPPDATA%\RRTimers, adds a desktop shortcut and starts the app. No admin.
#   powershell -NoProfile -ExecutionPolicy Bypass -File installer\make-setup.ps1
# (IExpress was tried first and dropped: on current Windows 11 its silent /N build
# produces only the CAB and never the self-extracting exe.)
param()

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$dist = Join-Path $root "dist"
$exe  = Join-Path $dist "RRTimers.exe"
if (-not (Test-Path $exe)) { throw "dist\RRTimers.exe not found - run build.ps1 first" }

$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
if (-not (Test-Path "$fw\csc.exe")) { $fw = "C:\Windows\Microsoft.NET\Framework\v4.0.30319" }
if (-not (Test-Path "$fw\csc.exe")) { throw "No .NET Framework 4 csc.exe found. This build uses the compiler that ships with Windows." }

$out = Join-Path $dist "RRTimers-Setup.exe"
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu "/out:$out" `
    "/win32icon:$(Join-Path $root 'assets\rr.ico')" `
    "/resource:$exe,app.exe" "/resource:$(Join-Path $root 'GUIDE.md'),GUIDE.md" `
    /r:System.dll /r:System.Windows.Forms.dll (Join-Path $root "installer\Setup.cs")
if ($LASTEXITCODE -ne 0) { throw "setup compile failed" }
Write-Host ("setup: " + $out + "  (" + [math]::Round((Get-Item $out).Length / 1KB) + " KB)")
