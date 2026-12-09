@echo off
cd /d "%~dp0"
echo Synthetic ROS-shaped telemetry (NOT physical hardware).
echo Using port 8766 to avoid an existing UnityBridge on port 8765.
py -3.13 unity_bridge_live.py --mode live --source synthetic --port 8766
pause
