#!/bin/bash
# gif.sh ZIEL.gif: macht aus der Bauszene (alle.sh, f_bauen) ein kleines bewegtes Bild ohne Ton. itch.io nimmt es wie ein Bild, höchstens 3 MB.
# Nur der Teil mit ruhiger Kamera und ohne Fenster: Fährt die Kamera, wird die Datei mehrmals so groß.
ab=$(grep -oP "Szene ab Bild \K\d+" /tmp/s/f_bauen.log)
ffmpeg -v error -y -i /tmp/s/f_bauen.avi -vf "trim=start_frame=$((ab+15)):end_frame=$((ab+415)),setpts=(PTS-STARTPTS)/1.2,fps=12.5,tpad=stop_mode=clone:stop_duration=1.5,crop=1320:742:470:118,scale=880:-2:flags=lanczos,split[a][b];[a]palettegen=max_colors=200:stats_mode=full[p];[b][p]paletteuse=dither=none:diff_mode=rectangle" "$1" || exit 1
[ $(stat -c %s "$1") -gt 2950000 ] && echo "zu groß: $1"
ls -la "$1"
