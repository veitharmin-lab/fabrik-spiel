#!/bin/bash
# schnitt.sh ZIEL(ohne Endung): schneidet /tmp/s/f_*.avi zu einem Clip mit weichen Überblendungen, dazu ein kurzes GIF
Z=$1; X=0.4; in=(); fc=""; i=0; len=()
# Name:Tempo
for t in a:1 bauen:1.3 stadt:1.05 kette:1 rad:1 region:1; do
  n=${t%%:*}; v=${t##*:}
  ab=$(grep -oP "Szene ab Bild \K\d+" /tmp/s/f_$n.log); bis=$(grep -oP "Szene bis Bild \K\d+" /tmp/s/f_$n.log)
  in+=(-i /tmp/s/f_$n.avi)
  fc+="[$i:v]trim=start_frame=$((ab+3)):end_frame=$bis,setpts=(PTS-STARTPTS)/$v,fps=60,settb=1/60,format=yuv420p[v$i];"
  len+=($(python3 -c "print(($bis-$ab-3)/60/$v)")); i=$((i+1))
done
off=0; prev=v0
for ((k=1;k<i;k++)); do off=$(python3 -c "print($off+${len[$((k-1))]}-$X)"); fc+="[$prev][v$k]xfade=transition=fade:duration=$X:offset=$off[x$k];"; prev=x$k; done
ges=$(python3 -c "print($off+${len[$((i-1))]})")
fc+="[$prev]fade=t=in:d=0.3,fade=t=out:st=$(python3 -c "print($ges-0.6)"):d=0.6,scale=1920:1080:in_range=pc:out_range=tv:out_color_matrix=bt709,format=yuv420p[o]"
ffmpeg -v error -y "${in[@]}" -filter_complex "$fc" -map "[o]" -an -c:v libx264 -preset slow -crf 19 -color_primaries bt709 -color_trc bt709 -colorspace bt709 -movflags +faststart $Z.mp4
echo "Clip $ges s"; ls -la $Z.mp4
