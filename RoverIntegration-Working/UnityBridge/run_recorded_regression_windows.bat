@echo off
cd /d "%~dp0"
echo Default recorded mode; reuses existing UnityBridge handlers.
py -3.13 unity_bridge_live.py --mode recorded --port 8766
pause
