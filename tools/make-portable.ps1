# Builds dist\EDU-AI: a self-contained copy of the site for another Windows laptop (no .NET SDK needed there),
# with ЗАПУСК.bat, and packs it into dist\EDU-AI.zip. Run from the repository root:
#   powershell -ExecutionPolicy Bypass -File tools\make-portable.ps1
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$out = Join-Path $root "dist\EDU-AI"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish (Join-Path $root "Game1\Game1.csproj") -c Release -r win-x64 --self-contained true -o $out -p:DebugType=none
if ($LASTEXITCODE -ne 0) { throw "publish failed" }
Copy-Item (Join-Path $root "tools\run.ps1") $out
Copy-Item (Join-Path $root "tools\ЗАПУСК.bat") $out
Copy-Item (Join-Path $root "tools\ОҚЫҢЫЗ.txt") $out
# no local secrets travel: user-secrets live in the profile, not here; uploads of this computer stay here too
Get-ChildItem (Join-Path $out "wwwroot\uploads") -Recurse -File -ErrorAction SilentlyContinue | Remove-Item -Force
$zip = Join-Path $root "dist\EDU-AI.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $out -DestinationPath $zip
"Done: $zip ($([math]::Round((Get-Item $zip).Length / 1MB)) MB)"
