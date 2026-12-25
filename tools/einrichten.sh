#!/usr/bin/env bash
# Richtet einen frischen Linux-Rechner (Cloud-Thread) zum Bauen und Prüfen ein. Was schon da ist, bleibt. Mehrfach aufrufen schadet nicht.
#   tools/einrichten.sh          dotnet 10, Tests bauen     (reicht für alles in sim/ und tests/)
#   tools/einrichten.sh godot    dazu Godot 4.8 .NET, unsichtbarer Bildschirm, Spiel bauen und Bilder einlesen
set -euo pipefail
cd "$(dirname "$0")/.."
log=$(mktemp); trap 'rm -f "$log"' EXIT
quiet() { "$@" >"$log" 2>&1 || { tail -20 "$log"; echo "Fehlgeschlagen: $*"; exit 1; }; }
packages=()
command -v dotnet >/dev/null || packages+=(dotnet-sdk-10.0)
if [ "${1:-}" = godot ]; then
  command -v xvfb-run >/dev/null || packages+=(xvfb)
  command -v unzip >/dev/null || packages+=(unzip)
fi
if [ ${#packages[@]} -gt 0 ]; then
  export DEBIAN_FRONTEND=noninteractive
  apt-get install -y "${packages[@]}" >"$log" 2>&1 || { apt-get update >/dev/null 2>&1 || true; quiet apt-get install -y "${packages[@]}"; }
fi
if [ "${1:-}" = godot ] && ! command -v godot >/dev/null; then
  base=https://github.com/godotengine/godot-builds/releases/download/4.8-stable
  file=Godot_v4.8-stable_mono_linux_x86_64
  mkdir -p /opt/godot; cd /opt/godot
  quiet curl -sSfLO "$base/$file.zip"
  quiet curl -sSfLO "$base/SHA512-SUMS.txt"
  quiet sha512sum -c --ignore-missing SHA512-SUMS.txt
  quiet unzip -qo "$file.zip"; rm -f "$file.zip"
  ln -sf "/opt/godot/$file/Godot_v4.8-stable_mono_linux.x86_64" /usr/local/bin/godot
  cd - >/dev/null
fi
quiet dotnet build tests -c Release -v q -nologo
echo "Tests: dotnet run --project tests -c Release --no-build -- logic"
if [ "${1:-}" = godot ]; then
  quiet dotnet build Fabrik.csproj -v q -nologo
  quiet timeout 600 godot --headless --path . --import
  echo "Spiel: xvfb-run -a godot --path . -- --playtest=fabrik"
fi
