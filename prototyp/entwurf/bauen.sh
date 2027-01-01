#!/usr/bin/env bash
# Baut den Versuch „Eine Welt 2“ als eigenes Programm für Windows und Linux, je 64 Bit. Auf dem Zielrechner muss nichts installiert sein.
# Er hat einen eigenen Namen und einen eigenen Ordner für Spielstände, das echte Spiel und seine Stände bleiben unberührt.
# Gebaut wird der letzte Commit in einer Kopie. An project.godot und export_presets.cfg des Spiels ändert sich nichts.
# Braucht: .NET SDK 10, Godot 4.8 .NET als "godot" im Pfad und die Export-Vorlagen für windows_x86_64 und linux_x86_64.
# Aufruf: prototyp/entwurf/bauen.sh [windows] [linux]   ->  bin/entwurf/Eine-Welt-2-Windows.zip und Eine-Welt-2-Linux.tar.gz
set -euo pipefail
cd "$(dirname "$0")/../.."
[ $# -gt 0 ] || set -- windows linux
for system in "$@"; do [[ "$system" =~ ^(windows|linux)$ ]] || { echo "Unbekanntes System: $system"; exit 2; }; done
out="$PWD/bin/entwurf"; name="Eine-Welt-2"; exe="Eine Welt 2"; commit="$(git rev-parse HEAD)"
mkdir -p "$out"
work="$(mktemp -d)"; trap 'git worktree remove --force "$work/spiel" 2>/dev/null || true; rm -rf "${work:?}"' EXIT
git worktree add -q --detach "$work/spiel" HEAD
cd "$work/spiel"
sed -i -E 's|^config/name=.*|config/name="Kilowatt County, Versuch Eine Welt 2"|; s|^config/custom_user_dir_name=.*|config/custom_user_dir_name="Godot/app_userdata/Kilowatt-County-Eine-Welt-2"|; s|^run/main_scene=.*|run/main_scene="res://prototyp/entwurf/entwurf.tscn"|' project.godot
grep -q 'app_userdata/Kilowatt-County-Eine-Welt-2"' project.godot # sonst läge alles im Ordner des echten Spiels
grep -q 'main_scene="res://prototyp/entwurf/entwurf.tscn"' project.godot
preset() { # Nummer, Name, System
  cat <<EOF
[preset.$1]

name="$2"
platform="$3"
runnable=true
advanced_options=false
dedicated_server=false
custom_features=""
export_filter="all_resources"
include_filter="game/pixel/*.json,prototyp/ebenen/bilder/*.json"
exclude_filter="*.md,tests/*,sim/*,game/klang/*"
export_path=""
encrypt_pck=false
encrypt_directory=false
script_export_mode=2

[preset.$1.options]

custom_template/debug=""
custom_template/release=""
debug/export_console_wrapper=0
binary_format/embed_pck=false
texture_format/s3tc_bptc=true
texture_format/etc2_astc=false
binary_format/architecture="x86_64"
dotnet/include_scripts_content=false
dotnet/include_debug_symbols=false
dotnet/embed_build_outputs=false
EOF
  if [ "$2" = Windows ]; then printf '%s\n' 'codesign/enable=false' 'application/modify_resources=true' 'application/file_version="0.0.0.0"' 'application/product_version="0.0.0.0"' 'application/product_name="Kilowatt County, Versuch Eine Welt 2"' 'application/file_description="Kilowatt County, Versuch Eine Welt 2"' ''; else echo; fi
}
{ preset 0 Windows "Windows Desktop"; preset 1 Linux Linux; } > export_presets.cfg
dotnet build Fabrik.csproj -v q -nologo
godot --headless --path . --import

for system in "$@"; do
  if [ "$system" = windows ]; then preset=Windows file="$exe.exe" end=$'\r' other=linux pack="$name-Windows.zip"; else preset=Linux file="$exe.x86_64" end="" other=windows pack="$name-Linux.tar.gz"; fi
  dir="$work/$system/$name"; mkdir -p "$dir"
  godot --headless --path . --export-release "$preset" "$dir/$file"
  test -s "$dir/$file" && test -s "$dir/$exe.pck" # Godot meldet Fehler nicht immer
  compgen -G "$dir/data_*/Fabrik.dll" >/dev/null || { echo "Das mitgelieferte .NET fehlt"; exit 1; }
  # Zeilen mit {windows} oder {linux} am Anfang gelten nur für dieses System
  legebei() { sed "/^{$other}/d; s/^{$system}//; s/\$/$end/" "$1" > "$dir/$2"; }
  legebei prototyp/entwurf/beilage/liesmich.txt "Lies mich.txt"; legebei prototyp/entwurf/beilage/readme.txt "Read me.txt"; legebei tools/lizenzen.txt "Lizenzen (Licences).txt"
  test "$(wc -c < "$dir/Lizenzen (Licences).txt")" -gt 50000 # Schrift, .NET und Godot dürfen nur mit ihren Lizenztexten weitergegeben werden
  printf '%s%s\n' "$commit" "$end" > "$dir/Commit.txt"
  if [ "$system" = windows ]; then (cd "$work/$system" && zip -qr9 "$work/$pack" "$name")
  else chmod +x "$dir/$file"; tar -C "$work/$system" -czf "$work/$pack" "$name"; fi # tar behält, dass die Datei ausführbar ist
  mv -f "$work/$pack" "$out/$pack"
done
ls -lh "$out/$name"-*
