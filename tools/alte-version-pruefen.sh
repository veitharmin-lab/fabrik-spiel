#!/usr/bin/env bash
# Startet eine frühere, unveränderte Version des Spiels neben einem Stand, den die jetzige gespeichert hat, und prüft, dass sie ihn weder ändert noch verschiebt.
# Gespielt wird im unsichtbaren Fenster mit echten Tasten und Klicks, in einem eigenen Ordner. Der echte Benutzerordner wird nie angefasst.
#   git worktree add --detach ../v011 v0.11
#   tools/alte-version-pruefen.sh ../v011 [STAND.json]
#   NEU=PFAD     eine andere Arbeitskopie statt dieser als „jetzige Version“
#   ORDNER=PFAD  leerer Zwischenordner, der liegen bleibt, darin auch Bilder. Ohne ihn ist am Ende alles wieder weg
# Braucht godot, dotnet, Xvfb, xdotool und import (ImageMagick). Dauert je alter Version etwa fünf Minuten, bei vollem Rechner länger.
set -uo pipefail
here=$(cd "$(dirname "$0")/.." && pwd)
old=$(cd "${1:?Pfad der alten Version fehlt}" && pwd); stand=$(realpath "${2:-$here/tests/spielstaende/planet-mitte.json}"); new=$(cd "${NEU:-$here}" && pwd)
work=${ORDNER:-}; own=; [ -n "$work" ] || own=$(mktemp -d); work=$(realpath -m "${work:-$own}"); mkdir -p "$work"
failed=0; screen=; game=; version=$(git -C "$old" describe --tags --always)
tidy() { [ -z "$game" ] || kill "$game" 2>/dev/null; [ -z "$screen" ] || kill "$screen" 2>/dev/null; [ -z "$own" ] || rm -r "${own:?}"; }
trap tidy EXIT; trap 'exit 2' INT TERM
check() { if [ "$2" = 0 ]; then echo "OK     $1"; else echo "FEHLER $1"; failed=$((failed + 1)); fi; }
stop() { echo "Abbruch: $1"; tail -n 5 "$work/spiel.log" 2>/dev/null; exit 2; }

[ -z "$(ls -A "$work")" ] || stop "$work ist nicht leer"
[ -z "$(git -C "$old" status --porcelain -uno)" ] || stop "$old ist verändert"
for copy in "$old" "$new"; do # bauen und Bilder einlesen, falls noch nicht geschehen
  [ -e "$copy/.godot/mono/temp/bin/Debug/Fabrik.dll" ] || dotnet build "$copy/Fabrik.csproj" -v q -nologo >"$work/bauen.log" 2>&1 || stop "$copy baut nicht"
  [ -d "$copy/.godot/imported" ] || (cd "$copy" && timeout 900 godot --headless --path . --import >"$work/import.log" 2>&1)
done

# --- Bildschirm. Ohne Fensterverwaltung kennt niemand WM_DELETE_WINDOW, dann überhörte das Spiel die Bitte zu schließen
Xvfb -displayfd 9 -screen 0 1600x900x24 -noreset -nolisten tcp 9>"$work/anzeige" >/dev/null 2>&1 & screen=$!
for _ in $(seq 100); do [ -s "$work/anzeige" ] && break; sleep 0.1; done
DISPLAY=:$(tr -d '\n' <"$work/anzeige"); export DISPLAY
cat >"$work/fenster.py" <<'P'
import ctypes, sys
from ctypes import c_int, c_long, c_ulong, c_void_p, c_char_p
x = ctypes.CDLL("libX11.so.6")
x.XOpenDisplay.restype = c_void_p; x.XOpenDisplay.argtypes = [c_char_p]
x.XInternAtom.restype = c_ulong; x.XInternAtom.argtypes = [c_void_p, c_char_p, c_int]
x.XSendEvent.argtypes = [c_void_p, c_ulong, c_int, c_long, c_void_p]; x.XSync.argtypes = [c_void_p, c_int]
class Message(ctypes.Structure):
    _fields_ = [("type", c_int), ("serial", c_ulong), ("send", c_int), ("display", c_void_p), ("window", c_ulong), ("kind", c_ulong), ("format", c_int), ("data", c_long * 5), ("rest", c_long * 24)]
d = x.XOpenDisplay(None); close = x.XInternAtom(d, b"WM_DELETE_WINDOW", 0)
if len(sys.argv) > 1: # wie ein Klick auf das Kreuz am Fenster
    m = Message(type=33, send=1, display=d, window=int(sys.argv[1]), kind=x.XInternAtom(d, b"WM_PROTOCOLS", 0), format=32); m.data[0] = close
    x.XSendEvent(d, m.window, 0, 0, ctypes.byref(m))
x.XSync(d, 0)
P
python3 "$work/fenster.py" || stop "kein Bildschirm"

# --- Spielen
# Jeder Fall bekommt einen neuen Ordner. Auf Windows ist „godot“ und „Godot“ dasselbe, hier sorgt eine Verknüpfung dafür
folder() { data="$work/$1"; user="$data/Godot/app_userdata/Fabrik-Prototyp"; mkdir -p "$user"; ln -s Godot "$data/godot"; }
begin()
{
  (cd "$1" && XDG_DATA_HOME="$data" XDG_CONFIG_HOME="$data/config" XDG_CACHE_HOME="$data/cache" LANG=de_DE.UTF-8 exec godot --path .) >"$work/spiel.log" 2>&1 & game=$!
  window=; for _ in $(seq 400); do window=$(xdotool search --name 'Fabrik-Prototyp|Kilowatt County' 2>/dev/null | head -n 1); [ -z "$window" ] || break; sleep 0.5; done
  [ -n "$window" ] || stop "kein Fenster"; sleep 6
}
end() { for _ in 1 2 3; do python3 "$work/fenster.py" "$window"; for _ in $(seq 200); do kill -0 "$game" 2>/dev/null || { game=; return; }; sleep 0.5; done; done; stop "das Spiel schließt nicht"; }
picture() { import -window root "$work/$version-$1.png" 2>/dev/null; }
click() { xdotool mousemove "$1" "$2"; sleep 0.3; xdotool click 1; }
sum() { sha256sum "$1" 2>/dev/null | cut -d' ' -f1; }
number() { grep -o '^{"Version":[0-9]*' "$1" | grep -o '[0-9]*$'; }
there() { for _ in $(seq 200); do compgen -G "$user/$1" >/dev/null && return 0; [ -z "${2:-}" ] || "$2"; sleep 1; done; picture haengt; return 1; }
# Bei vollem Rechner braucht das Menü mal länger. An dieser Stelle hat es nur Hintergrund, in beiden Versionen denselben
menu() { [ "$(import -window root -crop 1x1+730+500 -depth 8 txt:- | grep -o '#[0-9A-F]\{6\}' | head -n 1)" = "#262D35" ]; }
# Der Knopf will innerhalb von vier Sekunden ein zweites Mal gedrückt sein („Wirklich? Nochmal“)
restart() { if menu; then click $fresh; sleep 0.7; click $fresh; else xdotool key Escape; fi; sleep 3; }
# Wartet auf das Speichern alle 30 Sekunden. Mit „wiese“ wählt es auf dem Startbildschirm die oberste Landschaft, noch einmal zu klicken schadet nicht
saves()
{
  local before; before=$(sum "$user/$1")
  for _ in $(seq 200); do [ "${2:-}" != wiese ] || click 430 215; for _ in 1 2 3 4; do [ ! -e "$user/$1" ] || [ "$(sum "$user/$1")" = "$before" ] || return 0; sleep 1; done; done
  picture haengt; return 1
}
case "$version" in v0.1[01]*) fresh="323 551" ;; *) fresh="318 764" ;; esac # „Neues Spiel“ im Menü

# --- Die jetzige Version übernimmt den alten Stand und spielt damit
echo "Alt: $version ($old)"; echo "Neu: $(git -C "$new" describe --tags --always --dirty) ($new)"; echo "Stand: $stand"
format=$(grep -o 'const int Version = [0-9]*' "$new/sim/Save.cs" | grep -o '[0-9]*$'); mine="spielstand$format"; [ "$format" != 1 ] || mine=spielstand
folder basis; base=$user; cp "$stand" "$user/spielstand.json"
begin "$new"; saves "$mine.json"; check "Die jetzige Version spielt damit und speichert als $mine.json, Format $(number "$user/$mine.json")" $?; end
[ "$mine" = spielstand ] || { cmp -s "$stand" "$user/spielstand.json"; check "  das alte spielstand.json ist dabei Byte für Byte gleich geblieben" $?; }
# Auch beiseitegelegte Stände und mehr Sicherungen, als eine alte Version behielte
for day in 01 02 03 04 05 06 07; do cp "$user/$mine.json" "$user/$mine.sicherung-202612$day-120000-abcdef12.json"; done
for kind in alt defekt altsicherung; do cp "$user/$mine.json" "$user/$mine.$kind-20261208-120000.json"; done
sums() { (cd "$user" && find . -maxdepth 1 -name "$mine.*json" -exec sha256sum {} + | sort -k2); }
sums >"$work/vorher.txt"; cp "$user/$mine.json" "$work/stand.json"; echo "       $(wc -l <"$work/vorher.txt") Dateien der jetzigen Version"

prepare() { echo "$2"; folder "$1"; cp -p "$base/$mine".*json "$user/"; [ -z "${3:-}" ] || cp "$3" "$user/spielstand.json"; }
untouched()
{
  sums >"$work/nachher.txt"; cmp -s "$work/vorher.txt" "$work/nachher.txt"; local rc=$?
  check "  alle Dateien der jetzigen Version sind unverändert da" $rc; [ $rc = 0 ] || diff "$work/vorher.txt" "$work/nachher.txt" | grep '^[<>]' | cut -c1-14,67-
  (cd "$new" && XDG_DATA_HOME="$data" timeout 600 godot --headless --path . -- --laden="$user/$mine.json" --sichern="$data/wieder.json") >"$work/laden.log" 2>&1
  cmp -s "$work/stand.json" "$data/wieder.json"; check "  und die jetzige Version lädt dort genau dieselbe Welt" $?
}

prepare fall1 "1. Die alte Version öffnen, über 30 Sekunden laufen lassen, schließen" "$stand"
begin "$old"; saves spielstand.json; check "  sie hat von selbst gespeichert, in ihr spielstand.json" $?; picture 1-weiterspielen
before=$(sum "$user/spielstand.json"); end; [ "$(sum "$user/spielstand.json")" != "$before" ]; check "  und beim Schließen noch einmal" $?; untouched

prepare fall2 "2. Im Menü der alten Version „Neues Spiel“" "$stand"
begin "$old"; saves spielstand.json; there 'spielstand.alt-*' restart; check "  ihr altes Spiel liegt als spielstand.alt- daneben" $?; sleep 4; picture 2-start
saves spielstand.json wiese; check "  das neue ist gespeichert" $?; end; untouched

if [ "$mine" != spielstand ]; then
  prepare fall3 "3. Es gibt nur Dateien der jetzigen Version"
  begin "$old"; picture 3-start; ! grep -q "Spielstand" "$work/spiel.log"; check "  die alte findet keinen Stand und fragt nichts" $?
  saves spielstand.json wiese; check "  ihr neues Spiel ist gespeichert" $?; end; untouched

  prepare fall4 "4. Jemand hat eine Kopie des neuen Stands von Hand als spielstand.json hingelegt: „Neues Spiel anfangen“" "$work/stand.json"
  begin "$old"; picture 4-frage; grep -q "Spielstand nicht lesbar" "$work/spiel.log"; check "  sie lehnt ihn ab, statt ihn verkürzt zurückzuschreiben ($(grep -m1 -o 'Spielstand hat Version.*' "$work/spiel.log"))" $?
  xdotool key Return; there 'spielstand.defekt-*'; check "  und legt diese Kopie beiseite" $?
  cmp -s "$work/stand.json" "$(compgen -G "$user/spielstand.defekt-*" | tail -n 1)"; check "  sie ist noch der ganze Stand" $?
  sleep 4; saves spielstand.json wiese; check "  das neue Spiel ist gespeichert" $?; end; untouched

  if grep -q UseBackup "$old/game/SaveFile.cs"; then
    prepare fall5 "5. Dasselbe mit einer Sicherung der alten Version: „Sicherung laden“" "$work/stand.json"; cp "$stand" "$user/spielstand.sicherung-20261130-120000-abcdef12.json"
    begin "$old"; picture 5-frage; xdotool key Return; there 'spielstand.defekt-*'; saves spielstand.json; [ "$(number "$user/spielstand.json")" = 1 ]; check "  sie spielt mit ihrer Sicherung weiter" $?
    picture 5-danach; end; untouched
  fi

  prepare zuletzt "Zuletzt spielt die jetzige Version dort weiter, wo die alte ein neues Spiel begonnen hat"; cp "$data/../fall2/Godot/app_userdata/Fabrik-Prototyp"/spielstand.*json "$user/"
  theirs=$(cd "$user" && sha256sum spielstand.*json); begin "$new"; saves "$mine.json"; picture 6-neu; end
  python3 -I - "$work/stand.json" "$user/$mine.json" <<'P'
import json, sys
a, b = (json.load(open(p)) for p in sys.argv[1:]); print(f"       Tick {a['Tick']} zu {b['Tick']}, Geld {a['Money']} zu {b['Money']}")
sys.exit(not (a["Tick"] < b["Tick"] and a["Seed"] == b["Seed"] and a["Money"] <= b["Money"] and all(bool(a.get(k)) == bool(b.get(k)) for k in ("Realm", "Regions", "Rivals", "Freight", "Energies"))))
P
  check "  es ist dasselbe Spiel, nur weiter, mit Karten und Regionen" $?
  [ "$theirs" = "$(cd "$user" && sha256sum spielstand.*json)" ]; check "  und keine Datei der alten Version hat sich verändert" $?
fi
[ $failed = 0 ] && echo "Alles in Ordnung mit $version." || echo "$failed Prüfungen fehlgeschlagen mit $version."
exit $((failed > 0))
