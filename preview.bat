@echo off
call conda.bat activate base
python dkpreview.py watch scenarios\Examples
start "" "http://127.0.0.1:8765/html/index.html?dir=out/Examples"