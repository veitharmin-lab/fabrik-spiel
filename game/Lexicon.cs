using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;

namespace Fabrik;

/// <summary>
/// Das Lexikon: zu jedem Gebäude, jeder Forschung und einigen Begriffen ein Artikel. Gezeigt wird es in LexiconWindow.cs.
/// Die Texte stehen nach Bereichen in Lexicon.*.cs. Zahlen werden nie abgetippt, sondern aus der Welt und den Rules gelesen, dann stimmen sie auch nach Upgrades und Regeländerungen.
/// Was es im Spiel noch nicht zu sehen gibt, fehlt ganz, auch als Verweis.
/// </summary>
public static partial class Lexicon
{
    /// <summary>Verweis auf einen Artikel: ein Gebäude, eine Forschung oder der Name eines Begriffs.</summary>
    public readonly record struct Link(string Id)
    {
        public static implicit operator Link(EntityKind k) => new($"{k}");
        public static implicit operator Link(Tech t) => new($"Forschung.{t}");
        public static implicit operator Link(string topic) => new(topic);
    }

    /// <param name="Text">Absätze, je zwei bis drei Sätze. null lässt einen weg</param>
    /// <param name="See">verwandte Artikel</param>
    public sealed record Article(string Id, Func<string> Title, Func<World, bool> Visible, Func<World, IEnumerable<string?>> Text, IReadOnlyList<Link> See)
    {
        public EntityKind? Building { get; init; }
        public Tech? Research { get; init; }
        /// <summary>Kleines Zeichen für Artikel ohne Gebäude.</summary>
        public string Sign { get; init; } = "zeichen_lexikon";
        /// <summary>Überschrift in der Liste links.</summary>
        public Func<string> Group { get; init; } = () => T("Begriffe");
    }

    static Article Building(EntityKind k, Func<World, IEnumerable<string?>> text, params Link[] see) =>
        new($"{k}", () => Catalog.Of(k).Name, w => w.StateOf(k) != BuildState.Hidden, text, see) { Building = k, Group = () => Catalog.Groups[Catalog.Of(k).Group] };

    /// <param name="id">nur für Verweise, steht nie auf dem Bildschirm</param>
    static Article Topic(string id, string sign, Func<string> title, Func<World, bool> visible, Func<World, IEnumerable<string?>> text, params Link[] see) => new(id, title, visible, text, see) { Sign = sign };

    /// <summary>Eine Forschung hat ihren Satz schon im Baum. Dazu kommt, was sie freischaltet.</summary>
    static Article Research(TechInfo t) => new(((Link)t.Tech).Id, () => t.Name, w => w.LabsFree && w.StateOf(t.Tech) >= TechState.Next, _ => [t.Effect],
        [.. Catalog.Items.Select(i => i.Kind).Where(k => World.NeededFor(k) == t.Tech).Select(k => (Link)k).Prepend(About(t.Tech)).Append("forschen").Distinct()])
        { Research = t.Tech, Sign = "zeichen_forschung", Group = () => T("Forschung") };

    /// <summary>Die Begriffe in der Reihenfolge, in der man ihnen begegnet.</summary>
    static readonly string[] Topics = ["staedte", "netz", "verluste", "geld", "vertraege", "abreissen", "wasser", "sicht", "gehilfen", "forschen", "bauplaene", "tageslauf", "wind", "speicher", "teile", "oelweg", "fernleitung"];

    static Article[]? _all;
    /// <summary>In der Reihenfolge der Liste: Begriffe, Gebäude wie im Katalog, Forschung wie im Baum.</summary>
    public static IReadOnlyList<Article> All => _all ??= Sorted([.. Coal(), .. Wind(), .. Oil(), .. Works(), .. Lines(), .. Town(), .. ResearchTree.All.Select(Research)]);
    static Article[] Sorted(Article[] all) => [.. all.Where(a => a.Building == null && a.Research == null).OrderBy(a => Array.IndexOf(Topics, a.Id)), .. all.Where(a => a.Building != null).OrderBy(a => Catalog.Of(a.Building!.Value).Group).ThenBy(a => Array.FindIndex(Catalog.Items, i => i.Kind == a.Building)), .. all.Where(a => a.Research != null)];

    public static Article? Of(Link link) => All.FirstOrDefault(a => a.Id == link.Id);
    /// <summary>Der Artikel, wenn man ihn schon lesen darf.</summary>
    public static Article? Open(World w, Link link) => Of(link) is { } a && a.Visible(w) ? a : null;

    /// <summary>Der passende Artikel zu etwas in der Welt.</summary>
    public static Link For(Entity e) => e is City ? "staedte" : e.Kind;

    /// <summary>Woran eine Forschung etwas ändert. Ihr eigener Artikel sagt nur, was auch im Baum steht.</summary>
    public static Link About(Tech t) => t switch
    {
        Tech.FastMills => EntityKind.Mill, Tech.ThriftyMotors or Tech.Blasting => EntityKind.Miner, Tech.HotBoilers or Tech.Steam => EntityKind.Plant,
        Tech.FastRotors or Tech.LongArms or Tech.BigSwarm or Tech.Depot => "gehilfen",
        Tech.Instruments => EntityKind.Lab, Tech.HighVoltage => "verluste", Tech.WidePoles => EntityKind.Pole,
        Tech.Oil or Tech.Gas => "oelweg", Tech.SmokeFilters => "staedte", Tech.Wind => "wind", Tech.Batteries => "speicher", Tech.ElectricFurnace => EntityKind.ElectricFurnace,
        Tech.Solar => "tageslauf", Tech.SunTower => EntityKind.SunTower, Tech.Crystals => EntityKind.CrystalModule, Tech.Waterworks => "wasser", Tech.Cameras => "sicht",
        _ => "forschen",
    };

    /// <summary>Die Werte darunter: bei Gebäuden dieselben wie im Katalog, dazu der Preis.</summary>
    public static List<(string word, string value)> Facts(World w, Article a)
    {
        if (a.Building is { } k)
        {
            var facts = Catalog.Facts(w, k);
            if (!World.NeedsPiece(k)) facts.Add((T("kostet"), T($"{w.CostOf(k):N0} $")));
            return facts;
        }
        if (a.Research is { } tech && ResearchTree.Of(tech) is var t) return [(T("kostet"), T($"{t.Points:N0} Punkte")), .. t.Probes > 0 ? new[] { (T("dazu"), T($"{t.Probes:N0} Proben")) } : []];
        return [];
    }
}
