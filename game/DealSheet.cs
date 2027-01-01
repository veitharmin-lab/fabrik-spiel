using System;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

public partial class ContractsWindow
{
    /// <summary>Der gewählte Vertrag als schmales Blatt Papier: links wer und wie lange, in der Mitte was er bringt, rechts die Knöpfe. Preis, Bonus und Strafe stehen in der Zeile darüber.</summary>
    internal sealed partial class Sheet : PanelContainer
    {
        readonly Label _title = Clip(Text("", 25, Ink)), _sub = Wrap(Text("", 17, SoftInk, false)), _dayName = Text("", 16, SoftInk, false), _dayValue = Text("", 16, Ink), _gain = Wrap(Text("", 20, Ink)), _parts = Wrap(Text("", 17, SoftInk, false)), _note = Wrap(Text("", 17, SoftInk, false)), _risk = Wrap(Text("", 17, Ink));
        readonly PowerBar _day = new() { CustomMinimumSize = new Vector2(0, 12), Ground = new("bdb9ab") };
        readonly Control _dayBox;
        readonly Button _left, _right;
        Action _leftClick = () => { }, _rightClick = () => { };
        readonly Action _sign, _cancel, _later;

        public Sheet(Action sign, Action cancel, Action later)
        {
            (_sign, _cancel, _later) = (sign, cancel, later);
            CustomMinimumSize = new Vector2(0, 132);
            AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = Paper, BorderColor = new("a5a194"), BorderWidthBottom = 4, ContentMarginLeft = 24, ContentMarginRight = 20, ContentMarginTop = 8, ContentMarginBottom = 8,
                ShadowColor = new Color(0, 0, 0, 0.35f), ShadowSize = 1, ShadowOffset = new Vector2(6, 6),
            });
            var row = Flat(28);
            AddChild(row);
            var who = Column(2);
            (who.CustomMinimumSize, who.SizeFlagsVertical) = (new Vector2(300, 0), SizeFlags.ShrinkCenter);
            row.AddChild(who);
            who.AddChild(_title); who.AddChild(_sub);
            var day = Column(3);
            who.AddChild(_dayBox = day);
            var line = Flat();
            line.AddChild(Wide(_dayName)); line.AddChild(_dayValue);
            day.AddChild(line); day.AddChild(_day);

            var what = Wide(Column(2));
            what.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(what);
            what.AddChild(_gain); what.AddChild(_parts); what.AddChild(_note); what.AddChild(_risk);

            var buttons = Column(8); // übereinander, so bleibt mehr Breite für die Sätze
            buttons.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(buttons);
            Button Make() { var b = Hud.MakeButton(new Vector2(204, 50)); buttons.AddChild(b); return b; }
            (_left, _right) = (Make(), Make());
            _left.Pressed += () => _leftClick();
            _right.Pressed += () => _rightClick();
        }

        public void Show(World w, City c, bool first, bool sure, TwinResult? twin, TwinResult? more, bool busy)
        {
            _title.Text = T($"Vertrag: {c.Name}");
            if (c.Contract is { } v) ShowRunning(w, c, v, sure, twin, more, busy); else if (c.Offer is { } o) ShowOffer(w, c, o, first, twin, busy);
        }

        /// <summary>Was er in einem Tag bringt und woraus sich das zusammensetzt. Alles aus der Rechnung auf der Kopie, deshalb „rund“.</summary>
        void Worth(TwinResult? twin, string otherwise, string why)
        {
            _gain.AddThemeColorOverride("font_color", twin is { End.Gain: < 0 } ? WarnInk : Ink);
            _gain.Visible = true;
            if (twin == null) { (_gain.Text, _parts.Text, _parts.Visible) = (otherwise, why, why != ""); return; }
            _parts.Visible = true;
            var end = twin.End;
            string day = ChartTime.Long(twin.Seconds);
            bool runs = twin.Case == TwinCase.Runs; // „ohne“ hieße hier auch: nie unterschrieben
            _gain.Text = end.Gain == 0 ? T($"In einem Tag ({day}) macht der Vertrag auf dem Konto keinen Unterschied.")
                : runs ? end.Gain < 0 ? T($"Läuft der Vertrag weiter, hast du in einem Tag ({day}) rund {DealCharts.About(-end.Gain)} weniger, als wenn du jetzt kündigst.") : T($"Läuft der Vertrag weiter, hast du in einem Tag ({day}) rund {DealCharts.About(end.Gain)} mehr, als wenn du jetzt kündigst.")
                : end.Gain < 0 ? T($"In einem Tag ({day}) hast du mit Vertrag rund {DealCharts.About(-end.Gain)} weniger als ohne.") : T($"In einem Tag ({day}) hast du mit Vertrag rund {DealCharts.About(end.Gain)} mehr als ohne.");
            long least = Math.Max(1, (Math.Abs(end.Paid) + Math.Abs(end.Bonus) + end.Fines) / 100); // klein gegen das Ganze lenkt nur ab
            var parts = new (string Name, long Money, bool Always)[] { (T("Vertrag"), end.Paid, true), (T("Bonus"), end.Bonus, false), (T("Strafen"), -end.Fines, false), (T("Verkauf von übrigem Strom"), end.Net, false), (T("Häuser"), end.Homes, false), (T("andere Verträge"), end.Rest, false) };
            _parts.Text = Units.Together(T($"Rechnung: {string.Join(", ", parts.Where(p => p.Always || Math.Abs(p.Money) >= least).Select(p => $"{p.Name} {DealCharts.WithSign(p.Money)}"))}."));
        }

        void ShowOffer(World w, City c, Offer o, bool first, TwinResult? twin, bool busy)
        {
            _sub.Text = (first ? T("Dein erster Vertrag.") : T("Neues Angebot.")) + T(" Läuft, bis du kündigst.");
            _sub.AddThemeColorOverride("font_color", SoftInk); // dasselbe Feld zeigt sonst auch Ausfälle, in Warnfarbe
            _dayBox.Visible = false;
            if (o.Fits || twin != null) Worth(twin, busy ? T("Was er bringt, wird gerade gerechnet.") : T("Der Vergleich geht gerade nicht, gleich noch einmal."), "");
            else Worth(null, T($"Ohne Ausfall zahlt er an einem Tag {World.IncomeAt(o.Kw, o.Price) * DealTwin.DaySeconds / 60:N0} $ und {o.Bonus:N0} $ Bonus."), Missing(w, c, o));
            _note.AddThemeColorOverride("font_color", SoftInk);
            _note.Text = Units.Together(Say(Assumed(twin), Ahead(twin), Evening(w, c, o), T("Jeder ganze Tag ohne Ausfall bringt den Bonus und mehr Vertrauen. Dann will die Stadt mehr Strom und zahlt besser.")));
            (_risk.Text, _risk.Visible) = (Units.Together(Breaks(o.Fine)), true);
            Buttons(T("Unterschreiben"), o.Fits, _sign, T("Später"), true, _later);
        }

        static string Assumed(TwinResult? twin, bool lacking = false) => twin == null ? "" : lacking ? T("Gerechnet, falls alles so bleibt, wie es ist.") : T("Gerechnet, falls du nichts umbaust.");
        static string Say(params string[] parts) => string.Join(" ", parts.Where(p => p != ""));
        /// <summary>Was ein Ausfall kostet, schon bevor man unterschreibt.</summary>
        static string Breaks(long fine) => T($"Fällt er länger als {ContractRules.GraceTicks / World.TicksPerSecond} s aus, kostet jede angefangene Minute {fine:N0} $, und das Vertrauen sinkt.");

        /// <summary>Was die Rechnung noch zeigt: ein Ausfall, ein leeres Konto oder Häuser, die für den Vertrag zurückstehen.</summary>
        static string Ahead(TwinResult? twin)
        {
            if (twin == null) return "";
            int empty = twin.End.Fines > 0 ? twin.Points.ToList().FindIndex(p => p.With <= 0) : -1;
            bool less = twin.HomesKwWithout - twin.HomesKw > twin.HomesKwWithout / 100;
            string with = Units.Power(twin.HomesKw), without = Units.Power(twin.HomesKwWithout);
            return Say(twin.FailsAt > 1 ? T($"In {ChartTime.Long(twin.FailsAt)} fällt er aus.") : "", empty > 0 ? T($"In {ChartTime.Long(empty)} ist dein Konto leer, ins Minus geht es nicht.") : "",
                twin.CoalAt >= 0 ? (twin.CoalAt < 60 ? T("Gleich geht Kraftwerken die Kohle aus") : T($"In rund {DealCharts.Left((long)twin.CoalAt * World.TicksPerSecond)} geht Kraftwerken die Kohle aus")) + (twin.CoalAnyway ? T(", auch ohne den Vertrag.") : ".") + T($" Danach sind nur noch {Units.Power(twin.EndKw)} statt {Units.Power(twin.StartKw)} möglich.") : "", // sonst fragt man sich, warum den Häusern Strom fehlt, wo doch jetzt viel frei ist
                !less ? "" : (with == without ? T($"Der Vertrag geht vor. Für die Häuser aller Städte bleiben im Schnitt {Units.Power(twin.HomesKwWithout - twin.HomesKw)} weniger") : T($"Der Vertrag geht vor. Für die Häuser aller Städte bleiben im Schnitt {with} statt {without}")) + (twin.GrowthKw < 0 ? T(", und die Städte wachsen langsamer.") : "."));
        }

        /// <summary>Warum sich ein Angebot nicht liefern lässt. Wer oben viel freie Leistung sieht, muss erfahren, dass sie an anderen Kabeln hängt.</summary>
        static string Missing(World w, City c, Offer o) => Verdict(w, c, o) + "." + (c.Connected && o.FreeKw < o.NeedKw && w.FreeKw - o.FreeKw >= o.NeedKw
            ? o.FreeKw <= 0 ? T($" Im Netz dieser Stadt ist nichts frei, die freien {Units.Power(w.FreeKw)} hängen an anderen Kabeln.") : T($" Im Netz dieser Stadt sind nur {Units.Power(o.FreeKw)} frei, die übrigen {Units.Power(w.FreeKw - o.FreeKw)} hängen an anderen Kabeln.") : "")
            + (o.NeedKw > o.Kw ? T($" Mit dem Kabelverlust brauchst du dafür {Units.Power(o.NeedKw)}.") : "");

        /// <summary>So viel ist frei und bleibt es auch, solange die Minen dafür Kohle bringen.</summary>
        static int Lasts(City c, Offer o) => c.Connected ? Math.Clamp(o.LastsKw, 0, o.FreeKw) : c.NetFreeKw;

        /// <summary>Abends steigt der Bedarf der Häuser. Das sagt der Vertrag vorher.</summary>
        static string Evening(World w, City city, Offer o)
        {
            int more = w.Cities.Sum(c => c.Connected && w.SameNet(c, city) ? Math.Max(0, c.EveningKw - c.DemandKw) : 0);
            int left = Lasts(city, o) - o.NeedKw;
            return more > 0 && left >= 0 && left < more ? T($"Abends brauchen die Häuser {Units.Power(more)} mehr als jetzt, dann wird es knapp.") : "";
        }

        /// <summary>Es zählt nur das Netz dieser Stadt. Fehlt es auf Dauer und in der Flaute, steht der größere Mangel da.</summary>
        internal static string Verdict(World w, City c, Offer o)
        {
            string left = Units.Power(Math.Max(0, Lasts(c, o) - o.NeedKw));
            if (o.Fits) return o.NeedKw > o.Kw ? T($"Reicht jetzt, nach Kabelverlust bleiben {left}") : T($"Reicht jetzt, {left} bleiben übrig");
            if (!c.Connected) return T("Zu dieser Stadt führt noch kein Kabel");
            if (!w.Near<Source>(c)) return T("Ihr Kabel führt zu keinem Kraftwerk");
            bool sun = w.HasSun(c); // dort zählt der ganze Tag, nicht Flaute und Schnitt
            if (sun && w.NightShortKw(c, o) is > 0 and var night) return T($"Nachts fehlen {Units.Power(night)}, Speicher und Module reichen dafür nicht");
            int calm = sun ? 0 : o.CalmShortKw, always = sun ? 0 : Math.Max(0, o.NeedKw - o.LastsKw), now = o.NeedKw - o.FreeKw;
            if (o.DrainKw > 0 && o.DrainKw >= always) return T($"Der Vertrag ist um {Units.Power(o.DrainKw)} zu groß, die Speicher würden danach nie wieder voll");
            bool wind = w.Near<Turbine>(c), still = c.OnWind && !wind && now > 0; // ohne Windrad gibt es keine Flaute, es fehlt einfach Strom
            bool more = !c.OnWind && always > 0 && o.FreeKw - o.LastsKw >= PowerRules.HouseKw; // auch die Kohle fehlt, nicht nur Leistung
            return calm > 0 && calm >= always && !still ? !wind && w.Near<Inverter>(c) ? T($"Nachts fehlen {Units.Power(calm)}, Speicher und Module reichen dafür nicht") // die Sonne hängt nur an denselben Masten
                    : T($"Bei Flaute fehlen {Units.Power(calm)}, der übrige Strom reicht dann nicht")
                : more && now <= 0 ? T($"Auf Dauer fehlen {Units.Power(always)}, die Minen bringen zu wenig Kohle")
                : more ? T($"Auf Dauer fehlen {Units.Power(always)}, Kraftwerke und Kohle reichen dafür nicht")
                : !sun && (!c.OnWind || still) && now > 0 ? T($"{T("Es fehlen")} {Units.Power(now)}", "Mangel")
                : always > 0 ? T($"{T("Auf Dauer fehlen")} {Units.Power(always)}", "Mangel")
                : sun && !o.Calm ? !wind ? T("Die Speicher sind noch zu leer für diese Nacht") : w.StoresTooSmall(c, o) ? T("Für eine Nacht ohne Wind sind die Speicher zu klein") : T("Für eine Nacht ohne Wind sind die Speicher noch zu leer") : o.FreeKw < o.NeedKw ? sun ? T("Gerade ist dafür zu wenig Strom übrig") : T("Gerade weht dafür zu wenig Wind") : T("Hier kommt davon zu wenig an, es fehlen Kabel");
        }

        void ShowRunning(World w, City c, Contract v, bool sure, TwinResult? twin, TwinResult? more, bool busy)
        {
            long days = (w.Tick - v.SignedAt) / World.DayTicks;
            _sub.Text = v.Lacking ? T($"{WhyShort(w, c)}, der Vertrag fällt gerade aus") : days == 0 ? T("Läuft seit heute") : T($"Läuft seit {days} {(days == 1 ? T("Tag") : T("Tagen"))}");
            _sub.AddThemeColorOverride("font_color", v.Lacking ? WarnInk : SoftInk);
            bool most = c.Trust == ContractRules.MaxTrust;
            int need = ContractRules.DaysFor(c.Trust);
            double done = c.TrustDays + (double)(v.CleanTicks % World.DayTicks) / World.DayTicks;
            _dayBox.Visible = true;
            _dayName.Text = most ? T("Bis zum nächsten Bonus") : T("Bis zur nächsten Stufe Vertrauen");
            double part = most ? done - c.TrustDays : done / need;
            _dayValue.Text = T($"{Math.Floor(part * 100):0} %");
            _day.Set(null, (part, new Color("9aa9b2")));
            Worth(twin, busy ? T("Was er bringt, wird gerade gerechnet.") : T("Der Vergleich geht gerade nicht, gleich noch einmal."), "");
            _gain.Visible &= !sure; _parts.Visible &= !sure;
            _note.AddThemeColorOverride("font_color", sure ? WarnInk : SoftInk);
            _risk.Visible = false;
            _note.Text = Units.Together(sure ? T("Kündigst du, sinkt das Vertrauen um eine Stufe, und einen Tag lang gibt es hier kein neues Angebot.") + (v is { ShortTicks: > 0, Failing: false } ? T(" Weil gerade Strom fehlt, kostet es auch die Strafe.") : "")
                : !v.Failing ? Say(Assumed(twin, v.Lacking), Ahead(twin), Grow(w, c, v, more))
                : Say(Assumed(twin, v.Lacking), Ahead(twin), Broke(w, v),
                    c.Trust > 0 ? T("Jeder Ausfall kostet eine Stufe Vertrauen, und der Tag bis zum Bonus beginnt von vorn.") : T("Das Vertrauen ist ganz unten, und der Tag bis zum Bonus beginnt von vorn."),
                    v.Lacking ? T($"Kommen wieder {Units.Power(v.Kw)} an, hören die Strafen auf. Kündigst du, hören sie auch auf, aber einen Tag lang gibt es hier kein neues Angebot.") : ""));
            Buttons(sure ? T("Wirklich kündigen") : T("Kündigen"), true, _cancel, c.Offer is { } e ? T($"Auf {Units.Power(e.Kw)} erweitern") : null, c.Offer is { Fits: true }, _sign);
        }

        /// <summary>Reicht das Geld nicht für die ganze Strafe, sieht ein Ausfall billig aus. Er ist es nicht.</summary>
        static string Broke(World w, Contract v) => w.NextFine(v) is var fine && fine >= v.Fine ? "" : fine < w.Money ? T("Das Geld für ein neues Kraftwerk nimmt dir keine Strafe.") : T("Dein Geld reicht nicht mehr für die ganze Strafe, neue Einnahmen gehen dafür weg.");

        /// <summary>Was das nächste Angebot dieser Stadt bringt, oder wann es kommt.</summary>
        static string Grow(World w, City c, Contract v, TwinResult? more)
        {
            if (c.Offer is not { } o) return c.Trust == ContractRules.MaxTrust ? T("Mehr Vertrauen geht nicht.") : T("Bleibt er ohne Ausfall, steigt das Vertrauen, und die Stadt will mehr.");
            string offer = T($"Die Stadt will jetzt {Units.Power(o.Kw)} statt {Units.Power(v.Kw)} und zahlt dann {o.Price:N0} $ je MWh.");
            if (!o.Fits) return offer + (c.Connected && o.FreeKw < o.NeedKw ? T($" Dafür brauchst du mit Kabelverlust {Units.Power(o.NeedKw)} freie Leistung, gerade {(o.FreeKw <= 0 ? T("ist nichts") : T($"sind nur {Units.Power(o.FreeKw)}"))} frei. Was die Häuser bekommen, zählt nicht als frei.") : " " + Missing(w, c, o));
            return offer + (more is not { Case: TwinCase.More } ? "" : more.End.Gain < 0 ? T($" Das kostet dich in einem Tag rund {DealCharts.About(-more.End.Gain)}.") : T($" Das bringt in einem Tag noch einmal rund {DealCharts.About(more.End.Gain)} mehr."));
        }

        void Buttons(string left, bool leftOn, Action leftClick, string? right, bool rightOn, Action rightClick)
        {
            (_left.Text, _left.Disabled, _leftClick) = (left, !leftOn, leftClick);
            (_right.Text, _right.Disabled, _rightClick, _right.Visible) = (right ?? "", !rightOn, rightClick, right != null);
        }
    }
}
