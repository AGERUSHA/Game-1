@echo off
chcp 65001 >nul
echo ==========================================================
echo   EDU AI: публичная https-ссылка (Cloudflare Tunnel)
echo ==========================================================
echo.
echo 1. Сначала запустите сайт: start.bat (в другом окне).
echo 2. Через несколько секунд ниже появится адрес вида
echo        https://xxxx-xxxx.trycloudflare.com
echo    Его можно открыть с любого телефона, даже без вашей Wi-Fi.
echo    По этой ссылке сайт устанавливается как приложение (https).
echo.
echo ВНИМАНИЕ: пока окно открыто, сайт доступен всем, у кого есть ссылка.
echo «Быстрый вход» по ссылке отключён — входите e-mail и паролем.
echo Ссылка меняется при каждом запуске. Закройте окно, чтобы её выключить.
echo.
where cloudflared >nul 2>nul
if %errorlevel%==0 (
    cloudflared tunnel --url http://localhost:5177
) else (
    "C:\Program Files (x86)\cloudflared\cloudflared.exe" tunnel --url http://localhost:5177
)
pause
