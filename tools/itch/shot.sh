#!/bin/bash
# shot.sh name args...
n=$1; shift
timeout 100 xvfb-run -a -s "-screen 0 1920x1080x24" godot --path "$(git rev-parse --show-toplevel)" --resolution ${R:-1920x1080} -- "$@" --shot=/tmp/s/$n.png > /tmp/s/$n.log 2>&1
grep -E "Bild:|ERROR: [^C]|Exception" /tmp/s/$n.log | head -3
