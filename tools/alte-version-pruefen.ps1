# Können ausgelieferte alte Versionen einen neuen Spielstand beschädigen? Startet die echten Programme so, wie ein Spieler sie startet.
# Aufruf auf Windows: pwsh tools/alte-version-pruefen.ps1 -Neu "...\Kilowatt County.exe" -Alt "...\Fabrik.exe","...\Kilowatt County.exe" -Frueh 0.11.json -Spaet planet.json
# Alles läuft in einem eigenen Ordner (APPDATA zeigt dorthin), an die echten Spielstände kommt nichts heran. Für Linux: tools/alte-version-pruefen.sh
param([string]$Neu, [string[]]$Alt, [string]$Frueh, [string]$Spaet, [int]$Sekunden = 40)
$ErrorActionPreference = 'Stop'
$script:schlecht = 0
$wurzel = Join-Path ([IO.Path]::GetTempPath()) "alte-version-$PID"
$ordner = Join-Path $wurzel 'Godot\app_userdata\Fabrik-Prototyp'
$env:APPDATA = $wurzel
# Bei jedem neuen Format hier mitziehen: SaveGame.Version in sim/Save.cs
$format = 3
$meine = "spielstand$format.json"

function Pruefe([string]$was, [bool]$gut, [string]$dazu = '') { if (-not $gut) { $script:schlecht++ }; Write-Host "$(if ($gut) { 'OK    ' } else { 'FEHLER' }) $was $dazu" }
function Leeren { if (Test-Path $wurzel) { Remove-Item $wurzel -Recurse -Force }; New-Item $ordner -ItemType Directory -Force | Out-Null }
# Alle Dateien der neuen Version, mit Prüfsumme. Die Sperrdatei zählt nicht, sie verschwindet mit dem Spiel
function Neue { $h = @{}; Get-ChildItem $ordner -Filter "spielstand$format.*" | Where-Object { $_.Name -notlike '*.offen' } | ForEach-Object { $h[$_.Name] = (Get-FileHash $_.FullName).Hash }; $h }
function Gleich($a, $b) { $a.Count -gt 0 -and $a.Count -eq $b.Count -and -not ($a.Keys | Where-Object { $a[$_] -ne $b[$_] }) }
function Stand([string]$datei) { $p = Join-Path $ordner $datei; if (Test-Path $p) { Get-Content $p -Raw | ConvertFrom-Json } }
function Ebenen($stand) { if ($stand.Realm) { @($stand.Realm.Boards | Where-Object { $_ }).Count } else { 0 } }
# Startet ohne Zusätze, lässt laufen und schließt das Fenster wie ein Spieler. Bleibt eine Frage offen, wird beendet
function Spiele([string]$exe) {
  $p = Start-Process $exe -WorkingDirectory (Split-Path $exe) -PassThru
  Start-Sleep $Sekunden
  if ($p.HasExited) { Pruefe "$(Split-Path $exe -Leaf) läuft" $false "Fehlercode $($p.ExitCode)"; return $false }
  $null = $p.CloseMainWindow()
  if ($p.WaitForExit(15000)) { return $true }
  $p.Kill(); $p.WaitForExit(); return $false
}

# 1. Ein Stand aus 0.11 wird übernommen, das Original bleibt liegen
Leeren
Copy-Item $Frueh (Join-Path $ordner 'spielstand.json')
$vorher = (Get-FileHash (Join-Path $ordner 'spielstand.json')).Hash
$zu = Spiele $Neu
$neuer = Stand $meine
Pruefe 'Die neue Version übernimmt den Stand aus 0.11 und spielt damit weiter' ($zu -and $neuer -and $neuer.Version -eq $format -and $neuer.Tick -gt (Stand 'spielstand.json').Tick) "Tick $($neuer.Tick)"
Pruefe '  das Original bleibt unverändert liegen' ((Get-FileHash (Join-Path $ordner 'spielstand.json')).Hash -eq $vorher)

foreach ($exe in $Alt) {
  $name = Split-Path (Split-Path $exe) -Leaf
  # 2. Später Stand mit Land, Kontinent und Planet, daneben ein alter: Die alte Version spielt nur ihren eigenen weiter
  Leeren
  Copy-Item $Spaet (Join-Path $ordner $meine); Copy-Item $Frueh (Join-Path $ordner 'spielstand.json')
  $null = Spiele $Neu
  $summen = Neue; $stand = Stand $meine; $ebenen = Ebenen $stand; $alterTick = (Stand 'spielstand.json').Tick
  $zu = Spiele $exe
  Pruefe "$name spielt seinen eigenen Stand weiter" ($zu -and (Stand 'spielstand.json').Tick -gt $alterTick) "Tick $alterTick, danach $((Stand 'spielstand.json').Tick)"
  Pruefe '  und lässt alle neuen Dateien unberührt' (Gleich $summen (Neue)) "$($summen.Count) Dateien"
  $null = Spiele $Neu
  $danach = Stand $meine
  Pruefe '  die neue Version macht genau dort weiter' ($danach.Tick -gt $stand.Tick -and $ebenen -gt 0 -and (Ebenen $danach) -eq $ebenen) "Tick $($stand.Tick), danach $($danach.Tick), $ebenen Ebenen"

  # 3. Es gibt nur den neuen Stand: Die alte Version sieht einen leeren Ordner
  Remove-Item (Join-Path $ordner 'spielstand.*'); $summen = Neue
  $null = Spiele $exe
  Pruefe "$name findet ohne eigenen Stand keinen und rührt den neuen nicht an" (Gleich $summen (Neue))

  # 4. Jemand benennt den neuen Stand von Hand um: Die alte Version lehnt ihn ab, statt ihn zu kürzen
  $falsch = Join-Path $ordner 'spielstand.json'; Copy-Item (Join-Path $ordner $meine) $falsch; $hash = (Get-FileHash $falsch).Hash
  $null = Spiele $exe
  Pruefe "$name lehnt einen umbenannten neuen Stand ab, ohne ihn zu ändern" ((Get-FileHash $falsch).Hash -eq $hash -and (Gleich $summen (Neue)))
}
Remove-Item $wurzel -Recurse -Force -ErrorAction SilentlyContinue
Write-Host $(if ($script:schlecht) { "$($script:schlecht) Prüfungen fehlgeschlagen." } else { 'Alle Prüfungen bestanden.' })
exit $script:schlecht
