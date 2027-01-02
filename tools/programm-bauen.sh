#!/usr/bin/env bash
# Baut das fertige Programm für Windows und Linux, je 64 Bit. Auf dem Zielrechner muss nichts installiert sein.
# Braucht: .NET SDK 10, Godot 4.8 .NET als "godot" im Pfad und die Export-Vorlagen für windows_x86_64 und linux_x86_64.
# Aufruf: tools/programm-bauen.sh [windows] [linux]   ohne Angabe beide
#   ->  bin/programm/Kilowatt-County-<Inhalt von VERSION>-Windows.zip und ...-Linux.tar.gz
# Zum Ausprobieren neben dem echten Spiel: tools/teststand-bauen.sh. Es setzt NAME, TESTLABOR und BEISPIELE, eine Veröffentlichung setzt nichts davon.
set -euo pipefail
cd "$(dirname "$0")/.."
[ $# -gt 0 ] || set -- windows linux
for system in "$@"; do [[ "$system" =~ ^(windows|linux)$ ]] || { echo "Unbekanntes System: $system"; exit 2; }; done
version="$(cat VERSION)"
out="$PWD/bin/programm"; name="Kilowatt-County-${NAME:-$version}"; exe="Kilowatt County"
# Die Eigenschaften der .exe nennen die Version mit vier Zahlen. Nach dem Bau steht die Datei wieder da wie vorher.
presets="$(cat export_presets.cfg)"; trap 'printf "%s\n" "$presets" > export_presets.cfg' EXIT
sed -i -E "s/^(application\/(file|product)_version)=.*/\1=\"$(cut -d. -f1-4 <<< "$version.0.0.0")\"/" export_presets.cfg
godot --headless --path . --import
mkdir -p "$out"

# Eine Datei zum Doppelklicken: starter NAME SCHALTER …
starter() {
  if [ "$system" = windows ]; then printf '@echo off\r\ncd /d "%%~dp0"\r\nstart "" "%s" -- %s\r\n' "$file" "${*:2}" > "$dir/$1.cmd"; return; fi
  cat > "$dir/$1.sh" <<EOF
#!/bin/sh
cd "\$(dirname "\$0")" || exit 1
[ \$# -eq 0 ] || exec "./$file" -- "\$@" # eigene Schalter: im Terminal, mit Ausgabe
# Ohne Schalter läuft das Spiel für sich weiter, auch wenn das Fenster zugeht, aus dem es gestartet wurde
log=Start.log; : 2>/dev/null > "\$log" || log=/dev/null
nohup "./$file" -- ${*:2} > "\$log" 2>&1 &
EOF
  chmod +x "$dir/$1.sh"
}

for system in "$@"; do
  if [ "$system" = windows ]; then preset=Windows file="$exe.exe" end=$'\r' other=linux; else preset=Linux file="$exe.x86_64" end="" other=windows; fi
  dir="$out/$system/$name"; rm -rf "${out:?}/$system" "$out/$name-$preset".*; mkdir -p "$dir"
  godot --headless --path . --export-release "$preset" "$dir/$file"
  test -s "$dir/$file" && test -s "$dir/$exe.pck" # Godot meldet Fehler nicht immer
  compgen -G "$dir/data_*/Fabrik.dll" >/dev/null || { echo "Das mitgelieferte .NET fehlt"; exit 1; }
  # Zeilen mit {windows} oder {linux} am Anfang gelten nur für dieses System, die mit {test} davor nur für einen Teststand
  legebei() { sed "${TESTLABOR:+s/^{test\}//;}/^{test}/d; /^{$other}/d; s/^{$system}//; s/{version}/$version/; s/\$/$end/" "tools/$1" > "$dir/$2"; }
  legebei readme.txt "Read me.txt"; legebei liesmich.txt "Lies mich.txt"; legebei lizenzen.txt "Lizenzen (Licences).txt"
  test "$(wc -c < "$dir/Lizenzen (Licences).txt")" -gt 50000 # Schrift, .NET und Godot dürfen nur mit ihren Lizenztexten weitergegeben werden
  if [ -n "${TESTLABOR:-}" ]; then mkdir "$dir/testlabor"; cp -r testlabor/katalog.json testlabor/vorlagen "$dir/testlabor/"; starter Testlabor --labor; fi
  if [ -n "${BEISPIELE:-}" ]; then
    mkdir "$dir/beispiele"
    for f in "$BEISPIELE"/*.json; do [ ! -e "$f" ] || { b="$(basename "$f" .json)"; cp "$f" "$dir/beispiele/"; starter "Beispiel $b" "\"--laden=beispiele/$b.json\""; }; done
    for f in "$BEISPIELE"/*.args; do [ ! -e "$f" ] || starter "Beispiel $(basename "$f" .args)" "$(tr -d '\r\n' < "$f")"; done
  fi
  if [ -n "${NAME:-}" ]; then git rev-parse HEAD | sed "s/\$/$end/" > "$dir/Commit.txt"; fi
  if [ "$system" = windows ]; then (cd "$out/$system" && zip -qr9 "$out/$name-Windows.zip" "$name")
  else chmod +x "$dir/$file"; tar -C "$out/$system" -czf "$out/$name-Linux.tar.gz" "$name"; fi # tar behält, dass die Datei ausführbar ist
done
ls -lh "$out/$name"-*
