# EDU AI launcher for a laptop that got the ready-made folder (no .NET SDK needed: the app is self-contained).
# Finds a SQL Server on this computer, points the app at its own database "EduAiDb" (created and filled with
# demo courses on the first start), then starts the site for this computer and for phones on the same Wi-Fi.
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $here
try { [Console]::OutputEncoding = [Text.Encoding]::UTF8 } catch { }

function Say($t, $c = "Gray") { Write-Host $t -ForegroundColor $c }
Say ""
Say "  EDU AI — іске қосу / запуск" Magenta
Say "  ---------------------------------------------" Magenta

# 1. Which SQL Server is here?
$server = $null
$svc = Get-Service -ErrorAction SilentlyContinue | Where-Object { $_.Name -eq "MSSQLSERVER" -or $_.Name -like 'MSSQL$*' }
foreach ($s in $svc) {
    if ($s.Status -ne "Running") { try { Start-Service $s.Name -ErrorAction Stop } catch { continue } }
    $server = if ($s.Name -eq "MSSQLSERVER") { "localhost" } else { "localhost\" + $s.Name.Substring(6) }
    break
}
if (-not $server -and (Get-Command sqllocaldb -ErrorAction SilentlyContinue)) {
    sqllocaldb create MSSQLLocalDB 2>$null | Out-Null
    sqllocaldb start MSSQLLocalDB | Out-Null
    $server = "(localdb)\MSSQLLocalDB"
}
if (-not $server) {
    Say ""
    Say "  SQL Server табылмады / SQL Server не найден." Red
    Say "  Тегін LocalDB орнатыңыз / Установите бесплатный LocalDB:" Yellow
    Say "  https://learn.microsoft.com/sql/database-engine/configure-windows/sql-server-express-localdb" Yellow
    Say "  (SQL Server Express орнатқышында «LocalDB» таңдаңыз / в установщике SQL Server Express выберите «LocalDB»)" Yellow
    Say "  Сосын ЗАПУСК.bat файлын қайта ашыңыз / Затем снова откройте ЗАПУСК.bat" Yellow
    Read-Host "  Enter"
    exit 1
}
Say "  База / Database: $server  (EduAiDb)" Green

# 2. Settings for this run only (nothing is written to disk; no secrets in this folder)
$env:ConnectionStrings__DefaultConnection = "Server=$server;Database=EduAiDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
$env:ASPNETCORE_ENVIRONMENT = "Development"   # demo mode: the quick sign-in buttons work on this computer
$env:ASPNETCORE_URLS = "http://0.0.0.0:5177"

# 3. Addresses
Say ""
Say "  Компьютерде / На компьютере:  http://localhost:5177" Cyan
$ips = Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.IPAddress -notlike "127.*" -and $_.IPAddress -notlike "169.254.*" }
foreach ($ip in $ips) { Say ("  Телефонда / На телефоне:       http://" + $ip.IPAddress + ":5177") Cyan }
Say ""
Say "  Бірінші іске қосу 1–2 минут / Первый запуск 1–2 минуты (создаётся база)." Gray
Say "  Тоқтату / Остановить: осы терезені жабыңыз / закройте это окно." Gray
Say ""

# 4. Open the browser once the site answers, then run it
Start-Job -ScriptBlock {
    for ($i = 0; $i -lt 180; $i++) {
        try { if ((Invoke-WebRequest "http://localhost:5177/health" -UseBasicParsing -TimeoutSec 2).StatusCode -eq 200) { Start-Process "http://localhost:5177/Account/Login"; break } } catch { }
        Start-Sleep -Seconds 1
    }
} | Out-Null
& (Join-Path $here "Game1.exe")
