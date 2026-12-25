using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Tafel zu einem Ort: wie weit er ist, warum er nicht wächst, was er bekommt, dein Preis, Bauplan und Reise.
public partial class BoardDetails
{
    void Fill(Place p)
    {
        var layer = Board.Spec.Layer;
        if (p.Own) Head("", p.Name, p.IsHome ? BoardText.Home(layer) : T("selbst gebaut"), TownOf(p));
        else Head("", p.Name, $"{p.Type.Name}, {char.ToLower(p.Type.Wish[0])}{p.Type.Wish[1..]}", TownOf(p));
        Rule();
        if (p.Own) { OwnRows(p); TravelRow(p); return; }
        // Ohne Leitung zählt der ganze Ort, sonst nur, was er von dir will
        int evening = Math.Max(100, p.Type.EveningPercent), yours = p.Connected ? 1000 - p.RivalPermille : 1000, now = p.Connected ? p.DemandMw : p.DayMw;
        LevelRow(p, p.Built || Ui.Realm.Rivals.LeaderAt(Board, p) != null ? "" : NextLevel(p, yours)); // führt dort ein anderer, wächst der Ort ohne dich
        if (Reason(p) is { } why) Note(why.text, why.warn);
        Rule();
        int peak = Math.Max(now, (int)((long)p.DayMw * yours / 1000 * evening / 100)), goal = Math.Max(peak, (int)((long)p.Site.GoalMw * yours / 1000 * evening / 100));
        Pair(p.Connected ? T("bekommt") : T("braucht"), p.Connected ? BoardText.Mw(p.SuppliedMw, now) : BoardText.Mw(now));
        if (p.BoughtMw > 0) Pair(T("davon zugekauft"), BoardText.Mw(p.BoughtMw));
        if (p.CopyLoad > 0) Pair(T("davon aus dem Bauplan"), BoardText.Mw(p.CopyLoad));
        if (p.Type.EveningPercent > 100) Pair(T("braucht abends"), BoardText.Mw(peak));
        if (!p.Built && Tight < 2) Pair(evening > 100 ? T("voll ausgebaut, abends") : T("voll ausgebaut"), BoardText.Mw(goal));
        Rule();

        if (p.Type.CleanPercent > 0) Pair(T("sauberer Strom"), p.Connected ? T($"{p.CleanMean / 100} von {p.Type.CleanPercent} %") : T($"mindestens {p.Type.CleanPercent} %"));
        Pair(T("zahlt"), T($"{(long)p.Site.Price * p.PricePercent / 100:N0} $/MWh"));
        if (p.RivalPermille > 0) Pair(T("Kunden bei dir"), T($"{Ui.Realm.Rivals.YourShareAt(Board, p) / 10} %"));
        if (p.Site.Law != Law.None) Text(p.Site.Law.Text());
        if (p.Connected && Ui.Realm.Rivals.On(layer).Any()) PriceRows(p, layer);

        if (Board.CanCopy(p))
        {
            Rule();
            // Woher der Plan stammt: ein fertiger Ort mit demselben Klima
            string from = Board.Places.FirstOrDefault(q => q != p && q.Built && q.Site.Climate == p.Site.Climate)?.Name is { } name ? T($"Bauplan aus {name}") : p.Built ? T("Bauplan von hier") : T($"Bauplan aus {p.Site.Climate.Name()}");
            Offer("bauplan", from, T($"Gleiches Klima, versorgt {(p.Copy > 0 ? T("weitere ") : "")}{Board.CopyPercent} % des Orts"), T($"liefert {BoardText.Mw((long)p.Site.GoalMw * Board.CopyPercent / 100)}"), Ui.Realm.PriceAfterParts(StationKind.Copy, Board.CopyCost(p)), null, () => Ui.Send(CommandType.BoardCopy, p.Index));
        }
        TravelRow(p);
    }

    /// <summary>Level und Strom in einem Balken, wie bei den Städten. Wo Kupfer fehlt, ist es dunkel.</summary>
    void LevelRow(Place p, string next) => _rows.Add(new(DetailPanel.Kind.Town, T($"Level {p.Level} von {Place.MaxLevel}"), p.Built ? T("fertig ausgebaut") : next, Town: LevelBar.Reading.Of(p)));

    /// <summary>„Level 4 ab 320 MW“: So viel will er dann am Tag von dir.</summary>
    static string NextLevel(Place p, int yours)
    {
        string mw = BoardText.Mw(Math.Ceiling(p.MwAtLevel(p.Level + 1) * yours / 1000.0));
        return p.Type.EveningPercent > 100 ? T($"Level {p.Level + 1} ab {mw} tagsüber") : T($"Level {p.Level + 1} ab {mw}");
    }

    /// <summary>Ein Satz, warum er nicht wächst. Orange nur, wenn gerade wirklich Strom fehlt.</summary>
    (string text, bool warn)? Reason(Place p) => p switch
    {
        _ when Board.IsVisited(p) => (T("Hier siehst du dich gerade selbst um"), false),
        { Connected: false } => (Ui.Realm.Rivals.LeaderAt(Board, p) is { } other ? T($"{other.Info.Said} liefert hier") : T("Noch ohne Leitung"), false),
        { FullyLit: false } => (Ui.Part<BoardPlates>().IsCut(p) ? T("Eine Leitung hierher ist ausgefallen") : Ui.Part<BoardPlates>().IsJammed(p) ? T("Eine Leitung hierher ist zu voll") : Board.OtherNetHelps(p) ? T("Es fehlt Strom, ein anderes Netz hätte genug") : T("Es fehlt Strom"), true),
        { Built: true } => null,
        { BoughtMw: > 0 } => (T("Wächst erst weiter mit eigenem Strom"), false),
        _ => p.Limit switch
        {
            PlaceLimit.Evening => (T("Wächst erst weiter, wenn der Strom auch abends reicht"), false),
            PlaceLimit.FullLine => (T("Wächst erst weiter, wenn die Leitung hierher mehr trägt"), false),
            PlaceLimit.Average => (T("Wächst erst weiter mit mehr Strom im Schnitt"), false),
            PlaceLimit.Dirty => (T("Wächst erst weiter mit saubererem Strom"), false),
            PlaceLimit.SecondLine => (Ui.Part<BoardPlates>().HasDeadLine(p) ? T("Die zweite Leitung führt noch zu keinem Kraftwerk") : Ui.Part<BoardPlates>().FarLines(p) == 0 ? T("Wächst erst weiter mit zwei Fernleitungen") : T("Wächst erst weiter mit einer zweiten Leitung"), false),
            _ => Ui.Realm.Rivals.LeaderAt(Board, p) is { Competes: true } ? (T("Wächst erst weiter, wenn die meisten Kunden bei dir sind"), false) : null,
        },
    };

    /// <summary>Heimat und selbst gebaute Orte: was sie abgeben.</summary>
    void OwnRows(Place p)
    {
        if (!p.IsHome) { LevelRow(p, ""); Rule(); }
        if (p.OfferMw == 0) { Note(T("Hat gerade nichts übrig")); return; }
        Bar(p.TakenMw, p.OfferMw);
        Pair(T("gibt gerade ab"), BoardText.Mw(p.TakenMw));
        Pair(T("könnte abgeben"), BoardText.Mw(p.OfferMw));
    }

    void PriceRows(Place p, Layer layer)
    {
        int now = Ui.Realm.Rivals.PriceStepOf(layer, p.Index);
        if (Tight < 2) Rule();
        if (Ui.Realm.Rivals.PricesFixed(Board)) { Pair(T("dein Preis"), RivalRules.PriceNames[now + 1]); if (Tight < 2) Text(T("Bleibt bis zum Ende der Prüfung")); return; }
        for (int step = -1; step <= 1; step++)
        {
            int to = step;
            _rows.Add(new(DetailPanel.Kind.Button, RivalRules.PriceNames[step + 1], At: step == now ? 2 : 1, Press: () => { Ui.Sim.Do(CommandType.PlacePrice, p.Index, to, c: (int)layer); _again = true; }));
        }
        if (Tight < 2) Text(now switch { < 0 => T($"{RivalRules.PriceStep} % billiger, wächst schneller, holt Kunden"), > 0 => T($"{RivalRules.PriceStep} % teurer, wächst langsamer, verliert Kunden"), _ => T("Der übliche Preis") });
    }

    /// <summary>Auf dem Land kann man an manchen Orten selbst eine Fabrik bauen und zu den eigenen hinfahren.</summary>
    void TravelRow(Place p)
    {
        if (Board.Spec.Layer != Layer.Country) return;
        var regions = Ui.Sim.Regions;
        if (!regions.CanTravel(p.Index)) return;
        Rule();
        Price("reise", regions.IsIdle(p.Index) ? T("Hinfahren") : T("Selbst bauen"), regions.IsIdle(p.Index) ? "" : T("mit eigener Fabrik"), () => { if (Travel != null) Travel(p.Index); else Ui.Sim.Do(CommandType.Travel, p.Index); });
    }

    /// <summary>Bild des Orts, wie er gerade auf der Karte aussieht.</summary>
    static AtlasTexture TownOf(Place p)
    {
        var from = (p.Own ? RealmArt.Home : RealmArt.Place(p.Site.Climate, p.Level)).Body[0].Source;
        return Towns.TryGetValue(from, out var t) ? t : Towns[from] = new AtlasTexture { Atlas = RealmArt.Texture, Region = from };
    }
    static readonly Dictionary<Rect2, AtlasTexture> Towns = new();
}
