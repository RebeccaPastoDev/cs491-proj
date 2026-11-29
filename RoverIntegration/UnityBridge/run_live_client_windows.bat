@echo off
cd /d "%~dp0"
py -3.13 mock_live_client.py --uri ws://127.0.0.1:8766
pause
