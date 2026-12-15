@echo off
call conda.bat activate base
REM /b = 后台运行，不新开窗口，但日志会混在当前窗口
start "" /b python dkpreview.py watch scenarios\Examples
timeout /t 1 /nobreak >nul
start "" "http://127.0.0.1:8765/html/index.html?dir=out/Examples"