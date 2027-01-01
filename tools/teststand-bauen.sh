#!/usr/bin/env bash
# Baut einen Teststand für Windows und Linux, der neben dem echten Spiel laufen kann: eigener Name im Fenster und eigener Ordner für Spielstand und Einstellungen.
# Die Spielstände des echten Spiels liest und ändert er nicht. Das Testlabor liegt immer bei. Gebaut wird der letzte Commit, nicht was offen herumliegt.
# Aufruf: tools/teststand-bauen.sh NAME [BEISPIELE]   ->  bin/teststand/Kilowatt-County-NAME-Windows.zip und ...-Linux.tar.gz
#   NAME nur Buchstaben, Ziffern und Bindestrich. SYSTEME="linux" davor baut nur eines.
#   BEISPIELE ist ein Ordner mit Spielständen (*.json), die es noch nicht als Vorlage im Testlabor gibt, zum Beispiel aus "tests kette ORDNER".
#   Zu jedem entsteht eine Datei zum Doppelklicken, die das Spiel damit öffnet. Gespeichert wird in so einem Beispiel nichts.
#   Statt eines Spielstands geht auch eine Datei *.args mit Startangaben in einer Zeile, zum Beispiel: --wind=alle --zoom=0.8
set -euo pipefail
cd "$(dirname "$0")/.."
export NAME="${1:?NAME fehlt}" BEISPIELE="${2:+$(realpath "$2")}" TESTLABOR=1
[[ "$NAME" =~ ^[A-Za-z0-9-]+$ ]] || { echo "NAME darf nur Buchstaben, Ziffern und Bindestriche enthalten"; exit 2; }
out="$PWD/bin/teststand"; full="Kilowatt-County-$NAME"; mkdir -p "$out"; rm -rf "$out/$full"-*
work="$(mktemp -d)"; trap 'git worktree remove --force "$work/spiel" 2>/dev/null || true; rm -rf "$work"' EXIT
git worktree add -q --detach "$work/spiel" HEAD
(
  cd "$work/spiel"
  sed -i -E "s|^config/name=.*|config/name=\"Kilowatt County, $NAME\"|; s|^config/custom_user_dir_name=.*|config/custom_user_dir_name=\"Godot/app_userdata/$full\"|" project.godot
  grep -q "app_userdata/$full\"" project.godot # sonst würde er die echten Spielstände benutzen
  sed -i "s|Fabrik-Prototyp|$full|" tools/liesmich.txt tools/readme.txt
  dotnet build Fabrik.csproj -v q -nologo
  # shellcheck disable=SC2086 # zwei Wörter, zwei Angaben
  tools/programm-bauen.sh ${SYSTEME:-}
)
mv "$work/spiel/bin/programm/$full"-* "$out/"
ls -lh "$out/$full"-*
