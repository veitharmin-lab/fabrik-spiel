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
        readonly Label _title = Clip(Text("", 25, Ink)), _sub = Wrap(Text("", 17, SoftInk, false)), _dayName = Text("", 16, SoftInk, false), _dayValue = Text("", 16, Ink), _gain = Wrap(Text("", 20, Ink)), _parts = Wrap(Text("", 17, SoftInk, false)), _note = Wrap(Text("", 17, SoftInk, false));
        readonly PowerBar _day = new() { CustomMinimumSize = new Vector2(0, 12) };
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
            what.AddChild(_gain); what.AddChild(_parts); what.AddChild(_note);

            var buttons = Flat(12);
            buttons.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(buttons);
            Button Make() { var b = Hud.MakeButton(new Vector2(196, 56)); buttons.AddChild(b); return b; }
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
            _gain.Text = end.Gain < 0 ? T($"Nach einem Tag hast du mit Vertrag rund {DealCharts.About(-end.Gain)} weniger als ohne.") : T($"Nach einem Tag hast du mit Vertrag rund {DealCharts.About(end.Gain)} mehr als ohne.");
            string text = T($"Der Vertrag zahlt {DealCharts.About(end.Paid)}");
            if (end.Bonus != 0) text += T($", dazu {DealCharts.About(end.Bonus)} Bonus");
            if (end.Fines > 0) text += T($", Strafen kosten {DealCharts.About(end.Fines)}");
            text += ".";
            if (end.Fines > 0 && end.With <= 0) text += T(" Dann ist dein Konto leer.");
            // Klein gegen das Ganze lenkt nur ab
            long least = Math.Max(1, (Math.Abs(end.Paid) + Math.Abs(end.Bonus) + end.Fines) / 100);
            if (end.Net <= -least) text += T($" Übriger Strom bringt {DealCharts.About(-end.Net)} weniger.");
            if (end.Homes <= -least) text += twin.GrowthKw < 0 ? T($" Häuser zahlen {DealCharts.About(-end.Homes)} weniger, die Städte wachsen langsamer.") : T($" Häuser zahlen {DealCharts.About(-end.Homes)} weniger.");
            else if (end.Homes >= least) text += T($" Häuser zahlen {DealCharts.About(end.Homes)} mehr.");
            if (Math.Abs(end.Rest) > least) text += end.Rest < 0 ? T($" Andere Verträge bringen {DealCharts.About(-end.Rest)} weniger.") : T($" Andere Verträge bringen {DealCharts.About(end.Rest)} mehr.");
            _parts.Text = text;
        }

        void ShowOffer(World w, City c, Offer o, bool first, TwinResult? twin, bool busy)
        {
            _sub.Text = first ? T("Dein erster Vertrag") : T("Neues Angebot");
            _sub.AddThemeColorOverride("font_color", SoftInk); // dasselbe Feld zeigt sonst auch Ausfälle, in Warnfarbe
            _dayBox.Visible = false;
            if (o.Fits || twin != null) Worth(twin, busy ? T("Was er bringt, wird gerade gerechnet.") : T("Der Vergleich geht gerade nicht, gleich noch einmal."), "");
            else Worth(null, T($"Ohne Ausfall zahlt er an einem Tag {World.IncomeAt(o.Kw, o.Price) * DealTwin.DaySeconds / 60:N0} $ und {o.Bonus:N0} $ Bonus."), T($"{Verdict(w, c, o)}. Was dir davon mehr bleibt, lässt sich rechnen, sobald dein Strom reicht."));
            _note.AddThemeColorOverride("font_color", SoftInk);
            string need = o.NeedKw > o.Kw && !o.Fits ? T($"Mit dem Kabelverlust brauchst du dafür {Units.Power(o.NeedKw)}.") : "";
            _note.Text = Say(Assumed(twin), Risk(twin), need, twin is { OthersShort: > 0 } ? "" : T("Der Vertrag geht immer vor."), Evening(w, c, o));
            Buttons(T("Unterschreiben"), o.Fits, _sign, T("Später"), true, _later);
        }

        static string Assumed(TwinResult? twin) => twin == null ? "" : T("Gerechnet, falls du nichts umbaust.");
        static string Say(params string[] parts) => string.Join(" ", parts.Where(p => p != ""));
        /// <summary>Was die Rechnung an Gefahren zeigt: ein Ausfall oder andere, denen dann Strom fehlt.</summary>
        static string Risk(TwinResult? twin) => twin == null ? "" : Say(twin.FailsAt >= 0 ? T($"Dann fällt er in {ChartTime.Long(Math.Max(1, twin.FailsAt))} aus.") : "",
            twin.OthersShort > 0 ? T($"Weil er vorgeht, haben andere Kunden {ChartTime.Long(twin.OthersShort)} lang weniger Strom.") : "");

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
            if (o.Fits) return T($"Reicht, {Units.Power(Math.Max(0, Lasts(c, o) - o.NeedKw))} bleiben übrig");
            if (!c.Connected) return T("Zu dieser Stadt führt noch kein Kabel");
            bool sun = w.HasSun(c); // dort zählt der ganze Tag, nicht Flaute und Schnitt
            if (sun && w.NightShortKw(c, o) is > 0 and var night) return T($"Nachts fehlen {Units.Power(night)}, dafür braucht es mehr Speicher, Module oder Kohle");
            int calm = sun ? 0 : o.CalmShortKw, always = sun ? 0 : Math.Max(0, o.NeedKw - o.LastsKw), now = o.NeedKw - o.FreeKw;
            if (o.DrainKw > 0 && o.DrainKw >= always) return T($"Der Vertrag ist um {Units.Power(o.DrainKw)} zu groß, die Speicher würden danach nie wieder voll");
            bool wind = w.Near<Turbine>(c), still = c.OnWind && !wind && now > 0; // ohne Windrad gibt es keine Flaute, es fehlt einfach Strom
            bool more = !c.OnWind && always > 0 && o.FreeKw - o.LastsKw >= PowerRules.HouseKw; // auch die Kohle fehlt, nicht nur Leistung
            return calm > 0 && calm >= always && !still ? !wind && w.Near<Inverter>(c) ? T($"Nachts fehlen {Units.Power(calm)}, dafür braucht es mehr Speicher, Module oder Kohle") // die Sonne hängt nur an denselben Masten
                    : T($"Bei Flaute fehlen {Units.Power(calm)}, dafür braucht es Kohle oder volle Batterien")
                : more && now <= 0 ? T($"Auf Dauer fehlen {Units.Power(always)}, die Minen bringen zu wenig Kohle")
                : more ? T($"Auf Dauer fehlen {Units.Power(always)}, dafür braucht es mehr Kraftwerke und mehr Kohle")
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
            _dayName.Text = most ? T("Heute ohne Ausfall") : need == 1 ? T("Ein Tag ohne Ausfall") : T($"{need} Tage ohne Ausfall");
            double part = most ? done - c.TrustDays : done / need;
            _dayValue.Text = T($"{Math.Floor(part * 100):0} %");
            _day.Set(null, (part, new Color("9aa9b2")));
            Worth(twin, busy ? T("Was er bringt, wird gerade gerechnet.") : T("Der Vergleich geht gerade nicht, gleich noch einmal."), "");
            _gain.Visible &= !sure; _parts.Visible &= !sure;
            _note.AddThemeColorOverride("font_color", sure ? WarnInk : SoftInk);
            _note.Text = sure ? T("Kündigst du, sinkt das Vertrauen um eine Stufe, und einen Tag lang gibt es hier kein neues Angebot.") + (v is { ShortTicks: > 0, Failing: false } ? T(" Weil gerade Strom fehlt, kostet es auch die Strafe.") : "")
                : v.Failing ? Say(Assumed(twin), T("Jeder Ausfall kostet eine Stufe Vertrauen, und der Tag bis zum Bonus beginnt von vorn."), c.Offer == null ? "" : Grow(w, c, v, more))
                : Say(Assumed(twin), Risk(twin), Grow(w, c, v, more));
            Buttons(sure ? T("Wirklich kündigen") : T("Kündigen"), true, _cancel, c.Offer is { } e ? T($"Auf {Units.Power(e.Kw)} erweitern") : null, c.Offer is { Fits: true }, _sign);
        }

        /// <summary>Was das nächste Angebot dieser Stadt bringt, oder wann es kommt.</summary>
        static string Grow(World w, City c, Contract v, TwinResult? more)
        {
            if (c.Offer is not { } o) return c.Trust == ContractRules.MaxTrust ? T("Mehr Vertrauen geht nicht.") : T("Bleibt er ohne Ausfall, steigt das Vertrauen, und die Stadt bietet dir mehr an.");
            string offer = T($"Angebot: {Units.Power(o.Kw)} statt {Units.Power(v.Kw)} für {o.Price:N0} $ je MWh.");
            if (!o.Fits) return offer + " " + Verdict(w, c, o) + ".";
            return offer + (more is not { Case: TwinCase.More } ? "" : more.End.Gain < 0 ? T($" Das kostet dich in einem Tag rund {DealCharts.About(-more.End.Gain)}.") : T($" Das bringt in einem Tag noch einmal rund {DealCharts.About(more.End.Gain)} mehr."));
        }

        void Buttons(string left, bool leftOn, Action leftClick, string? right, bool rightOn, Action rightClick)
        {
            (_left.Text, _left.Disabled, _leftClick) = (left, !leftOn, leftClick);
            (_right.Text, _right.Disabled, _rightClick, _right.Visible) = (right ?? "", !rightOn, rightClick, right != null);
        }
    }
}
