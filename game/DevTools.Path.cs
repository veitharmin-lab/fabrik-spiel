using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Der Weg eines neuen Spielers durch die Region, Station für Station: was er sieht, was neu dazukommt und ob alles Gesperrte einen Grund nennt.
// Aufruf: --karte=3,wiese --playtest=weg,ORDNER. Je Station ein Bild und eine Textdatei mit allem, was zu lesen ist.
public partial class DevTools
{
    async Task PlaytestPath(string? to)
    {
        GetWindow().MousePassthrough = true;
        Sim.Wet = false; // hier geht es nicht ums Wasser, die Kraftwerke stehen ohne Pumpen da
        GetWindow().Size = new Vector2I(1600, 900); await Frames(3);
        Main.View.TimeOfDay = 0.3f;
        async Task Picture(string name)
        {
            if (to == null) { await Frames(3); return; }
            await Snap($"{to}/{name}.png");
            File.WriteAllLines($"{to}/{name}.txt", ReadAll());
        }
        void Run(int ticks) { for (int i = 0; i < ticks; i++) { Refuel(Sim); Sim.Step(); } }
        // Die Stadt ist so weit gebaut und hat Kraftwerke an ihren Anschlüssen: Kraftwerk 1, bis es das zweite gibt
        void Feed(int city, int percent)
        {
            var c = Sim.Cities[city]; long money = Sim.Money; Sim.Money = 1_000_000_000;
            c.SetSteps(c.MaxSteps * percent / 100);
            var kind = Sim.StateOf(EntityKind.Plant2) == BuildState.Free ? EntityKind.Plant2 : EntityKind.Plant; int size = World.SizeOf(kind);
            if (kind == EntityKind.Plant2) foreach (var old in Sim.Plants.Where(p => p.Kind == EntityKind.Plant).ToArray()) Sim.Remove(old.X, old.Y);
            foreach (var s in c.Layout.Sockets)
            {
                int x = c.X + s.X, y = c.Y + s.Y;
                var (px, py) = s.Dir switch { Dir.East => (x + 1, y - 1), Dir.West => (x - size, y - 1), Dir.South => (x - 1, y + 1), _ => (x - 1, y - size) };
                Sim.TryPlace(kind, px, py, s.Dir.Opposite());
            }
            Sim.Money = money;
            Run(60);
        }
        async Task Shops(string name)
        {
            // Der Baukatalog, je Gruppe
            await Press(Key.B); await Frames(4);
            int cards = 0, locked = 0;
            foreach (var g in Catalog.Groups)
            {
                if (GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text == g) is not { } tab) continue;
                await Click(tab.GetGlobalRect().GetCenter()); await Frames(3); Move(new Vector2(1500, 860));
                foreach (var i in Catalog.Items) if (CardOf(i.Name) is { } card) { cards++; if (card.Disabled) { locked++; Check($"{name}: „{i.Name}“ ist gesperrt und nennt einen Grund", Reason(card) != ""); } }
                await Picture($"{name}-bauen-{g}");
            }
            GD.Print($"       {name}: {cards} Gebäude im Katalog, davon {locked} gesperrt");
            await Press(Key.Escape); await Frames(2);
        }
        async Task Windows(string name)
        {
            foreach (var (key, what) in new[] { (Key.U, "upgrades"), (Key.V, "vertraege"), (Key.T, "forschung") })
            {
                await Press(key); await Frames(4);
                if (Main.Hud.WindowOpen || what == "upgrades" && FindLabel("Upgrades") != null) await Picture($"{name}-{what}");
                await Press(Key.Escape); await Frames(2);
                if (FindLabel("Einstellungen") != null) { await Press(Key.Escape); await Frames(2); }
            }
        }
        static string Reason(Button card) => string.Join(" ", card.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree() && l.GetParent() is VBoxContainer).Select(l => l.Text));

        await Picture("1-start"); await Shops("1-start");
        Main.Take(EntityKind.Miner); Move(Screen((int)Sim.Player.X + 2, (int)Sim.Player.Y + 1)); await Frames(4);
        Check("Neben der Kohle passt die Mine nicht, und es steht da, warum", !Sim.Fits(EntityKind.Miner, Main.Spot.X, Main.Spot.Y) && FindLabel("hier gibt es nichts zu fördern") != null);
        var spot = Main.Spot; Sim.PutOre(ItemType.IronOre, spot.X, spot.Y, 2); await Frames(4);
        Check("Auf Eisenerz geht sie noch nicht, mit dem Grund", FindLabel("Eisenerz, noch nicht zu gebrauchen") != null);
        Main.Select(Tool.None);
        Sim.Money = 1000;
        Feed(0, 25); Run(200); await Picture("2-licht"); await Shops("2-licht"); await Windows("2-licht");
        Sim.Credit(20_000); Sim.CoalMined = MillRules.CoalToUnlock;
        Feed(0, 70); await Picture("3-angebot"); await Windows("3-angebot"); await Shops("3-angebot");
        Feed(1, 20); await Picture("4-stadt2"); await Windows("4-stadt2"); await Shops("4-stadt2");
        Sim.Do(CommandType.SignContract, 1); Run(20 * World.TicksPerSecond);
        await Press(Key.V); await Frames(4); await Picture("4b-vertrag");
        Check("Mit dem ersten Vertrag kommt der Reiter Ansehen", TryButton("Ansehen") != null && TryButton("Konkurrenten") == null);
        await Click(TryButton("Ansehen")!.GetGlobalRect().GetCenter()); await Frames(4); await Picture("4c-ansehen"); await Press(Key.Escape); await Frames(2);
        int Shown() => Catalog.Items.Count(i => Sim.StateOf(i.Kind) != BuildState.Hidden);
        int two = Shown();
        Feed(2, 20); await Picture("5-stadt3"); await Windows("5-stadt3"); await Shops("5-stadt3");
        Check("Mit der dritten Stadt kommt kein neues Gebäude dazu, erst mit der Forschung", Shown() == two);
        long had = Sim.Money; PlaceLabs(Sim, 1); Sim.Money = had;
        Sim.Learn(Tech.Blasting); Sim.Learn(Tech.SmokeFilters); Sim.Points = 700; Run(5); await Windows("6-richtungen"); await Shops("6-richtungen");
        foreach (var t in new[] { Tech.Wind, Tech.Solar, Tech.Oil }) Sim.Learn(t);
        Run(5); await Windows("7-energien"); await Shops("7-energien");
        foreach (var t in ResearchTree.All) if (t.Ready) Sim.Learn(t.Tech);
        for (int i = 0; i < Sim.Cities.Count; i++) Feed(i, i * 2 < Sim.Cities.Count ? 100 : 30);
        await Picture("8-halb"); await Windows("8-halb"); await Shops("8-halb");
        for (int i = 0; i < Sim.Cities.Count; i++) Feed(i, 100);
        await Picture("9-fertig"); await Windows("9-fertig"); await Shops("9-fertig");
        await Press(Key.V); await Frames(4); await Click(TryButton("Ansehen")!.GetGlobalRect().GetCenter()); await Frames(4);
        bool gray = TryButton("Groß") is { Disabled: true }; // sonst steht der Preis dabei
        Check($"Graue Knöpfe der Kampagne sagen, warum (gerade {(gray ? "grau" : "frei")})", gray == (FindLabelWith("Eine größere hebt es") != null || FindLabel("Hier brauchst du gerade keine.") != null));
        await Press(Key.Escape); await Frames(2);
        Main.Take(EntityKind.Miner); Move(Screen((int)Sim.Player.X + 2, (int)Sim.Player.Y - 3)); await Frames(4);
        spot = Main.Spot; Sim.PutOre(ItemType.Oil, spot.X, spot.Y, 2); await Frames(4);
        Check("Auf dem Ölfeld verweist sie auf die Tiefpumpe", FindLabel("Rohöl holt nur die Tiefpumpe") != null);
        // Das Umspannwerk ist erst geplant, ein zweites geht trotzdem nicht
        Sim.Money = 1_000_000; int size = World.SizeOf(EntityKind.GridStation);
        var (sx, sy) = Enumerable.Range(0, 30 * 16).Select(i => ((int)Sim.Player.X - 15 + i % 30, (int)Sim.Player.Y - 8 + i / 30)).First(c => Sim.FitsPlan(EntityKind.GridStation, c.Item1, c.Item2) && !Sim.Player.CanReach(c.Item1, c.Item2, size));
        Sim.Do(CommandType.Plan, sx, sy, EntityKind.GridStation, Dir.East);
        Main.Take(EntityKind.GridStation); Move(Screen((int)Sim.Player.X + 2, (int)Sim.Player.Y - 3)); await Frames(4);
        Check("Ein zweites Umspannwerk geht nicht, und es steht da, warum", Sim.Station == null && Sim.Orders.Count > 0 && FindLabel("es gibt schon eins") != null);
        Main.Select(Tool.None);
    }

    /// <summary>Alles, was gerade zu lesen ist, in der Reihenfolge der Oberfläche. Gesperrte Knöpfe sind markiert.</summary>
    IEnumerable<string> ReadAll()
    {
        foreach (var n in GetTree().Root.FindChildren("*", "", true, false))
            if (n is Control c && c.IsVisibleInTree() && c.Modulate.A > 0.1f)
            {
                string text = n switch { Label l => l.Text, Button b => b.Text == "" ? "" : $"[{b.Text.Trim()}]{(b.Disabled ? " (aus)" : "")}", _ => "" };
                if (text != "") yield return text.Replace("\n", " / ");
            }
    }
}
