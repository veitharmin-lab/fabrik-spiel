using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Was man bauen kann: Name, Bild, Kategorie und Werte. Bauleiste, Baukatalog und Hinweise lesen alles von hier.</summary>
public static class Catalog
{
    public sealed record Item(EntityKind Kind, string Name, string Icon, int Group);
    public static readonly string[] Groups = { "Rohstoffe", "Kraftwerke", "Verbindungen", "Baupläne" };
    /// <summary>Die gibt es erst später, und statt Gebäuden stehen dort die gemerkten.</summary>
    public const int Blueprints = 3;
    public static readonly Item[] Items =
    {
        new(EntityKind.Miner, "Mine", "symbol_mine", 0), new(EntityKind.Mill, "Kohlemühle", "symbol_kohlemuehle", 0),
        new(EntityKind.Plant, "Kraftwerk 1", "symbol_kraftwerk", 1), new(EntityKind.Plant2, "Kraftwerk 2", "symbol_kraftwerk2", 1),
        new(EntityKind.Belt, "Förderband", "symbol_band", 2), new(EntityKind.Cable, "Kabel", "symbol_kabel", 2), new(EntityKind.Pole, "Strommast", "symbol_mast", 2),
    };
    public static Item Of(EntityKind k) => Array.Find(Items, i => i.Kind == k)!;

    /// <summary>Was ein Bauplan kann und was darin steht.</summary>
    public static (string gives, string holds) About(World w, Blueprint plan)
    {
        int kw = plan.Count(EntityKind.Plant) * w.MaxKwOf(EntityKind.Plant) + plan.Count(EntityKind.Plant2) * w.MaxKwOf(EntityKind.Plant2), mines = plan.Count(EntityKind.Miner), mills = plan.Count(EntityKind.Mill);
        string gives = kw > 0 ? Units.Power(kw) : mines > 0 ? $"{Units.Rate(mines * w.MinerRate(4))} Kohle" : mills > 0 ? $"{Units.Rate(mills * World.MillMaxRate)} Staub" : "Verbindungen";
        int plants = plan.Count(EntityKind.Plant) + plan.Count(EntityKind.Plant2);
        var holds = new List<string>();
        void Add(int n, string one, string many) { if (n > 0) holds.Add($"{n} {(n == 1 ? one : many)}"); }
        Add(plants, "Kraftwerk", "Kraftwerke"); Add(mines, "Mine", "Minen"); Add(mills, "Mühle", "Mühlen");
        if (holds.Count == 0) { Add(plan.Count(EntityKind.Belt), "Band", "Bänder"); Add(plan.Count(EntityKind.Cable), "Kabel", "Kabel"); Add(plan.Count(EntityKind.Pole), "Mast", "Masten"); }
        return (gives, string.Join(", ", holds));
    }

    /// <summary>
    /// Werte mit allen gekauften Upgrades, immer mit denselben Wörtern: liefert, braucht, und (zusätzlich), steht auf, oder (stattdessen).
    /// Die Verhältnisse rechnet man selbst aus.
    /// </summary>
    public static List<(string word, string value)> Facts(World w, EntityKind k) => k switch
    {
        EntityKind.Miner => new() { ("liefert", $"{Units.Rate(w.MinerRate(4))} Kohle"), ("braucht", Units.Power(w.MinerKw)), ("steht auf", $"Kohle, {2 * Units.MetersPerCell:0} × {2 * Units.MetersPerCell:0} m") },
        EntityKind.Mill => new() { ("liefert", $"{Units.Rate(World.MillMaxRate)} Kohlenstaub"), ("braucht", $"{Units.Rate(World.MillMaxRate)} Kohle"), ("und", Units.Power(MillRules.Kw)) },
        EntityKind.Plant => new() { ("liefert", Units.Power(w.MaxKwOf(k))), ("braucht", $"{Units.Rate(w.MaxRateOf(k, ItemType.Coal))} Kohle") },
        EntityKind.Plant2 => new() { ("liefert", Units.Power(w.MaxKwOf(k))), ("braucht", $"{Units.Rate(w.MaxRateOf(k, ItemType.Coal))} Kohle"), ("oder", $"{Units.Rate(w.MaxRateOf(k, ItemType.Dust))} Kohlenstaub") },
        EntityKind.Belt => new() { ("trägt", Units.Rate(w.BeltMaxRate)) },
        EntityKind.Cable => new() { ("trägt", Units.Power(w.CableMaxKw)), ($"verliert ab {Units.Length(PowerRules.CableFreeCells)}", Units.LossPerKm(w.CableLossPpm)) },
        EntityKind.Pole => new() { ("reicht", $"{Units.Length(PoleRules.Reach)} im Umkreis"), ("bis zum nächsten", Units.Length(PoleRules.Link)) },
        _ => new(),
    };
}
