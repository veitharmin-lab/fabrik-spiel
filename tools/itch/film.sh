#!/bin/bash
# film.sh NAME BREITExHOEHE -- Argumente
n=$1; r=$2; shift 2
timeout 580 xvfb-run -a -s "-screen 0 1920x1080x24" godot --path /home/user/v011/src --resolution $r --write-movie /tmp/s/f_$n.avi --fixed-fps 60 -- "$@" > /tmp/s/f_$n.log 2>&1
grep -E "Szene|Exception|SCRIPT ERROR|FEHLER" /tmp/s/f_$n.log | head -5
