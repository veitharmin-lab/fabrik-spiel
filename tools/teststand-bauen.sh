#!/usr/bin/env bash
# Baut einen Teststand als Zip für Windows, der neben dem echten Spiel laufen kann: eigener Name im Fenster und eigener Ordner
# für Spielstand und Einstellungen. Die Spielstände des echten Spiels liest und ändert er nicht. Gebaut wird der letzte Commit, nicht was offen herumliegt.
# Aufruf: tools/teststand-bauen.sh NAME [BEISPIELE]   ->  bin/teststand/Kilowatt-County-NAME.zip
#   NAME nur Buchstaben, Ziffern und Bindestrich. BEISPIELE ist ein Ordner mit Spielständen (*.json), zum Beispiel aus "tests kette ORDNER".
#   Zu jedem entsteht eine Datei zum Doppelklicken, die das Spiel damit öffnet. Gespeichert wird in so einem Beispiel nichts.
#   Statt eines Spielstands geht auch eine Datei *.args mit Startangaben in einer Zeile, zum Beispiel: --wind=alle --zoom=0.8
# Braucht dasselbe wie tools/windows-bauen.sh.
set -euo pipefail
cd "$(dirname "$0")/.."
name="${1:?NAME fehlt}"; examples="${2:+$(realpath "$2")}"
[[ "$name" =~ ^[A-Za-z0-9-]+$ ]] || { echo "NAME darf nur Buchstaben, Ziffern und Bindestriche enthalten"; exit 2; }
out="$PWD/bin/teststand"; full="Kilowatt-County-$name"; mkdir -p "$out"; rm -rf "${out:?}/$full" "$out/$full.zip"
work="$(mktemp -d)"; trap 'git worktree remove --force "$work/spiel" 2>/dev/null || true; rm -rf "$work"' EXIT
git worktree add -q --detach "$work/spiel" HEAD
(
  cd "$work/spiel"
  sed -i -E "s|^config/name=.*|config/name=\"Kilowatt County, $name\"|; s|^config/custom_user_dir_name=.*|config/custom_user_dir_name=\"Godot/app_userdata/$full\"|" project.godot
  grep -q "app_userdata/$full\"" project.godot # sonst würde er die echten Spielstände benutzen
  sed -i "s|Fabrik-Prototyp|$full|" tools/liesmich.txt tools/readme.txt
  dotnet build Fabrik.csproj -v q -nologo
  tools/windows-bauen.sh
)
mv "$work/spiel/bin/windows/Kilowatt-County-$(cat VERSION)" "$out/$full"
if [ -n "$examples" ]; then
  mkdir "$out/$full/beispiele"
  for f in "$examples"/*.json; do
    [ -e "$f" ] || continue
    b="$(basename "$f" .json)"; cp "$f" "$out/$full/beispiele/"
    printf '@echo off\r\ncd /d "%%~dp0"\r\nstart "" "Kilowatt County.exe" -- "--laden=beispiele\\%s.json"\r\n' "$b" > "$out/$full/Beispiel $b.cmd"
  done
  for f in "$examples"/*.args; do
    [ -e "$f" ] || continue
    b="$(basename "$f" .args)"
    printf '@echo off\r\ncd /d "%%~dp0"\r\nstart "" "Kilowatt County.exe" -- %s\r\n' "$(tr -d '\r\n' < "$f")" > "$out/$full/Beispiel $b.cmd"
  done
fi
git rev-parse HEAD | sed 's/$/\r/' > "$out/$full/Commit.txt"
(cd "$out" && zip -qr9 "$full.zip" "$full")
ls -lh "$out/$full.zip"
