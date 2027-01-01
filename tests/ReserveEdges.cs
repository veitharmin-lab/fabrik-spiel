using Fabrik.Sim;
using static ReserveTests;
using static WindTests;
using Yard = LullTests.Site;

/// <summary>
/// Besondere Netze für die Reserve aus ReserveTests: Was Kohle, Öl und Sonne dem Vertrag versprechen, muss auch wirklich bei ihm ankommen, sonst heben die
/// Speicher zu wenig für ihn auf. Läuft mit tests flaute.
/// </summary>
static class ReserveEdges
{
    internal static readonly Action<Checker>[] Parts = [Stuck, Shared, OnePlant, Beside, NewColumn, LonePumps, LabsTold];

    /// <summary>Ehrlich gespielt: Die Stadt macht ein Angebot, das passt, und wächst danach weiter. Gezählt wird ab dem Unterschreiben.</summary>
    /// <param name="build">baut einen Tag nach dem Unterschreiben noch etwas dazu</param>
    static (int Signed, int Late, long Fines, string Where) Honest(int count, int days, Func<int, World> make, Action<World>? build = null)
    {
        var got = new (bool Signed, int Late, long Fines)[count];
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n =>
        {
            var w = Full(make(n)); var c = w.City; c.Offered = true; int late = 0;
            for (int i = 0; i < World.DayTicks && c.Contract == null; i++) { w.Step(); if (i > 400 && c.Offer is { Fits: true }) w.TrySign(0); }
            if (c.Contract == null) return;
            if (build != null) { for (int i = 0; i < World.DayTicks; i++) w.Step(); build(w); }
            for (int i = 0; i < days * World.DayTicks; i++) { w.Step(); if (c.Contract!.SuppliedKw < c.Contract.Kw) late++; }
            got[n] = (true, late, w.Fines);
        });
        return (got.Count(g => g.Signed), got.Sum(g => g.Late), got.Sum(g => g.Fines), $"{got.Count(g => g.Signed)} von {count} unterschrieben, " + string.Concat(got.Select((g, n) => g.Late > 0 ? $"Netz {n}: {g.Late} Ticks zu wenig, {g.Fines} $. " : "")));
    }

    /// <summary>Speichert und lädt zwölfmal mittendrin. So oft ging es danach anders weiter.</summary>
    static int Other(World w)
    {
        int odd = 0; for (int i = 0; i < 12; i++) { for (int k = 0; k < 733; k++) w.Step(); var twin = SaveGame.Read(SaveGame.Write(w)); for (int k = 0; k < 650; k++) { w.Step(); twin.Step(); } if (SaveGame.Write(w) != SaveGame.Write(twin)) odd++; }
        return odd;
    }

    /// <summary>Viel Kohle hinter einem vollen Kabel, Sonne und Batterien an einem anderen: Was im Kabel stecken bleibt, hilft auch der Stadt nicht, und sie zehrt nachts an den Batterien.</summary>
    static void Stuck(Checker Check)
    {
        var (late, fines, where) = All(2, 3, n =>
        {
            const int width = 250, height = 130; var type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 }; int tiles = 3 + n;
            var w = new World(width, height, 1, new MapData(width, height, 1, Biomes.Meadow) { Start = (4, height - 6) }, [City.Square(205, 60, new(2, type, 5_000, 100_000, 20, 360))]) { Money = 1_000_000_000_000, SecondStageSeen = true, CoalMined = 500 };
            Learn(w, Tech.SmokeFilters, Tech.Wind, Tech.Batteries, Tech.Solar); while (w.LevelOf(Upgrade.BeltSpeed) < 4) w.TryBuy(Upgrade.BeltSpeed);
            for (int k = 0; k < 2; k++) { int y = 76 + 12 * k; DealYards.Line(w, 10, y, Dir.East, 40); DealYards.Mines(w, 10, y, 8); DealYards.Plant(w, 50, y - 1); Wire(w, 54, y, 60, y); Wire(w, 60, y, 60, 64); }
            Wire(w, 60, 64, 204, 64); for (int i = 0; i < tiles; i++) DealYards.Solar(w, 62 + 9 * i, 3); Wire(w, 60, 7, 170, 7);
            Wire(w, 60, 1, 60, 62); Wire(w, 60, 62, 204, 62); Wire(w, 200, 62, 200, 64); for (int i = 0; i < 2; i++) Put<Battery>(w, EntityKind.Battery, 62 + 9 * tiles + 4 * i, 8);
            w.City.SetSteps(2); for (int i = 0; i < 3_000; i++) { w.Step(); w.City.SetSteps(2); } w = Sized(Full(w), 20); Promise(w, w.City, 25_000); return w;
        });
        Check("Kohle hinter einem vollen Kabel zählt auch für die Stadt nicht, also heben die Speicher mit Sonne trotzdem etwas auf", late < 100 && fines == 0, where);
    }

    /// <summary>Zwei Sonnennetze an denselben Masten, oben sechs Batterien, unten eine. Alle geben gleich viel ab, das obere trägt also fast die ganze Fabrik.</summary>
    static void Shared(Checker Check)
    {
        var (late, fines, where) = All(1, 2, _ =>
        {
            var w = DealYards.Land(DealYards.Town(150, 16, 100_000), DealYards.Town(150, 76, 100_000)); Wire(w, 56, 20, 149, 20); Wire(w, 56, 80, 149, 80);
            for (int i = 0; i < 12; i++) { DealYards.Solar(w, 2 + 9 * (i % 6), 3 + 9 * (i / 6)); DealYards.Solar(w, 2 + 9 * (i % 6), 83 + 9 * (i / 6)); }
            for (int r = 0; r < 2; r++) { Wire(w, 2, 7 + 9 * r, 56, 7 + 9 * r); Wire(w, 2, 87 + 9 * r, 56, 87 + 9 * r); } Wire(w, 56, 7, 56, 20); Wire(w, 56, 80, 56, 96);
            for (int i = 0; i < 6; i++) Put<Battery>(w, EntityKind.Battery, 62 + 4 * i, 17); Put<Battery>(w, EntityKind.Battery, 62, 81);
            for (int y = 21; y < 80; y += 6) Put<Pole>(w, EntityKind.Pole, 100, y); Put<Pole>(w, EntityKind.Pole, 100, 79); for (int i = 0; i < 3; i++) Put<Works>(w, EntityKind.ElectricFurnace, 102, 30 + 6 * i);
            w = Sized(w, 70); w.Step(); w = Full(w); Promise(w, w.Cities[0], 10_000); Promise(w, w.Cities[1], 5_000); return w;
        });
        Check("Teilen sich zwei Netze eine Fabrik, hebt das mit den vielen Speichern auch mehr für sie auf", late < 100 && fines == 0, where);
    }

    /// <summary>Ein Kraftwerk ohne Kohle mit zwei Kabeln: oben ein Netz mit Sonne, unten eines nur mit Wind. Durch das Kraftwerk fließt nichts hindurch.</summary>
    static void OnePlant(Checker Check)
    {
        var w = DealYards.Land(DealYards.Town(150, 16, 100_000), DealYards.Town(150, 56, 100_000)); Put<Plant>(w, EntityKind.Plant2, 40, 40);
        Wire(w, 44, 40, 60, 40); Wire(w, 60, 40, 60, 20); Wire(w, 60, 20, 149, 20); Wire(w, 44, 42, 62, 42); Wire(w, 62, 42, 62, 60); Wire(w, 62, 60, 149, 60);
        for (int i = 0; i < 6; i++) DealYards.Solar(w, 2 + 9 * i, 3); Wire(w, 2, 7, 60, 7); Wire(w, 60, 7, 60, 20);
        for (int i = 0; i < 2; i++) { Put<Battery>(w, EntityKind.Battery, 70 + 4 * i, 17); Put<Battery>(w, EntityKind.Battery, 70 + 4 * i, 61); }
        for (int i = 0; i < 9; i++) Put<Turbine>(w, EntityKind.Turbine, 4 + 14 * i, 100); Wire(w, 3, 99, 145, 99); Wire(w, 145, 99, 145, 60);
        w = Sized(w, 20); w.Step(); w = Full(w); foreach (var c in w.Cities) Promise(w, c, 8_000); int ticks = 0, half = 0, less = 0;
        for (int i = 0; i < World.DayTicks; i++) { w.Step(); if (i < 300) continue; ticks++; if (w.Batteries.All(b => b.Y < 50 || b.Keep == b.Capacity / 2)) half++; if (w.Batteries.All(b => b.Y > 50 || b.Keep < b.Capacity / 2)) less++; }
        Check("Zwei Netze, die nur dasselbe Kraftwerk berühren, heben jedes für sich auf: ohne Sonne immer die Hälfte", half == ticks && less > ticks / 2, $"{ticks} Ticks, im Windnetz {half} die Hälfte, im Sonnennetz {less} weniger");
    }

    /// <summary>
    /// Sonne und Batterien hängen an beiden Städten, Kohle kommt nur von der anderen Seite in die erste. Mittags braucht sie deshalb weniger Kohle, aber für die
    /// Batterien bleibt keine Sonne übrig, und in der Nacht danach fehlte dem Vertrag der zweiten der Strom.
    /// </summary>
    static void Beside(Checker Check)
    {
        var (late, fines, where) = All(4, 4, n =>
        {
            var w = DealYards.Land(DealYards.Town(150, 16, 100_000), DealYards.Town(150, 56, 100_000)); Wire(w, 56, 20, 149, 20); Wire(w, 56, 7, 56, 60); Wire(w, 56, 60, 149, 60);
            for (int i = 0; i < 3 + n % 2 + n / 2; i++) DealYards.Solar(w, 2 + 9 * i, 3); Wire(w, 2, 7, 56, 7); for (int i = 0; i < 4; i++) Put<Battery>(w, EntityKind.Battery, 62 + 4 * i, 17);
            for (int i = 0; i < 12; i++) Put<Turbine>(w, EntityKind.Turbine, 60 + 14 * (i % 6), 26 + 14 * (i / 6)); for (int y = 28; y <= 42; y += 14) Wire(w, 56, y, 129, y);
            DealYards.Row(w, 100, 8, 190); Wire(w, 190, 100, 190, 20); Wire(w, 190, 20, 150, 20); w = Sized(Full(w), 45 + 10 * (n % 2)); Promise(w, w.Cities[1], 10_000 + 5_000 * (n / 2)); return w;
        });
        Check("Kohle auf der anderen Seite einer Stadt füllt keine Speicher, sie heben trotzdem genug auf", late < 100 && fines == 0, where);
    }

    /// <summary>Links ein Ölfeld mit Pumpen, Tank und Ölkraftwerken am Hauptkabel von LullTests.Build.</summary>
    /// <param name="alone">Die Pumpen hängen an eigenen Masten mit nur einem Windrad</param>
    static World Oil(Yard s, int side, int pumps, int burners, bool alone)
    {
        var w = LullTests.Build(s); Learn(w, Tech.Blasting, Tech.Oil, Tech.Gas); w.Used[(int)ItemType.Oil] = OilRules.BurnedToUnlock; w.PutOre(ItemType.Oil, 4, 46, side);
        for (int i = 0; i < pumps; i++) Put<Pump>(w, EntityKind.Pump, i % 2 == 0 ? 5 : 8, 46 + 2 * (i / 2), i % 2 == 0 ? Dir.East : Dir.West);
        bool ok = OilTests.Draw(w, (7, 46), (7, 100)); Wire(w, 18, 46, 18, 88); Wire(w, 18, 88, 70, 88); Put<OilTank>(w, EntityKind.Tank, 5, 64);
        for (int i = 0; i < burners; i++) { Put<Burner>(w, EntityKind.OilPlant, 14, 62 + 4 * i); ok &= OilTests.Draw(w, (7, 63 + 4 * i), (13, 63 + 4 * i)); w.TryPlace(EntityKind.Cable, 17, 63 + 4 * i, Dir.East); }
        Put<Pole>(w, EntityKind.Pole, 11, 48); Put<Pole>(w, EntityKind.Pole, 11, 53); if (alone) Put<Turbine>(w, EntityKind.Turbine, 13, 49); else Put<Pole>(w, EntityKind.Pole, 17, 50);
        if (!ok) throw new Exception("Das Rohr passt nicht"); return w;
    }

    /// <summary>Hinter einer neuen Kolonne ist für Diesel und Schweröl erst nur je ein Tank da. Bis beide voll sind, nimmt sie dem Kraftwerk fast das ganze Rohöl weg.</summary>
    static void NewColumn(Checker Check)
    {
        int filling = 0, kept = 0, odd = 0; var gate = new object();
        var (signed, late, fines, where) = Honest(2, 2, n => Oil(new Yard(10 + 3 * n, 0, 1, 2 + n % 2, 20 - 3 * n, 0, 0, "", 2, 100_000), 7 + n % 2, 3, 1, false), w =>
        {
            bool ok = OilTests.Draw(w, (7, 100), (19, 100)); Put<Refiner>(w, EntityKind.Column, 20, 99); ok &= OilTests.Draw(w, (23, 99), (34, 99)) & OilTests.Draw(w, (23, 101), (30, 101), (30, 106), (34, 106));
            Put<OilTank>(w, EntityKind.Tank, 28, 97); Put<OilTank>(w, EntityKind.Tank, 31, 103); Put<Pole>(w, EntityKind.Pole, 22, 89); Put<Pole>(w, EntityKind.Pole, 22, 95); if (!ok) throw new Exception("Das Rohr passt nicht");
            for (int i = 0; i < 200; i++) w.Step(); lock (gate) { filling++; if (w.Stores.All(b => b.Keep == b.Capacity / 2)) kept++; odd += Other(SaveGame.Read(SaveGame.Write(w))); }
        });
        Check("Füllt eine neue Kolonne erst ihre Tanks, zählt das Öl so lange nicht für den Vertrag", signed == 2 && kept == filling && late < 400 && fines == 0 && odd == 0, $"{kept} von {filling} heben gleich auf, {odd} mal anders nach dem Laden, {where}");
    }

    /// <summary>Die Pumpen haben nur ein eigenes Windrad. In der Flaute fördern sie viel weniger, und die Ölkraftwerke tragen den Vertrag nicht mehr allein.</summary>
    static void LonePumps(Checker Check)
    {
        var (signed, late, fines, where) = Honest(4, 4, n => Oil(new Yard(111 + 8 * n, 0, 1 + n % 2, 2, 10 + n, 0, 0, "", 2, 200_000), 11, 5, 3, true));
        Check("Pumpen, die nur ein Windrad versorgt, zählen in der Flaute nicht voll", signed == 4 && late < 400 && fines == 0, where);
    }

    /// <summary>Kommen die Labore vor den Städten dran, füllen sie mit dem zurückgehaltenen Strom auch das Kabel.</summary>
    static void LabsTold(Checker Check)
    {
        var t = Ask(16, 9_000, n =>
        {
            var w = LullTests.Build(new Yard(n + 1, 0, n % 3, 2 + n % 4, 18 + n % 5 * 3, 0, 0, "", 2, 75_000), n % 4, n % 2 == 1); w.LabsFree = true;
            for (int y = 64; y <= 97; y += 3) Put<Pole>(w, EntityKind.Pole, 190, y); for (int i = 0; i <= n % 3; i++) Put<Lab>(w, EntityKind.Lab, 191, 66 + 4 * i);
            w.Do(CommandType.SetLabs, (int)LabMode.First); w = Sized(Full(w), 40 + n % 4 * 15); Promise(w, w.City, 5_000 * (1 + n % 3)); foreach (var b in w.Stores) b.Planned = b.Stored = b.Capacity * (5 + n % 4) / 10; return w;
        });
        Check("Auch mit Laboren vor den Städten steht der Satz nur da, wo der Strom ankäme", t.Said > 200 && t.Wrong <= t.Said / 30 && t.Missing <= t.Said / 20, t.ToString());
    }
}
