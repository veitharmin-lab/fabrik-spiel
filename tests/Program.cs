using System.Diagnostics;
using Fabrik.Sim;

// Aufruf: ohne Argument alles, sonst "logic", "perf", "balance", "region", "research", "wind", "sonne", "oel", "oelland", "abschluss", "regionen", "bahnhof", "naehte", "konkurrenz", "texte", "staende", "ablauf", "ebenenfunde", "spielstand", "anzeige", "kette", "strecken", "ausbau", "abriss" oder "ebenen" [Karten].
// Testlabor: "labor", eine neue Messung des Vertragsvergleichs schreibt "labor messen DATEI", Prüfwerte zum Vergleich zweier Fassungen oder Systeme "labor pruefwerte DATEI" (LabTests.cs), die eigenen Vorlagen baut "labor vorlagen ORDNER" (LabScenes.cs)
// Ganzes Spiel von der ersten Kohle bis zum Planeten: "durchspiel" SEED SCHWIERIGKEIT KLIMA (FullGameTests.cs), je Ebene "ebenenwerke" und "ebenendurch" [Karten] (LayerTests.cs)
// Umfangreich, vor jeder Version: "ganzes" [Runden] [Teil] (WholeGameTests.cs), "vertraege" [Karten] (CoalTests.cs), "vertragswert" [Ordner mit den Ständen A bis D] (DealTwinTests.cs), "flaute" [Netze] (LullTests.cs), "zufall" [Karten], "robust", "gross", "warten", "netz", "netzwind", "netzsonne", "netzoel" und "netzexport" [Netze] (siehe ThoroughTests.cs, Waiting.cs, GridTests.cs)
string part = args.Length > 0 ? args[0] : "all";
string[] modes = [
    "durchspiel", "ebenenwerke", "ebenendurch",
    "netz", "netzwind", "netzexport", "netzsonne", "einstiegwerke", "einstieg",
    "ebenenspiel", "bahnhofspiel", "ebenenmessen", "ebenenexport", "ebenenbild", "konkurrenz",
    "konkurrenzstand", "konkurrenzspiel", "ebenenforschung", "wind", "oelland", "oel",
    "netzoel", "sonne", "abschluss", "regionen", "bahnhof", "ebenen",
    "windmix", "ganzes", "zufall", "robust", "gross", "park",
    "warten", "perf", "balance", "region", "research", "regionoel",
    "logic", "all", "texte", "baender", "naehte", "wildebenen",
    "abend", "bandwerk", "vergleich", "szene", "staende", "ablauf", "ebenenfunde", "drehen", "spielstand", "anzeige", "kette",
    "vertraege", "kohleband", "vertragswert", "flaute", "strecken", "labor", "wasser", "aufbereitung", "ausbau", "stadt", "stadtlagen", "sicht", "abriss",
];
if (!modes.Contains(part))
{
    Console.Error.WriteLine($"Unbekannter Testmodus '{part}'. Gültig sind {string.Join(", ", modes)}.");
    return 2;
}
Console.Error.WriteLine($"Testmodus: {part}");
int failed = 0;
void Check(string name, bool ok, string info = "")
{
    Console.WriteLine($"{(ok ? "OK    " : "FEHLER")} {name} {info}");
    if (!ok) failed++;
}
void Run(World w, int ticks) { for (int i = 0; i < ticks; i++) w.Step(); }
long OnBelts(World w, ItemType t) { long n = 0; foreach (var b in w.Belts) foreach (var i in b.Items) if (i.Type == t) n++; return n; }

(int x, int y) FullCoal(World w)
{
    int hy = w.StartY;
    for (int x = w.StartX - 3; x > 0; x--)
        if (w.HasCoal(x, hy) && w.HasCoal(x + 1, hy) && w.HasCoal(x, hy + 1) && w.HasCoal(x + 1, hy + 1)) return (x, hy);
    throw new Exception("keine Kohle");
}

// Kraftwerk, das endlos schluckt, als Ziel für Bänder
Plant Sink(World w, int x, int y) { w.TryPlace(EntityKind.Plant, x, y, Dir.East); return w.Plants[^1]; }

if (part == "szene") { int from = args.Length > 2 ? int.Parse(args[2]) : 1; Scene.Run(args[1], from, args.Length > 3 ? int.Parse(args[3]) : from, args.Length > 4 ? args[4] : "wiese"); return 0; } // Spielstände für Bilder und Filme
if (part is "netz" or "netzwind" or "netzexport" or "netzsonne")
{
    if (part == "netz") GridTests.Dense(Check);
    GridTests.Run(args.Length > 1 ? int.Parse(args[1]) : 2000, Check, args.Length > 2 ? args[2] : null, part == "netzwind", part == "netzexport", part == "netzsonne");
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "wasser")
{
    WaterTests.Run(Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "flaute")
{
    LullTests.Run(Check, args.Length > 1 ? int.Parse(args[1]) : 60);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "labor")
{
    if (args.Length > 2 && args[1] == "messen") { LabTests.Write(args[2]); return 0; }
    if (args.Length > 2 && args[1] == "vorlagen") { LabScenes.Write(args[2]); return 0; }
    if (args.Length > 2 && args[1] == "pruefwerte") { LabTests.Marks(args[2]); return 0; }
    LabTests.Run(Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "stadtlagen") { CityScenes.Write(args[1]); return 0; }
if (part == "stadt") { CityPerkTests.Run(Check); Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen."); return failed == 0 ? 0 : 1; }
if (part == "abriss")
{
    ClearingTests.Run(Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "einstiegwerke") { StartTests.Compare(args); return 0; }
if (part == "einstieg") { StartTests.Run(args); return 0; }
if (part == "ebenenspiel") { RealmTests.Play(args.Length > 1 ? int.Parse(args[1]) : 1, args.Length > 2, args.Length > 3 ? int.Parse(args[3]) : 3); return 0; }
if (part == "bahnhofspiel") { FreightTests.Compare(args.Length > 1 ? int.Parse(args[1]) : 3, args.Length > 2 ? int.Parse(args[2]) : 60); return 0; }
if (part == "ebenenmessen") { RealmTests.Measure(args.Length > 1 ? int.Parse(args[1]) : 4); return 0; }
if (part == "ebenenexport") { RealmTests.Export(args[1], args.Length > 2 ? int.Parse(args[2]) : 1); return 0; }
if (part == "ebenenbild") { RealmTests.Sketch(args.Length > 1 ? int.Parse(args[1]) : 1); return 0; }
if (part == "konkurrenz")
{
    MarketTests.Run(Check, args.Length > 1 ? int.Parse(args[1]) : 6);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "konkurrenzstand") { RivalTests.RegionStands(args[1]); return 0; }
if (part == "konkurrenzspiel") { RivalTests.Play(int.Parse(args[1]), args.Length > 2 ? args[2] : "preis", args.Length > 3 ? Enum.Parse<Difficulty>(args[3]) : Difficulty.Normal, args.Contains("log"), args.Length > 5 ? int.Parse(args[5]) : args.Contains("log") ? 1 : 3); return 0; }
if (part == "ebenenforschung")
{
    RealmResearchTests.Run(Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part is "staende" or "ablauf")
{
    if (part == "staende" && args.Contains("schreiben")) { StandTests.Rewrite(); return 0; }
    if (part == "staende") StandTests.Run(Check); else SetupTests.Run(Check, modes);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "texte") { TextTests.Run(Check); Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen."); return failed == 0 ? 0 : 1; }
if (part == "drehen") { TurnTests.Run(Check); Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen."); return failed == 0 ? 0 : 1; }
if (part == "spielstand") { SaveFormatTests.Run(Check); Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen."); return failed == 0 ? 0 : 1; }
if (part == "kette" && args.Length > 1 && args[1] == "dampf") { FirstTownTests.Steam(args.Length > 2 ? int.Parse(args[2]) : 10); return 0; }
if (part == "kette" && args.Length > 1 && args[1] == "vergleich") { FirstTownScenes.Compare(args.Length > 2 ? int.Parse(args[2]) : 20); return 0; }
if (part == "kette" && args.Length > 2 && args[1] == "vorlagen") { FirstTownScenes.Write(args[2]); return 0; } // „Einstieg A bis D“ im Testlabor
if (part == "kette" && args.Length > 1 && args[1] == "messen") { FirstTownTests.Measure(args.Length > 2 ? int.Parse(args[2]) : 60, args.Length > 3 ? args[3].Split(',').Select(int.Parse).ToArray() : [1, 2, 3, 4, 5, 6]); return 0; } // der echte Anfang mit einer und zwei Minen, nur gedruckt
if (part == "kette" && args.Length > 1) { ChainTests.WriteScenes(args[1], args.Length > 2 ? int.Parse(args[2]) : 3); return 0; } // Spielstände zum Ansehen in diesen Ordner
if (part == "kette") { ChainTests.Run(Check); FirstTownTests.Run(Check); Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen."); return failed == 0 ? 0 : 1; }
if (part == "anzeige") { DisplayTests.Run(Check, args.Length > 1 ? args[1] : null); Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen."); return failed == 0 ? 0 : 1; }
if (part == "aufbereitung") { PurifierTests.Run(Check); PipePlanTests.Run(Check); Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen."); return failed == 0 ? 0 : 1; }
if (part == "sicht") { if (args is [_, "vorlagen"]) { SightTests.WriteTemplates(); return 0; } SightTests.Run(Check); Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen."); return failed == 0 ? 0 : 1; }
if (part == "ausbau") { UpgradeTests.Run(Check); Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen."); return failed == 0 ? 0 : 1; }
if (part == "strecken") { RouteTests.Run(Check); Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen."); return failed == 0 ? 0 : 1; }
if (part == "baender")
{
    JunctionTests.Run(Check, args.Length > 1 ? int.Parse(args[1]) : 60);
    TurnTests.Run(Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "vertraege")
{
    CoalTests.Run(Check, args.Length > 1 ? int.Parse(args[1]) : 40);
    CoalEaterTests.Run(Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "kohleband")
{
    CoalEaterTests.Run(Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "vertragswert")
{
    DealTwinTests.Run(Check, args.Length > 1 ? args[1] : null);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "wind")
{
    WindTests.Run(Check, args.Length > 1 ? int.Parse(args[1]) : 12);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "oelland") { OilTests.Abroad(Check); Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen."); return failed == 0 ? 0 : 1; }
if (part is "oel" or "netzoel")
{
    int many = args.Length > 1 ? int.Parse(args[1]) : part == "oel" ? 40 : 400;
    if (part == "oel") OilTests.Run(Check, many); else OilTests.Nets(Check, many);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "sonne")
{
    SunTests.Run(Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part is "abschluss" or "regionen" or "bahnhof" or "naehte")
{
    if (part == "abschluss") ExportTests.Run(Check); else if (part == "naehte") RegionTests.Seams(Check); else if (part == "bahnhof") FreightTests.Run(Check); else RegionTests.Run(Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "ebenen")
{
    RealmLogicTests.Run(Check, args.Length > 1 ? int.Parse(args[1]) : 300, args.Length > 2 ? args[2] : null);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "ebenenfunde") { RealmFixTests.Run(Check); Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen."); return failed == 0 ? 0 : 1; }
if (part == "vergleich") { foreach (string f in args.Skip(1)) EveningTests.Compare(f); return 0; }
if (part is "abend" or "bandwerk")
{
    int maps = args.Length > 1 ? int.Parse(args[1]) : 12;
    if (part == "abend") EveningTests.Run(maps, Check); else EveningTests.Belts(maps, Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part is "ebenenwerke" or "ebenendurch")
{
    int maps = args.Length > 1 ? int.Parse(args[1]) : part == "ebenenwerke" ? 3 : 9;
    if (part == "ebenenwerke") LayerTests.Stands(maps, Check); else LayerTests.Through(maps, Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "durchspiel")
{
    FullGameTests.Run(args, Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "wildebenen")
{
    WildRealmTests.Run(args.Length > 1 ? int.Parse(args[1]) : 48, args.Length > 2 ? int.Parse(args[2]) : 1, args.Length > 3 ? args[3] : null, Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "windmix")
{
    WindMixTests.Run(Check, args.Length > 1 ? int.Parse(args[1]) : 40);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part == "ganzes")
{
    WholeGameTests.Run(Check, args.Length > 1 ? int.Parse(args[1]) : 0, args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part is "zufall" or "robust" or "gross" or "park" or "warten")
{
    if (part == "warten") Waiting.Run(); else ThoroughTests.Run(part, args.Length > 1 ? int.Parse(args[1]) : 24, Check);
    Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
    return failed == 0 ? 0 : 1;
}
if (part is not ("perf" or "balance" or "region" or "research"))
{   // Mine -> Band -> Kraftwerk
    var w = new World(64, 40, 1) { Money = 1000 };
    var (mx, my) = FullCoal(w);
    Check("Mine platzieren", w.TryPlace(EntityKind.Miner, mx, my, Dir.East));
    w.Miners[0].OwnPower = true; // hier geht es nur um den Weg der Kohle
    w.TryPlace(EntityKind.Belt, mx + 2, my + 1, Dir.South); w.TryPlace(EntityKind.Belt, mx + 2, my + 2, Dir.South);
    w.TryPlace(EntityKind.Belt, mx + 2, my + 3, Dir.East);
    var p = Sink(w, mx + 3, my + 2);
    long got = 0;
    for (int i = 0; i < 20 * 120; i++) { w.Step(); got += p.Coal; p.Coal = 0; }
    got += w.CoalBurned;
    Check("Mine liefert ca. 0,5 Kohle/s", got is >= 50 and <= 60, $"{got}");
    Check("Keine Kohle verloren", w.CoalMined == got + OnBelts(w, ItemType.Coal) + w.Miners[0].Output);
    for (int i = 0; i < 20 * 300; i++) w.Step();
    Check("Volles Kraftwerk staut das Band und hält die Mine an", p.Coal == Plant.CoalCapacity && !w.Miners[0].Working);
}
if (part is not ("perf" or "balance" or "region" or "research"))
{   // Stau und Ring
    var w = new World(64, 40, 1) { Money = 1000 };
    var (mx, my) = FullCoal(w);
    w.TryPlace(EntityKind.Miner, mx, my, Dir.East); w.Miners[0].OwnPower = true;
    int a = mx + 2, b = my + 1;
    w.TryPlace(EntityKind.Belt, a, b, Dir.East); w.TryPlace(EntityKind.Belt, a + 1, b, Dir.South);
    w.TryPlace(EntityKind.Belt, a + 1, b + 1, Dir.West); w.TryPlace(EntityKind.Belt, a, b + 1, Dir.North);
    bool spacing = true, moved = true;
    for (int i = 0; i < 20 * 200; i++)
    {
        w.Step();
        foreach (var belt in w.Belts)
        {
            var it = belt.Items;
            for (int k = 0; k < it.Length; k++)
            {
                if (it[k].Moved > w.BeltSpeed) moved = false;
                if (k > 0 && it[k - 1].Pos - it[k].Pos < Belt.Spacing) spacing = false;
            }
        }
    }
    Check("Ring verliert nichts", w.CoalMined == OnBelts(w, ItemType.Coal) + w.Miners[0].Output, $"auf Ring={OnBelts(w, ItemType.Coal)}");
    Check("Abstand bleibt gewahrt", spacing);
    Check("Kein Item bewegt sich doppelt", moved);
}
if (part is not ("perf" or "balance" or "region" or "research"))
{   // Bauen, Abreißen, Upgrades
    var w = new World(64, 40, 1);
    var (mx, my) = FullCoal(w);
    long before = w.Money;
    Check("Mine ohne Kohle verboten", !w.TryPlace(EntityKind.Miner, w.StartX, w.StartY - 3, Dir.East));
    Check("Stadt nicht abreißbar", !w.Remove(w.City.X, w.City.Y));
    w.TryPlace(EntityKind.Miner, mx, my, Dir.East);
    Check("Doppelt belegen verboten", !w.TryPlace(EntityKind.Plant, mx + 1, my + 1, Dir.East) && !w.TryPlace(EntityKind.Cable, mx, my, Dir.East));
    Check("Abriss erstattet voll", w.Remove(mx + 1, my + 1) && w.Money == before);
    Check("Upgrade zu teuer", !w.TryBuy(Upgrade.Plant1));
    w.Money = w.CostOf(Upgrade.Plant1) + w.CostOf(EntityKind.Plant);
    Check("Upgrade wirkt", w.TryBuy(Upgrade.Plant1) && w.PlantMaxKw == 14_000 && w.MaxKwOf(EntityKind.Plant2) == 30_000 && w.StageOf(EntityKind.Plant) == 2 && w.Money == w.CostOf(EntityKind.Plant));
}
if (part == "balance") Balance.Run(args.Length > 1);
if (part == "region") RegionBalance.Run();
if (part == "regionoel") RegionBalance.RunOil(args.Length > 1 ? [.. args[1].Split(',').Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture))] : [1, 1.5]);
if (part is not ("logic" or "balance" or "region" or "regionoel" or "research"))
{   // Leistung: große Fabrik
    var w = new World(400, 200, 1) { Money = 200_000 };
    for (int y = 0; y < w.Height; y++) for (int x = 0; x < w.Width; x++)
    {
        if (w.At(x, y) != null) continue;
        var d = y % 2 == 0 ? (x == w.Width - 1 ? Dir.South : Dir.East) : (x == 0 ? Dir.South : Dir.West);
        w.TryPlace(EntityKind.Belt, x, y, d);
    }
    foreach (var b in w.Belts) for (int p = 128; p >= 0; p -= 128) b.TryInsert(w, ItemType.Coal, b.Dir.Opposite(), p, 0);
    Run(w, 100);
    var sw = Stopwatch.StartNew(); Run(w, 500); sw.Stop();
    double ms = sw.Elapsed.TotalMilliseconds / 500;
    Check("Große Fabrik schnell genug (Budget 50 ms je Tick)", ms < 10, $"{w.Belts.Count} Bänder, {OnBelts(w, ItemType.Coal)} Items, {ms:F2} ms je Tick");
}
if (part is not ("perf" or "balance" or "region" or "research")) TestParts.Run(Check, c => CrewTests.Run((a, b, i) => c(a, b, i)), c => PowerTests.Run((a, b, i) => c(a, b, i)), c => PoleTests.Run((a, b, i) => c(a, b, i)), c => MillTests.Run((a, b, i) => c(a, b, i)), c => ReplayTests.Run((a, b, i) => c(a, b, i)), c => CityTests.Run((a, b, i) => c(a, b, i)), c => CityPerkTests.Run((a, b, i) => c(a, b, i)), c => HistoryTests.Run((a, b, i) => c(a, b, i)), c => ContractTests.Run((a, b, i) => c(a, b, i)), c => SurplusTests.Run((a, b, i) => c(a, b, i)), UpgradeTests.Run); if (part is "all" or "logic") { BlueprintTests.Run(Check); TurnTests.Run(Check); GridTests.Dense(Check); } // messen auch Zeiten, deshalb allein
if (part is "all" or "logic") ClearingTests.Run(Check);
if (part is "all" or "logic") SetupTests.Run(Check, modes);
if (part == "all") { StandTests.Run(Check); TextTests.Run(Check); CoalTests.Run(Check, 40); CoalEaterTests.Run(Check); LullTests.Run(Check, 20); RealmResearchTests.Run(Check); WindTests.Run(Check); ExportTests.Run(Check); RegionTests.Run(Check); FreightTests.Run(Check); MarketTests.Run(Check); RealmLogicTests.Run(Check, 60); }
if (part is "all" or "logic") RealmFixTests.Run(Check);
if (part is "all" or "logic") SaveFormatTests.Run(Check);
if (part is "all" or "logic") SightTests.Run(Check);
if (part is "all" or "logic") WaterTests.Run(Check);
if (part is "all" or "logic") DisplayTests.Run(Check);
if (part is "all" or "research") TestParts.Run(Check, c => ResearchTests.Run((a, b, i) => c(a, b, i)), c => LabMixTests.Run((a, b, i) => c(a, b, i)));
Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
return failed == 0 ? 0 : 1;
