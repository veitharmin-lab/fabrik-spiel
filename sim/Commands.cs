namespace Fabrik.Sim;

// Alles, was ein Spieler tun kann, läuft als Befehl durch World.Do. Wer dieselbe Welt mit denselben Befehlen
// in denselben Ticks füttert, bekommt exakt dasselbe Spiel. Darauf baut später das Spielen zu mehreren auf.

public enum CommandType : byte { Walk, Mine, StopMining, Plan, Remove, Cancel, Shovel, SendHelpers, BuyUpgrade, BuyHelper, SetBar, SignContract, CancelContract, SaveBlueprint, PlaceBlueprint, DeleteBlueprint, Research, SetLabs,
    // Land, Kontinent, Planet, siehe Realm.Do
    RealmOpen = 18, BoardBuild, BoardRemove, BoardUpgrade, BoardJoin, BoardCut, BoardUpgradeLine, BoardCopy, BoardAct, BoardExam, BoardResearch,
    Travel = 40, // in eine andere Region, siehe Regions.Travel
    // Konkurrenten und Ansehen, siehe Realm.DoMarket
    Campaign = 60, PlacePrice = 61, BuyRival = 62, Partner = 63, Trade = 64,
    PlanArea = 80, // eine Fläche Module oder Spiegel, siehe World.PlanArea
    RemoveArea = 81, // ein ganzes Rechteck abreißen, siehe World.RemoveArea
    // Reserviert: bis 59 Abschluss und Wechsel der Region, 60 bis 79 Konkurrenten und Ansehen, ab 80 neue Energien in der Fabrik
}

/// <summary>Eine Spieleraktion. Sie gilt vor der Berechnung des angegebenen Ticks.</summary>
/// <param name="A">je nach Art: x, Laufrichtung, Upgrade, Platz der Leiste, Nummer der Stadt, Forschung oder Strom für Labore</param>
/// <param name="C">Nummer des Bauplans, die zweite Ecke einer Fläche als y * Breite + x, auf der Landkarte die Ebene (und ab 8 Rohr statt Leitung), beim Ziehen eines Rohrs in der Fabrik siehe PipeRules.Single, beim Abreißen und Zurücknehmen siehe Wire</param>
/// <param name="Kind">was gebaut oder in die Leiste gelegt wird</param>
public readonly record struct Command(long Tick, int Player, CommandType Type, int A = 0, int B = 0, EntityKind Kind = default, Dir Dir = default, int C = 0)
{
    /// <summary>Orte zwischen den Feldern stehen in Tausendsteln, damit nur ganze Zahlen übertragen werden.</summary>
    public const int Fine = 1000;
    /// <summary>In C beim Abreißen und Zurücknehmen: Gemeint ist das Kabel, auch wenn darunter noch ein Band liegt.</summary>
    public const int Wire = 1;
}

public sealed partial class World
{
    /// <summary>Schreibt alle Befehle mit, wenn gesetzt.</summary>
    public List<Command>? Log;

    /// <summary>Befehl des Spielers an diesem Rechner, gilt sofort. Ergebnis: 0 = ging nicht, beim Schaufeln die Stückzahl, bei Bauplänen und geräumten Bereichen Nummer oder Zahl der Teile.</summary>
    public int Do(CommandType type, int a = 0, int b = 0, EntityKind kind = default, Dir dir = default, int c = 0) => Do(new Command(Tick, 0, type, a, b, kind, dir, c));

    public int Do(Command c)
    {
        if (c.Tick != Tick) throw new InvalidOperationException($"Befehl für Tick {c.Tick} kommt in Tick {Tick}");
        if (Successor != null) throw new InvalidOperationException("Diese Region ruht, es gilt World.Successor");
        if (c.Player != 0) throw new InvalidOperationException($"Spieler {c.Player} gibt es noch nicht");
        Log?.Add(c);
        if (!Enum.IsDefined(c.Kind) || !Enum.IsDefined(c.Dir)) return 0;
        switch (c.Type)
        {
            case CommandType.Walk: (Player.MoveX, Player.MoveY) = (Math.Sign(c.A), Math.Sign(c.B)); return 1;
            case CommandType.Mine: Player.MineTarget = (c.A, c.B); return 1;
            case CommandType.StopMining: Player.MineTarget = null; return 1;
            case CommandType.Shovel: return At(c.A, c.B) is Plant p ? Shovel(p) : 0;
            case CommandType.SaveBlueprint: return SaveBlueprint(c.A, c.B);
            case CommandType.PlaceBlueprint: return PlaceBlueprint(c.C, c.A, c.B, c.Dir);
            case CommandType.PlanArea: return PlanArea(c.Kind, c.A, c.B, c.C);
            case CommandType.RemoveArea: return RemoveArea(c.A, c.B, c.C);
        }
        return c.Type switch
        {
            CommandType.Plan => TryPlan(c.Kind, c.A, c.B, c.Dir, c.C),
            CommandType.Remove => TryPlanRemove(c.A, c.B, c.C == Command.Wire),
            CommandType.Cancel => CancelOrder(c.A, c.B, c.C == Command.Wire),
            CommandType.SendHelpers => SendHelpers((double)c.A / Command.Fine, (double)c.B / Command.Fine),
            CommandType.BuyUpgrade => c.A is >= 0 and < UpgradeCount && TryBuy((Upgrade)c.A),
            CommandType.BuyHelper => TryBuyHelper(),
            CommandType.SetBar => c.A is >= 0 and < BarSlots && SetBar(c.A, c.Kind),
            CommandType.SignContract => TrySign(c.A),
            CommandType.CancelContract => TryCancel(c.A),
            CommandType.DeleteBlueprint => DeleteBlueprint(c.C),
            CommandType.Research => TryResearch(c.A),
            CommandType.SetLabs => SetLabMode(c.A),
            CommandType.Travel => TryTravel(c.A),
            >= CommandType.RealmOpen and <= CommandType.BoardResearch => Realm.Do(c),
            >= CommandType.Campaign and <= CommandType.Trade => Realm.DoMarket(c),
            _ => false,
        } ? 1 : 0;
    }

    /// <summary>
    /// Prüfwert über den ganzen Zustand. Laufen zwei Rechner auseinander, unterscheidet er sich.
    /// Er liest den Spielstand, deshalb ist Neues automatisch dabei, dazu kommt, was nicht gespeichert wird.
    /// </summary>
    public ulong Checksum()
    {
        var c = System.Globalization.CultureInfo.InvariantCulture; // manche Sprachen haben ein eigenes Minus
        return Hash(string.Create(c, $"{SaveGame.Write(this, land: false)}{Player.MoveX}{Player.MoveY}") + (Player.MineTarget is var (x, y) ? string.Create(c, $"({x}, {y})") : "") + Player.MineProgress.ToString(c));
    }
    internal static ulong Hash(string text)
    {
        ulong h = 14695981039346656037;
        foreach (char c in text) h = (h ^ c) * 1099511628211;
        return h;
    }
}
