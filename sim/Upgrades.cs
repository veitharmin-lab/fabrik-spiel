namespace Fabrik.Sim;

/// <summary>Was man verbessern kann. Die Nummern stehen im Spielstand, Neues kommt ans Ende.</summary>
public enum Upgrade { MinerSpeed, BeltSpeed, Plant1, CableCapacity, Plant2, Wind, Sun, Oil, Plant3 }

/// <summary>
/// Ein Upgrade gilt sofort für alles seiner Art. Jedes Kraftwerk-Level hat sein eigenes mit sechs Ausbaustufen: Die erste hat es,
/// sobald es steht, fünf kauft man dazu. Wind, Sonne und Öl laufen nach derselben Regel, je Stromart zusammen.
/// </summary>
public static class UpgradeRules
{
    /// <summary>Ausbaustufen je Kraftwerk-Level, und was jede gekaufte in Prozent der Grundleistung dazugibt. Voll ausgebaut ist es das Dreifache.</summary>
    public const int Stages = 6, StagePercent = 40;
    public static bool IsPower(Upgrade u) => u is Upgrade.Plant1 or Upgrade.Plant2 or Upgrade.Plant3 or Upgrade.Wind or Upgrade.Sun or Upgrade.Oil;
    /// <summary>So oft kann man es kaufen.</summary>
    public static int MostOf(Upgrade u) => IsPower(u) ? Stages - 1 : World.MaxUpgradeLevel;
    /// <summary>Welches Upgrade macht dieses Kohlekraftwerk stärker?</summary>
    public static Upgrade Of(EntityKind plant) => plant switch { EntityKind.Plant3 => Upgrade.Plant3, EntityKind.Plant2 => Upgrade.Plant2, _ => Upgrade.Plant1 };

    /// <summary>Bis 0.13 gab es nur eine Verbesserung für jeden Strom, mit acht Schritten zu 25 %. Kann weg, sobald niemand mehr solche Stände lädt.</summary>
    internal static int[] Renewed(int[] levels)
    {
        if (levels.Length > 4) return levels;
        int At(Upgrade u) => levels.ElementAtOrDefault((int)u);
        int power = (At(Upgrade.Plant1) * (UpgradeRules.Stages - 1) + World.MaxUpgradeLevel - 1) / World.MaxUpgradeLevel; // im Zweifel die höhere Stufe
        return [At(Upgrade.MinerSpeed), At(Upgrade.BeltSpeed), power, At(Upgrade.CableCapacity), power, power, power, power];
    }
}

public sealed partial class World
{
    public const int UpgradeCount = 9;
    /// <summary>So oft kann man Minen, Bänder und Kabel verbessern. Für Strom siehe UpgradeRules.MostOf.</summary>
    public const int MaxUpgradeLevel = 8;
    readonly int[] _levels = new int[UpgradeCount];

    public int LevelOf(Upgrade u) => _levels[(int)u];

    /// <summary>Preis der nächsten Stufe oder -1, wenn die höchste Stufe erreicht ist.</summary>
    public long CostOf(Upgrade u) => LevelOf(u) >= UpgradeRules.MostOf(u) ? -1 : CostOf(u, LevelOf(u));
    internal static long CostOf(Upgrade u, int level) => u switch
    {
        Upgrade.MinerSpeed => Scaled(Prices.MinerSpeed, Prices.UpgradeGrowth, level),
        Upgrade.BeltSpeed => Scaled(Prices.BeltSpeed, Prices.UpgradeGrowth, level),
        Upgrade.CableCapacity => Scaled(Prices.CableCapacity, Prices.UpgradeGrowth, level),
        Upgrade.Plant1 => Scaled(Prices.PlantPower, Prices.PowerGrowth, level),
        _ => Scaled(Prices.LaterPower, Prices.PowerGrowth, level),
    };

    /// <summary>Ein Upgrade taucht erst auf, wenn es in Reichweite kommt, und für Strom erst, wenn so eine Anlage steht. So bleibt der Anfang übersichtlich.</summary>
    public bool IsVisible(Upgrade u) => LevelOf(u) > 0 || Earned * 2 >= CostOf(u) && u switch
    {
        Upgrade.Plant2 => Owned(EntityKind.Plant2) > 0,
        Upgrade.Plant3 => Owned(EntityKind.Plant3) > 0,
        Upgrade.Wind => _turbines.Count > 0,
        Upgrade.Sun => _modules.Count + _inverters.Count + _mirrors.Count + _sunTowers.Count + _sandStores.Count > 0,
        Upgrade.Oil => _burners.Count > 0,
        _ => true,
    };

    /// <summary>Leistung in Prozent der Grundleistung.</summary>
    public int PowerPercentOf(Upgrade u) => PowerPercentAt(LevelOf(u));
    public static int PowerPercentAt(int level) => 100 + UpgradeRules.StagePercent * level;
    /// <summary>Ausbaustufe von 1 bis 6.</summary>
    public int StageOf(EntityKind plant) => 1 + LevelOf(UpgradeRules.Of(plant));

    public bool TryBuy(Upgrade u)
    {
        long cost = CostOf(u);
        if (!CanAfford(cost)) return false;
        Money -= cost;
        var full = _plants.Where(p => p.NeedsWater && p.WaterKw >= MaxKwOf(p.Kind)).ToList();
        _levels[(int)u]++;
        foreach (var p in full) p.WaterKw = MaxKwOf(p.Kind); // ob das Wasser auch dafür reicht, zeigt sich beim nächsten Einteilen. Bis dahin fehlt keins
        foreach (var b in _burners) Scale(b);
        _dirty = _waterDirty = true; // Kabelgrenzen ändern sich, und wer mehr leistet, trinkt mehr
        return true;
    }

    /// <summary>Alles, was Strom macht, um so viele Stufen ausbauen. Für Prüfungen und Bilder.</summary>
    internal void Boost(int times = UpgradeRules.Stages - 1)
    {
        foreach (var u in Enum.GetValues<Upgrade>()) if (UpgradeRules.IsPower(u)) for (int i = 0; i < times; i++) TryBuy(u);
    }
}
