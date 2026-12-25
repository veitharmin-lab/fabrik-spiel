#!/bin/bash
# schnitt.sh ZIEL(ohne Endung): schneidet /tmp/s/f_*.avi zu einem Clip mit weichen Überblendungen, Bild und Ton aus dem Spiel
Z=$1; X=0.4; D=${D:-/tmp/s}; in=(); fc=""; i=0; len=()
# Name:Tempo, das Tempo gilt auch für den Ton (ohne die Tonhöhe zu ändern)
for t in ${SZENEN:-a:1 bauen:1.3 stadt:1.05 kette:1 rad:1 welt:1}; do
  n=${t%%:*}; v=${t##*:}
  ab=$(grep -oP "Szene ab Bild \K\d+" $D/f_$n.log); bis=$(grep -oP "Szene bis Bild \K\d+" $D/f_$n.log)
  in+=(-i $D/f_$n.avi)
  fc+="[$i:v]trim=start_frame=$((ab+3)):end_frame=$bis,setpts=(PTS-STARTPTS)/$v,fps=60,settb=1/60,format=yuv420p[v$i];"
  fc+="[$i:a]atrim=start=$(python3 -c "print(($ab+3)/60)"):end=$(python3 -c "print($bis/60)"),asetpts=PTS-STARTPTS,atempo=$v[a$i];"
  len+=($(python3 -c "print(($bis-$ab-3)/60/$v)")); i=$((i+1))
done
off=0; prev=0
for ((k=1;k<i;k++)); do
  off=$(python3 -c "print($off+${len[$((k-1))]}-$X)")
  [ $k = 1 ] && pv=v0 pa=a0 || { pv=x$((k-1)); pa=y$((k-1)); }
  fc+="[$pv][v$k]xfade=transition=fade:duration=$X:offset=$off[x$k];[$pa][a$k]acrossfade=d=$X:c1=qsin:c2=qsin[y$k];"
done
ges=$(python3 -c "print($off+${len[$((i-1))]})"); aus=$(python3 -c "print($ges-1.2)")
fc+="[x$((i-1))]fade=t=in:d=0.3,fade=t=out:st=$(python3 -c "print($ges-0.6)"):d=0.6,scale=1920:1080:in_range=pc:out_range=tv:out_color_matrix=bt709,format=yuv420p[o];"
fc+="[y$((i-1))]afade=t=in:d=0.4,afade=t=out:st=$aus:d=1.2[t]"
ffmpeg -v error -y "${in[@]}" -filter_complex "$fc" -map "[o]" -map "[t]" -c:v libx264 -preset medium -crf 19 -color_primaries bt709 -color_trc bt709 -colorspace bt709 -c:a pcm_s16le $Z.mov || exit 1
# Ton auf übliche Lautheit bringen: messen, dann alles um denselben Betrag lauter oder leiser, damit leise Stellen leise bleiben
laut=$(ffmpeg -hide_banner -i $Z.mov -map 0:a -af ebur128=peak=true -f null - 2>&1 | tail -14)
g=$(LAUT="$laut" python3 -c "
import os,re
t=os.environ['LAUT']; i=re.search(r'I:\s+(-?[\d.]+|-inf|nan) LUFS',t); p=re.search(r'Peak:\s+(-?[\d.]+|-inf|nan) dBFS',t)
i,p=(float(m[1]) if m else float('-inf') for m in (i,p))
print(0 if i<-60 or p==float('-inf') else round(min(-16-i,-1.5-p),1))")
[ "$g" = 0 ] && echo "Kein Ton im Clip"
ffmpeg -v error -y -i $Z.mov -map 0:v -map 0:a -c:v copy -af volume=${g}dB -c:a aac -b:a 192k -ar 48000 -movflags +faststart $Z.mp4 && rm $Z.mov
echo "Clip $ges s, Ton um $g dB geändert"; ls -la $Z.mp4
