using System;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

public partial class ContractsWindow
{
    /// <summary>
    /// Der gewählte Vertrag als schmales Blatt Papier: links wer und wie lange, in der Mitte was er bringt, woraus das besteht und höchstens ein Satz zu dem, was gerade klemmt,
    /// rechts die Knöpfe. Preis, Bonus und Strafe stehen in der Zeile darüber. Was immer gilt, steht im Lexikon unter „Verträge“, der Knopf mit dem Buch führt dorthin.
    /// </summary>
    internal sealed partial class Sheet : PanelContainer
    {
        /// <summary>Immer gleich hoch, sonst rückte beim Neurechnen alles darunter. Platz für eine Überschrift und zweimal zwei Zeilen.</summary>
        internal const int Height = 138, Edge = 6;
        readonly Label _title = Clip(Text("", 25, Ink)), _sub = Wrap(Text("", 18, SoftInk, false)), _dayName = Text("", 18, SoftInk, false), _dayValue = Text("", 18, Ink), _gain = Wrap(Text("", 20, Ink)), _parts = Wrap(Text("", 18, SoftInk, false)), _note = Wrap(Text("", 18, Ink, false));
        readonly PowerBar _day = new() { CustomMinimumSize = new Vector2(0, 12), Ground = new("bdb9ab") };
        readonly Control _dayBox;
        readonly HBoxContainer _row = Flat(28);
        readonly Button _left, _right;
        Action _leftClick = () => { }, _rightClick = () => { };
        readonly Action _sign, _cancel, _later;

        public Sheet(Action sign, Action cancel, Action later)
        {
            (_sign, _cancel, _later) = (sign, cancel, later);
            CustomMinimumSize = new Vector2(0, Height);
            AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = Paper, BorderColor = new("a5a194"), BorderWidthBottom = 4, ContentMarginLeft = 24, ContentMarginRight = 20, ContentMarginTop = Edge, ContentMarginBottom = Edge,
                ShadowColor = new Color(0, 0, 0, 0.35f), ShadowSize = 1, ShadowOffset = new Vector2(6, 6),
            });
            var hold = new Control { MouseFilter = MouseFilterEnum.Ignore, ClipContents = true }; // gibt nicht weiter, wie hoch der Text ist
            AddChild(hold); hold.AddChild(_row);
            _row.SetAnchorsPreset(LayoutPreset.FullRect);
            var row = _row;
            var who = Column(2);
            (who.CustomMinimumSize, who.SizeFlagsVertical) = (new Vector2(300, 0), SizeFlags.ShrinkCenter);
            row.AddChild(who);
            who.AddChild(_title); who.AddChild(_sub);
            var day = Column(3);
            who.AddChild(_dayBox = day);
            var line = Flat();
            line.AddChild(Wide(_dayName)); line.AddChild(_dayValue);
            day.AddChild(line); day.AddChild(_day);

            var what = Wide(Column(0));
            what.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(what);
            what.AddChild(_gain); what.AddChild(_parts); what.AddChild(_note);

            var buttons = Column(8); // übereinander, so bleibt mehr Breite für die Sätze
            buttons.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(buttons);
            Button Make() { var b = Hud.MakeButton(new Vector2(204, 50)); buttons.AddChild(b); return b; }
            (_left, _right) = (Make(), Make());
            _left.Pressed += () => _leftClick();
            _right.Pressed += () => _rightClick();
        }

        /// <summary>Passt der Text ins Blatt? Für die Prüfläufe.</summary>
        internal bool Holds => _row.GetCombinedMinimumSize().Y <= Height - 2 * Edge;

        /// <param name="stale">In der Pause umgebaut: Was Angebot und Rechnung sagen, gilt noch für vorher</param>
        public void Show(World w, City c, bool first, bool sure, TwinResult? twin, TwinResult? more, bool busy, bool stale)
        {
            _title.Text = T($"Vertrag: {c.Name}");
            string none = stale ? T("Was er bringt, wird gerechnet, sobald das Spiel wieder läuft.") : busy ? T("Was er bringt, wird gerade gerechnet.") : T("Der Vergleich geht gerade nicht, gleich noch einmal.");
            if (c.Contract is { } v) ShowRunning(w, c, v, sure, twin, more, none); else if (c.Offer is { } o) ShowOffer(w, c, o, first, twin, none, stale);
        }

        /// <summary>Was er in einem Tag bringt und woraus sich das zusammensetzt. Alles aus der Rechnung auf der Kopie, deshalb „rund“.</summary>
        void Worth(TwinResult? twin, string otherwise)
        {
            _gain.AddThemeColorOverride("font_color", twin is { End.Gain: < 0 } ? WarnInk : Ink);
            (_gain.Visible, _parts.Visible) = (true, twin != null);
            if (twin == null) { _gain.Text = Units.Together(otherwise); return; }
            var end = twin.End;
            string day = ChartTime.Long(twin.Seconds);
            bool runs = twin.Case == TwinCase.Runs; // „ohne“ hieße hier auch: nie unterschrieben
            _gain.Text = Units.Together(end.Gain == 0 ? T($"In einem Tag ({day}) macht der Vertrag auf dem Konto keinen Unterschied.")
                : runs ? end.Gain < 0 ? T($"In einem Tag ({day}) hast du rund {DealCharts.About(-end.Gain)} weniger, als wenn du jetzt kündigst.") : T($"In einem Tag ({day}) hast du rund {DealCharts.About(end.Gain)} mehr, als wenn du jetzt kündigst.")
                : end.Gain < 0 ? T($"In einem Tag ({day}) hast du mit Vertrag rund {DealCharts.About(-end.Gain)} weniger als ohne.") : T($"In einem Tag ({day}) hast du mit Vertrag rund {DealCharts.About(end.Gain)} mehr als ohne."));
            long least = Math.Max(1, (Math.Abs(end.Paid) + Math.Abs(end.Bonus) + end.Fines) / 100); // klein gegen das Ganze lenkt nur ab
            var parts = new (string Name, long Money, bool Always)[] { (T("Vertrag"), end.Paid, true), (T("Bonus"), end.Bonus, false), (T("Strafen"), -end.Fines, false), (T("übriger Strom"), end.Net, false), (T("Häuser"), end.Homes, false), (T("andere Verträge"), end.Rest, false) };
            _parts.Text = Units.Together(T($"Rechnung ohne Umbau: {string.Join(", ", parts.Where(p => p.Always || Math.Abs(p.Money) >= least).Select(p => $"{p.Name} {DealCharts.WithSign(p.Money)}"))}."));
        }

        void Note(string text, bool bad = false)
        {
            _note.Visible = text != "";
            _note.Text = Units.Together(text);
            _note.AddThemeColorOverride("font_color", bad ? WarnInk : Ink);
        }
        /// <summary>Höchstens ein Satz, der wichtigste steht vorn.</summary>
        static string First(params string[] sentences) => sentences.FirstOrDefault(s => s != "") ?? "";

        void ShowOffer(World w, City c, Offer o, bool first, TwinResult? twin, string none, bool stale)
        {
            _sub.Text = (first ? T("Dein erster Vertrag.") : T("Neues Angebot.")) + T(" Läuft, bis du kündigst.");
            _sub.AddThemeColorOverride("font_color", SoftInk); // dasselbe Feld zeigt sonst auch Ausfälle, in Warnfarbe
            _dayBox.Visible = false;
            bool can = o.Fits || twin != null || stale;
            Worth(twin, can ? none : T($"Ohne Ausfall zahlt er an einem Tag {World.IncomeAt(o.Kw, o.Price) * DealTwin.DaySeconds / 60:N0} $ und {o.Bonus:N0} $ Bonus."));
            Note(stale ? T("Du hast in der Pause umgebaut. Ob dein Strom dafür reicht, steht erst danach fest.") : can ? First(Fails(w, twin), Empty(w, twin), Coal(w, twin), Homes(twin), Evening(w, c, o)) : Missing(w, c, o));
            Buttons(T("Unterschreiben"), o.Fits, _sign, T("Später"), true, _later);
        }

        // ---- Was die Rechnung kommen sieht ----

        /// <summary>So viele Sekunden sind es noch bis dahin. Die Rechnung ist vielleicht schon eine halbe Minute alt.</summary>
        static long Until(World w, TwinResult twin, int second) => second < 0 ? -1 : second - (w.Tick - twin.Tick) / World.TicksPerSecond;
        static string About(long seconds) => DealCharts.Left(seconds * World.TicksPerSecond);

        static string Fails(World w, TwinResult? twin) => twin != null && Until(w, twin, twin.FailsAt) is > 0 and var s ? T($"Baust du nichts um, fällt er in rund {About(s)} aus.") : "";

        static string Empty(World w, TwinResult? twin) => twin is { End.Fines: > 0 } && Until(w, twin, twin.Points.ToList().FindIndex(p => p.With <= 0)) is > 0 and var s ? T($"In rund {About(s)} ist dein Konto leer, ins Minus geht es nicht.") : "";

        /// <summary>Nur Kraftwerke im Netz dieser Stadt. Sonst fragte man sich, warum den Häusern Strom fehlt, wo doch jetzt viel frei ist.</summary>
        static string Coal(World w, TwinResult? twin)
        {
            if (twin == null || twin.CoalAt < 0) return "";
            string when = Until(w, twin, twin.CoalAt) is >= 60 and var s ? T($"in rund {About(s)}") : T("gleich", "Zeit"), less = Units.Power(twin.EndKw), now = Units.Power(twin.StartKw);
            return twin.CoalAnyway ? T($"Auch ohne den Vertrag geht Kraftwerken {when} die Kohle aus, dann sind hier nur noch {less} statt {now} möglich.") : T($"Mit dem Vertrag geht Kraftwerken {when} die Kohle aus, dann sind hier nur noch {less} statt {now} möglich.");
        }

        /// <summary>Häuser, die für den Vertrag zurückstehen. Alle Städte zusammen.</summary>
        static string Homes(TwinResult? twin)
        {
            int less = twin == null ? 0 : twin.HomesKwWithout - twin.HomesKw;
            return less > (twin?.HomesKwWithout ?? 0) / 100 ? T($"Der Vertrag geht vor, für die Häuser aller Städte bleiben im Schnitt {Units.Power(less)} weniger.") : "";
        }

        /// <summary>Warum sich ein Angebot nicht liefern lässt. Wer oben viel freie Leistung sieht, muss erfahren, dass sie an anderen Kabeln hängt.</summary>
        static string Missing(World w, City c, Offer o)
        {
            if (c.Connected && o.FreeKw < o.NeedKw && w.FreeKw - o.FreeKw >= o.NeedKw)
                return o.FreeKw <= 0 ? T($"Im Netz dieser Stadt ist nichts frei, die freien {Units.Power(w.FreeKw)} hängen an anderen Kabeln.")
                    : T($"Nötig sind {Units.Power(o.NeedKw)}, im Netz dieser Stadt sind nur {Units.Power(o.FreeKw)} frei, der andere freie Strom hängt an anderen Kabeln.");
            string verdict = Verdict(w, c, o);
            return verdict + (o.NeedKw > o.Kw && w.Near<Source>(c) && !verdict.Contains(", ") ? T($", nötig sind mit Kabelverlust {Units.Power(o.NeedKw)}.") : ".");
        }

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

        void ShowRunning(World w, City c, Contract v, bool sure, TwinResult? twin, TwinResult? more, string none)
        {
            long days = (w.Tick - v.SignedAt) / World.DayTicks;
            _sub.Text = v.Lacking ? v.Failing ? T("Fällt gerade aus") : T("Gerade fehlt Strom") : days == 0 ? T("Läuft seit heute") : T($"Läuft seit {days} {(days == 1 ? T("Tag") : T("Tagen"))}");
            _sub.AddThemeColorOverride("font_color", v.Lacking ? WarnInk : SoftInk);
            bool most = c.Trust == ContractRules.MaxTrust;
            int need = ContractRules.DaysFor(c.Trust);
            double done = c.TrustDays + (double)(v.CleanTicks % World.DayTicks) / World.DayTicks;
            _dayBox.Visible = true;
            _dayName.Text = most ? T("Bis zum nächsten Bonus") : T("Bis zu mehr Vertrauen");
            double part = most ? done - c.TrustDays : done / need;
            _dayValue.Text = T($"{Math.Floor(part * 100):0} %");
            _day.Set(null, (part, new Color("9aa9b2")));
            Worth(twin, none);
            _gain.Visible &= !sure; _parts.Visible &= !sure;
            var status = StatusOf(w, c); // während etwas fehlt: die Ursache und die nächste Strafe
            if (sure) Note(T("Kündigst du, sinkt das Vertrauen um eine Stufe, und einen Tag lang gibt es hier kein neues Angebot.") + (v is { ShortTicks: > 0, Failing: false } ? T(" Weil gerade Strom fehlt, kostet es auch die Strafe.") : ""), true);
            else if (w.StandOf(c) != DealStand.Runs) Note(status.Why, status.Bad);
            else Note(First(Fails(w, twin), Empty(w, twin), Coal(w, twin), Grow(w, c, v, more), Homes(twin)));
            Buttons(sure ? T("Wirklich kündigen") : T("Kündigen"), true, _cancel, c.Offer is { } e ? T($"Auf {Units.Power(e.Kw)} erweitern") : null, c.Offer is { Fits: true }, _sign);
        }

        /// <summary>Was das nächste Angebot dieser Stadt bringt oder was ihm fehlt.</summary>
        static string Grow(World w, City c, Contract v, TwinResult? more)
        {
            if (c.Offer is not { } o) return "";
            string big = Units.Power(o.Kw), small = Units.Power(v.Kw);
            if (!o.Fits) return T($"Für {big} statt {small} reicht es noch nicht: {Verdict(w, c, o)}.");
            return more is not { Case: TwinCase.More } ? T($"Die Stadt will jetzt {big} statt {small} und zahlt dann {o.Price:N0} $ je MWh.")
                : more.End.Gain < 0 ? T($"Erweitert auf {big} zu {o.Price:N0} $ je MWh bringt er in einem Tag rund {DealCharts.About(-more.End.Gain)} weniger.") : T($"Erweitert auf {big} zu {o.Price:N0} $ je MWh bringt er in einem Tag rund {DealCharts.About(more.End.Gain)} mehr.");
        }

        void Buttons(string left, bool leftOn, Action leftClick, string? right, bool rightOn, Action rightClick)
        {
            (_left.Text, _left.Disabled, _leftClick) = (left, !leftOn, leftClick);
            (_right.Text, _right.Disabled, _rightClick, _right.Visible) = (right ?? "", !rightOn, rightClick, right != null);
        }
    }
}
