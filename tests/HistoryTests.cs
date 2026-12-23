namespace Fabrik.Sim;

/// <summary>Verläufe für die Übersicht: richtig zusammengefasst, klein gespeichert, ohne Einfluss aufs Spiel.</summary>
static class HistoryTests
{
    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        var w = new World(MapGenerator.Generate(1, Biomes.Meadow)) { Money = 1_000_000 };
        var s = w.City.Layout.Sockets[0];
        int px = w.City.X + s.X, py = w.City.Y + s.Y;
        var (x, y) = s.Dir switch { Dir.East => (px + 1, py - 1), Dir.West => (px - 3, py - 1), Dir.South => (px - 1, py + 1), _ => (px - 1, py - 3) };
        w.TryPlace(EntityKind.Plant, x, y, s.Dir.Opposite());
        void Go(int seconds) { for (int i = 0; i < seconds * 20; i++) { w.Plants[0].Coal = Plant.CoalCapacity; w.Step(); } }

        long burned = w.CoalBurned, earned = w.Earned;
        Go(250);
        var h = w.History;
        Check("Jede Sekunde ein Punkt", h.Seconds == 250 && h.Read("strom.erzeugt", 0).Length == 250 && h.Read("strom.erzeugt", 1).Length == 25);
        Check("Letzter Punkt ist der jetzige Stand", h.Read("strom.staedte", 0)[^1] == w.SuppliedKw && w.SuppliedKw > 0 && h.Read("geld.stand", 0)[^1] == w.Money && h.Read("stadt1.bekommt", 0)[^1] == w.City.SuppliedKw);
        Check("Mengen gehen genau auf", h.Read("kohle.verbrannt", 0).Sum() == w.CoalBurned - burned && h.Read("kohle.verbrannt", 1).Sum() == w.CoalBurned - burned && h.Read("geld.verdient", 1).Sum() == w.Earned - earned && w.Earned > 0);
        var fine = h.Read("strom.erzeugt", 0); var rough = h.Read("strom.erzeugt", 1);
        Check("Stände werden gemittelt", Enumerable.Range(0, 25).All(i => rough[i] == fine.Skip(i * 10).Take(10).Sum() / 10));
        Go(3600 * 2);
        Check("Ältere Punkte fallen heraus, gröbere bleiben", h.Read("strom.erzeugt", 0).Length == 660 && h.Read("strom.erzeugt", 1).Length == 360 && h.Read("strom.erzeugt", 2).Length == 124 && h.Read("strom.erzeugt", 3).Length == 12
            && Math.Abs(h.Read("kohle.verbrannt", 2).Sum() - w.CoalBurned) <= w.CoalBurned / 50);
        var spans = h.Spans(0);
        Check("Vom Start bis jetzt ohne Lücke", spans[0].From == 0 && spans[^1].To == h.Seconds && spans.Zip(spans.Skip(1)).All(p => p.First.To == p.Second.From)
            && spans.Sum(p => h.Value("kohle.verbrannt", p)) == w.CoalBurned && spans.Sum(p => h.Value("geld.verdient", p)) == w.Earned);
        Check("Letzte Stunde fein, letzte Minute je Sekunde", h.Spans(h.Seconds - 3600).Count == 360 && h.Spans(h.Seconds - 60).Count == 60);
        Check("Einnahmen und Ausgaben ergeben den Kontostand", 120 + w.Earned - w.SpentOnBuildings - w.SpentOnUpgrades - w.SpentOnHelpers == w.Money);
        string json = SaveGame.Write(w), bare = SaveGame.Write(w, land: false);
        var again = SaveGame.Read(json);
        bool same = h.All.All(q => Enumerable.Range(0, History.Levels.Length).All(l => h.Read(q.Type.Id, l).SequenceEqual(again.History.Read(q.Type.Id, l))));
        Check("Verläufe überstehen Speichern", same && SaveGame.Write(again) == json, $"{json.Length / 1024} KB, davon Verläufe {w.ToData(true).History!.Values.Length / 1024} KB");
        Check("Der Prüfwert kennt sie nicht", !bare.Contains("strom.erzeugt"));
        for (int i = 0; i < 20 * 30; i++) { w.Plants[0].Coal = again.Plants[0].Coal = Plant.CoalCapacity; w.Step(); again.Step(); }
        Check("Nach dem Laden geht es gleich weiter", h.Read("geld.verdient", 0).SequenceEqual(again.History.Read("geld.verdient", 0)));

        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        node.Remove("History");
        var old = SaveGame.Read(node.ToJsonString());
        Check("Alter Spielstand fängt mit leeren Kurven an", old.History.Read("strom.erzeugt", 0).Length == 0);
        for (int i = 0; i < 20 * 15; i++) old.Step();
        Check("Und zeichnet ab dann auf", old.History.Read("strom.erzeugt", 0).Length == 15 && old.History.Read("geld.verdient", 0).Max() < 1000);
        node["History"] = System.Text.Json.Nodes.JsonNode.Parse(json)!["History"]!.DeepClone();
        node["History"]!["Ids"]![Array.IndexOf(h.All.Select(q => q.Type.Id).ToArray(), "strom.staedte")] = "gibt.es.nicht.mehr";
        old = SaveGame.Read(node.ToJsonString());
        Check("Fehlende und unbekannte Kurven stören nicht", old.History.Read("strom.staedte", 1).All(v => v == 0) && old.History.Read("geld.stand", 1).SequenceEqual(SaveGame.Read(json).History.Read("geld.stand", 1)));
        var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 20; i++) w.ToData(true); sw.Stop();
        Check("Speichern bleibt schnell", sw.ElapsedMilliseconds / 20 < 40, $"{sw.ElapsedMilliseconds / 20} ms");
    }
}
