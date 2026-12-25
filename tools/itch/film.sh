#!/bin/bash
# film.sh NAME BREITExHOEHE Startargumente: filmt eine Szene mit 60 Bildern je Sekunde nach /tmp/s/f_NAME.avi
# Der Ton des Spiels kommt mit in die Datei (48 kHz, Stereo). Für echte 1920x1080 braucht es eine override.cfg, die alle.sh anlegt.
n=$1; r=$2; shift 2
timeout 580 xvfb-run -a -s "-screen 0 1920x1080x24" godot --path "$(git rev-parse --show-toplevel)" --resolution $r --write-movie /tmp/s/f_$n.avi --fixed-fps 60 -- "$@" > /tmp/s/f_$n.log 2>&1
grep -E "Szene|Exception|SCRIPT ERROR|FEHLER" /tmp/s/f_$n.log | head -5
