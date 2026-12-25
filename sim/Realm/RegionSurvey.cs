namespace Fabrik.Sim;

/// <summary>Was in einer Region zu holen ist und wie viel Platz sie lässt. Daraus sieht man vor der Reise, was dort anders wird.</summary>
/// <param name="Ore">Felder je Rohstoff, in der Reihenfolge von Kinds</param>
/// <param name="FreePercent">So viel ist freies Bauland, der Rest Wald, Wasser und Fels</param>
public sealed record RegionSurvey(int Cells, int[] Ore, int FreePercent, int WoodPercent, int WaterPercent, int RockPercent)
{
    /// <summary>Alles, was Minen und Pumpen aus dem Boden holen.</summary>
    public static readonly ItemType[] Kinds = [ItemType.Coal, ItemType.IronOre, ItemType.CopperOre, ItemType.Quartz, ItemType.Lithium, ItemType.Oil];

    /// <summary>Liest nur, was sich nie ändert, darf also nebenher laufen.</summary>
    public static RegionSurvey Of(World w)
    {
        int cells = w.Width * w.Height;
        var ore = new int[Kinds.Length]; int free = 0, wood = 0, water = 0, rock = 0;
        for (int i = 0; i < cells; i++)
        {
            var t = w.TerrainAt(i % w.Width, i / w.Width);
            if (Array.IndexOf(Kinds, OreRules.ItemIn(t)) is >= 0 and var k) ore[k]++;
            if (t == Terrain.Forest) wood++;
            else if (t is Terrain.Water or Terrain.Bridge) water++;
            else if (t == Terrain.Rock) rock++;
            else free++;
        }
        return new(cells, ore, Share(free), Share(wood), Share(water), Share(rock));
        int Share(int n) => (int)(n * 100L / cells);
    }

    /// <summary>Wie viel es davon gibt, verglichen mit einer anderen Region, in Prozent.</summary>
    public int PercentOf(RegionSurvey other, int ore) => other.Ore[ore] == 0 ? Ore[ore] == 0 ? 100 : 999 : (int)Math.Min(999, 100L * Ore[ore] / other.Ore[ore]);
}
