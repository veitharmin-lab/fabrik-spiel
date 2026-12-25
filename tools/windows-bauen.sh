#!/usr/bin/env bash
# Baut das fertige Windows-Programm als Zip. Auf dem Zielrechner muss nichts installiert sein.
# Braucht: .NET SDK 10, Godot 4.8 .NET als "godot" im Pfad und die passenden Export-Vorlagen.
# Aufruf: tools/windows-bauen.sh   ->  bin/windows/Fabrik-<Inhalt von VERSION>-Windows.zip
set -euo pipefail
cd "$(dirname "$0")/.."
version="$(cat VERSION)"
out="$PWD/bin/windows"; name="Fabrik-$version"
rm -rf "$out"; mkdir -p "$out/$name"
godot --headless --path . --import
godot --headless --path . --export-release Windows "$out/$name/Fabrik.exe"
test -s "$out/$name/Fabrik.exe" && test -s "$out/$name/Fabrik.pck" # Godot meldet Fehler nicht immer
sed "s/{version}/$version/" tools/liesmich.txt | sed 's/$/\r/' > "$out/$name/Lies mich.txt"
# Schrift, .NET und Godot dürfen nur mit ihren Lizenztexten weitergegeben werden
godot --headless --path . --script tools/lizenzen.gd -- "$out/lizenzen.txt"
sed 's/$/\r/' "$out/lizenzen.txt" > "$out/$name/Lizenzen.txt"; rm "$out/lizenzen.txt"
test "$(wc -c < "$out/$name/Lizenzen.txt")" -gt 50000
(cd "$out" && zip -qr9 "$name-Windows.zip" "$name")
ls -lh "$out/$name-Windows.zip"
