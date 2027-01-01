#!/usr/bin/env bash
# Baut das fertige Windows-Programm als Zip. Auf dem Zielrechner muss nichts installiert sein.
# Braucht: .NET SDK 10, Godot 4.8 .NET als "godot" im Pfad und die passenden Export-Vorlagen.
# Aufruf: tools/windows-bauen.sh   ->  bin/windows/Kilowatt-County-<Inhalt von VERSION>-Windows.zip
set -euo pipefail
cd "$(dirname "$0")/.."
version="$(cat VERSION)"
out="$PWD/bin/windows"; name="Kilowatt-County-$version"; exe="Kilowatt County"
rm -rf "$out"; mkdir -p "$out/$name"
# Die Eigenschaften der .exe nennen die Version mit vier Zahlen. Nach dem Bau steht die Datei wieder da wie vorher.
presets="$(cat export_presets.cfg)"; trap 'printf "%s\n" "$presets" > export_presets.cfg' EXIT
sed -i -E "s/^(application\/(file|product)_version)=.*/\1=\"$(cut -d. -f1-4 <<< "$version.0.0.0")\"/" export_presets.cfg
godot --headless --path . --import
godot --headless --path . --export-release Windows "$out/$name/$exe.exe"
test -s "$out/$name/$exe.exe" && test -s "$out/$name/$exe.pck" # Godot meldet Fehler nicht immer
legebei() { sed "s/{version}/$version/" "tools/$1" | sed 's/$/\r/' > "$out/$name/$2"; }
legebei readme.txt "Read me.txt"; legebei liesmich.txt "Lies mich.txt"; legebei lizenzen.txt "Lizenzen (Licences).txt"
test "$(wc -c < "$out/$name/Lizenzen (Licences).txt")" -gt 50000 # Schrift, .NET und Godot dürfen nur mit ihren Lizenztexten weitergegeben werden
(cd "$out" && zip -qr9 "$name-Windows.zip" "$name")
ls -lh "$out/$name-Windows.zip"
