#!/usr/bin/env bash
# Spielt das fertige Linux-Programm ohne Bildschirm durch: alle Läufe aus tests/durchspiele.txt, mehrere nebeneinander. Für Windows macht das der Ablauf fabrik-tests.yml.
# Aufruf: tools/durchspielen.sh PROGRAMM [NAME …]   ohne Namen alle. ORDNER=… legt Protokolle und Stände dorthin, sonst in einen eigenen Ordner unter /tmp. ZUGLEICH=2 begrenzt, wie viele zugleich laufen.
# Jeder Lauf bekommt einen eigenen Benutzerordner, an echte Spielstände kommt nichts heran.
set -uo pipefail
hier="$(cd "$(dirname "$0")/.." && pwd)"
programm="$(realpath "${1:?Aufruf: tools/durchspielen.sh PROGRAMM [NAME …]}")"; shift
ordner="${ORDNER:-$(mktemp -d -t durchspielen-XXXXXX)}"; mkdir -p "$ordner"; ordner="$(realpath "$ordner")"
cp -rn "$hier"/tests/spielstaende/ebenen/*.json "$hier/testlabor" "$ordner/" 2>/dev/null
liste="$(grep -v '^#' "$hier/tests/durchspiele.txt" | sed 's/\r$//')"
[ -f "$ordner/alt.json" ] || liste="$(grep -v '{}/alt.json' <<< "$liste")" # der Stand aus 0.10 entsteht nur auf GitHub
if [ $# -gt 0 ]; then liste="$(while read -r name rest; do for wahl in "$@"; do [ "${name#!}" = "$wahl" ] && echo "$name $rest"; done; done <<< "$liste")"; fi
[ -n "$liste" ] || { echo "Keinen solchen Lauf gefunden"; exit 2; }

lauf() {
  local name="${1%% *}" schalter; name="${name#!}"; schalter="${1#* }"; schalter="${schalter//\{\}/$ordner}"
  read -ra teile <<< "$schalter"
  mkdir -p "$ordner/benutzer/$name"
  XDG_DATA_HOME="$ordner/benutzer/$name" XDG_CONFIG_HOME="$ordner/benutzer/$name" timeout 600 "$programm" --headless -- "${teile[@]}" > "$ordner/$name.log" 2>&1
  local code=$?
  if [ $code = 0 ]; then echo "OK      $name"; else echo "FEHLER  $name (Code $code$([ $code = 124 ] && echo ', Zeit abgelaufen')), $ordner/$name.log"; tail -25 "$ordner/$name.log" | sed 's/^/        /'; touch "$ordner/schlecht"; fi
}
export -f lauf; export programm ordner
rm -f "$ordner/schlecht"
je="${ZUGLEICH:-$(nproc)}"
for stufe in '^!' '^[^!]'; do grep "$stufe" <<< "$liste" | tr '\n' '\0' | xargs -0 -r -P "$je" -I{lauf} bash -c 'lauf "$1"' _ {lauf}; done
if [ -f "$ordner/neu.json" ]; then cmp "$ordner/werk.json" "$ordner/neu.json" && echo "OK      Werk nach Neustart bytegleich" || touch "$ordner/schlecht"; fi
[ ! -f "$ordner/schlecht" ]
