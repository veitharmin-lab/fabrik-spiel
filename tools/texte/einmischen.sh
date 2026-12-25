#!/bin/sh
# Mischt einen Zweig ein, der noch keine T(...) um seine Texte hat: Klammern weg, einmischen, Klammern neu.
# Aufruf: tools/texte/einmischen.sh origin/claude/...
set -e
cd "$(dirname "$0")/../.."
[ -n "$1" ] || { echo "Welcher Zweig?"; exit 1; }
[ -z "$(git status --porcelain --untracked-files=no)" ] || { echo "Erst sichern, was offen ist."; exit 1; }
werkzeug() { dotnet run --project tools/texte -- "$@"; }
werkzeug nehmen
git diff --quiet || git commit -qam "Klammern um die Texte kurz weg, zum Einmischen [skip ci]"
git merge --no-edit "$1" || { echo "Erst den Streit lösen und sichern, dann: dotnet run --project tools/texte -- setzen"; exit 1; }
werkzeug setzen
git diff --quiet || git commit -qam "Klammern um alle Texte [skip ci]"
werkzeug pruefen leise || echo "Diese Texte brauchen noch eine Übersetzung, siehe docs/texte.md"
