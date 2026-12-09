#!/usr/bin/env bash
# Wait for Unity's Assign Mission, then drive that one route.
set -o errexit
here="$(dirname "$(readlink --canonicalize "$0")")"
route=/mnt/c/ARPS/route.json
rm --force "$route"
read -r -p "Wheels raised, hand on power switch? Type GO to arm: " answer
[ "$answer" = "GO" ] || { echo "Not armed"; exit 1; }
docker cp "$here/route_runner.py" yahboom-ros2:/tmp/route_runner.py
echo "ARMED. Click Assign Mission in Unity. Ctrl+C cancels."
until [ -s "$route" ]; do sleep 0.5; done
sleep 0.5
docker cp "$route" yahboom-ros2:/tmp/route.json
docker exec --interactive --tty --env ROS_DOMAIN_ID=20 --env ROS_LOCALHOST_ONLY=0 yahboom-ros2 \
  bash --login -c 'source /opt/ros/humble/setup.bash && python3 -u -B /tmp/route_runner.py /tmp/route.json --armed'
