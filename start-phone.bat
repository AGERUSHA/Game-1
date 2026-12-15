@echo off
chcp 65001 >nul
cd /d "%~dp0Game1"
echo ==========================================================
echo   EDU AI: запуск для телефона (одна сеть Wi-Fi с компьютером)
echo ==========================================================
echo.
echo Откройте на телефоне один из адресов ниже (порт 5177):
powershell -NoProfile -Command "Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } | ForEach-Object { '    http://' + $_.IPAddress + ':5177' }"
echo.
echo На компьютере сайт открывается как обычно: http://localhost:5177
echo Если телефон не открывает страницу — разрешите порт 5177 в брандмауэре
echo (один раз, от имени администратора):
echo     netsh advfirewall firewall add rule name="EDU AI 5177" dir=in action=allow protocol=TCP localport=5177
echo.
echo Чтобы остановить сайт — закройте это окно.
echo.
dotnet run --launch-profile phone
pause
