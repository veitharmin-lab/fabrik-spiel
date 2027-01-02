using System;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Die Liste im Vertragsfenster: je Stadt eine Zeile, in jeder Spalte dieselbe Angabe. Ganz rechts steht, ob es geht oder warum nicht, und was als Nächstes droht.
public partial class ContractsWindow
{
    /// <summary>Warum kommt der Strom für einen Vertrag nicht an?</summary>
    public static string WhyShort(World w, City c) => !c.Connected ? T("Kein Kabel zur Stadt") : !w.Near<Source>(c) ? w.PossibleKw > 0 ? T("Kabel unterbrochen") : T("Kein Kraftwerk liefert") : w.HasSun(c) && w.SunArc == 0 ? T("Zu wenig Strom in der Nacht") : w.Near<Turbine>(c) && WindRules.IsCalm(w.WindPercent) ? T("Zu wenig Strom in der Flaute") : c.NetFreeKw >= PowerRules.HouseKw ? T("Zu wenig Kabel") : T("Zu wenig Strom");

    /// <summary>Warum hier kein Vertrag zu haben ist.</summary>
    static string Why(World w, City c)
    {
        var group = Factions.Of(Factions.Of(c.Type));
        return !w.Welcome(c) ? T($"{group.Said} {(group.One ? T("will") : T("wollen"))} hier keinen Vertrag mit dir. Woran es liegt, steht unter „Ansehen“.")
            : !c.Offered ? T("Mit dieser Stadt hast du noch keinen Vertrag. Sie meldet sich, wenn andere Städte dir vertrauen.")
            : T($"Du hast hier gekündigt. In {Minutes(c.NoOfferUntil - w.Tick)} macht sie dir ein neues Angebot.");
    }

    /// <summary>Wie es steht, in zwei Zeilen: was ist, und warum oder was daraus folgt.</summary>
    /// <param name="Bad">Es kostet gerade etwas oder gleich</param>
    /// <param name="Quiet">Hier gibt es nichts zu tun</param>
    /// <param name="Good">Man könnte sofort unterschreiben</param>
    internal readonly record struct Status(string What, string Why, bool Bad = false, bool Quiet = false, bool Good = false);

    /// <param name="stale">In der Pause umgebaut: Ob es reicht, hat noch niemand geprüft</param>
    internal static Status StatusOf(World w, City c, bool stale = false)
    {
        var stand = w.StandOf(c);
        if (c.Contract is { } v)
        {
            string fine = T($"{w.NextFine(v):N0} $ Strafe"), missing = Units.Power(v.Kw - v.SuppliedKw);
            bool broke = w.NextFine(v) == 0;
            return stand switch
            {
                DealStand.Slips => new(T($"Es fehlen {missing}"), T($"{WhyShort(w, c)}. In {Seconds(World.TicksToFine(v))} kostet das {fine}."), true),
                DealStand.Fails => new(T($"Ausfall seit {ChartTime.Long(v.ShortTicks / World.TicksPerSecond)}, es fehlen {missing}"), broke ? T($"{WhyShort(w, c)}. Gerade kostet das keine weitere Strafe.") : T($"{WhyShort(w, c)}. In {Seconds(World.TicksToFine(v))} wieder {fine}."), true),
                DealStand.Recovers => new(T("Strom ist wieder da"), v.Failing ? T($"Noch {Seconds(World.TicksToSteady(v))}, dann ist der Ausfall vorbei.") : T("Gerade noch ohne Strafe davongekommen.")),
                _ => new(T("Läuft ohne Ausfall"), c.Offer is { } more ? T($"Bonus in {DealCharts.Left(World.DayTicks - v.CleanTicks % World.DayTicks)}: {v.NextBonus:N0} $. Will jetzt {Units.Power(more.Kw)}.") : T($"Nächster Bonus in {DealCharts.Left(World.DayTicks - v.CleanTicks % World.DayTicks)}: {v.NextBonus:N0} $.")),
            };
        }
        return stand switch
        {
            DealStand.Ready or DealStand.TooMuch or DealStand.NoCable when stale => new(T("Noch nicht geprüft"), T("Du hast in der Pause umgebaut.")),
            DealStand.Ready => new(T("Lieferbar"), Sheet.Verdict(w, c, c.Offer!.Value) + ".", Good: true),
            DealStand.TooMuch or DealStand.NoCable when c.Offer is { } o => new(T("Noch nicht lieferbar"), Sheet.Verdict(w, c, o) + "."),
            DealStand.Unwelcome => new(T("Kein Angebot"), T("Sie wollen dich gerade nicht, siehe „Ansehen“."), Quiet: true),
            DealStand.Waiting => new(T("Kein Angebot"), T($"Du hast gekündigt. Wieder in {Minutes(c.NoOfferUntil - w.Tick)}."), Quiet: true),
            _ => new(T("Kein Vertrag"), !c.Connected ? T("Noch ohne Kabel.") : c.SuppliedKw < c.DemandKw ? T($"{WhyShort(w, c)}, Häuser: {Units.Filled(c.SuppliedKw, c.DemandKw, power: true)}.") : T("Die Häuser kaufen zum normalen Preis."), Quiet: true),
        };
    }

    static string Seconds(int ticks) => T($"{(ticks + World.TicksPerSecond - 1) / World.TicksPerSecond} s");
    /// <summary>In der Zeile steht von einem langen Grund nur der Anfang, der ganze steht im Blatt darunter.</summary>
    static string Short(string why) => why.Length > 52 && why.IndexOf(", ") is > 0 and var at ? why[..at] + "." : why;

    sealed partial class DealRow : PanelContainer
    {
        public const int Height = 54;
        // Breite der Spalten. Die letzte bekommt den Rest
        const int NameWidth = 216, KwWidth = 168, PriceWidth = 136, BonusWidth = 118, FineWidth = 140, TrustWidth = 128;
        static readonly StyleBoxFlat Plain = Box(Line, 0, new(0, 0, 0, 0)), Over = Box(Line, 0, new("28313a")), Chosen = Box(new("d5d3c8"), 2, new("2e3740"));
        static StyleBoxFlat Box(Color border, int side, Color ground) => new() { BgColor = ground, BorderColor = border, BorderWidthBottom = 2, BorderWidthTop = side, BorderWidthLeft = side, BorderWidthRight = side, ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 2, ContentMarginBottom = 2 };

        readonly CityPicture _icon = new() { Landmark = true, CustomMinimumSize = new Vector2(48, 42), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        readonly Label _name = Clip(Text("", 20, UiTheme.Text));
        readonly (Label top, Label under)[] _cells = new (Label, Label)[4];
        readonly Label _what = Clip(Text("", 18, UiTheme.Text)), _why = Clip(Text("", 18, UiTheme.Muted, false));
        readonly TrustBar _trust = new(new("9aa9b2"), new("5d6a75"));
        bool _over, _picked;

        public static Control Head()
        {
            var head = Pad(12, 0, 12, 0);
            head.CustomMinimumSize = new Vector2(0, 26);
            var row = Flat(12);
            head.AddChild(row);
            void Add(string text, int width, bool right)
            {
                var l = Text(text, 18, UiTheme.Muted, false);
                l.CustomMinimumSize = new Vector2(width, 0);
                l.HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                if (width == 0) l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                row.AddChild(l);
            }
            Add(T("Kunde"), NameWidth, false); Add(T("Leistung"), KwWidth, true); Add(T("Preis"), PriceWidth, true); Add(T("Bonus je Tag"), BonusWidth, true); Add(T("Strafe je Minute"), FineWidth, true);
            row.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0), MouseFilter = MouseFilterEnum.Ignore });
            Add(T("Vertrauen"), TrustWidth, false); Add(T("Stand"), 0, false);
            return head;
        }

        public DealRow(Action click)
        {
            CustomMinimumSize = new Vector2(0, Height);
            MouseEntered += () => { _over = true; Paint(); };
            MouseExited += () => { _over = false; Paint(); };
            GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) click(); };
            MouseFilter = MouseFilterEnum.Pass; // das Mausrad geht an die Liste
            var row = Flat(12);
            AddChild(row);
            var first = Flat(12);
            first.CustomMinimumSize = new Vector2(NameWidth, 0);
            first.AddChild(_icon); first.AddChild(Wide(_name));
            row.AddChild(first);
            int[] widths = [KwWidth, PriceWidth, BonusWidth, FineWidth];
            for (int i = 0; i < widths.Length; i++)
            {
                var (top, under) = _cells[i] = (Text("", 19, UiTheme.Text), Text("", 18, UiTheme.Muted, false));
                var cell = Column(-3);
                (cell.CustomMinimumSize, cell.SizeFlagsVertical) = (new Vector2(widths[i], 0), SizeFlags.ShrinkCenter);
                top.HorizontalAlignment = under.HorizontalAlignment = HorizontalAlignment.Right;
                cell.AddChild(top); cell.AddChild(under);
                row.AddChild(cell);
            }
            row.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0), MouseFilter = MouseFilterEnum.Ignore });
            var trust = Flat();
            trust.CustomMinimumSize = new Vector2(TrustWidth, 0);
            trust.AddChild(_trust);
            row.AddChild(trust);
            var end = Wide(Column(-2));
            end.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            end.AddChild(_what); end.AddChild(_why);
            row.AddChild(end);
            Paint();
        }

        void Paint() => AddThemeStyleboxOverride("panel", _picked ? Chosen : _over ? Over : Plain);

        void Cell(int i, string top, string under, Color color)
        {
            (_cells[i].top.Text, _cells[i].under.Text, _cells[i].under.Visible) = (top, under, under != "");
            _cells[i].top.AddThemeColorOverride("font_color", color);
        }

        public void Show(World w, City c, bool picked, bool stale)
        {
            if (_picked != picked) { _picked = picked; Paint(); }
            _icon.Show(w, c);
            _name.Text = c.Name;
            var status = StatusOf(w, c, stale);
            var quiet = status.Quiet && !c.Connected ? Dim : UiTheme.Text; // eine Stadt am Kabel kauft auch ohne Vertrag Strom
            _name.AddThemeColorOverride("font_color", quiet);
            if (c.Contract is { } v)
            {
                Cell(0, Units.Filled(v.SuppliedKw, v.Kw, power: true), T("geliefert"), v.SuppliedKw < v.Kw ? Warning : quiet);
                Cell(1, T($"{v.Price:N0} $ je MWh"), T($"{World.IncomeAt(v.SuppliedKw, v.Price):N0} $ je min"), quiet);
                Cell(2, T($"{v.NextBonus:N0} $"), "", quiet); Cell(3, T($"{v.Fine:N0} $"), "", quiet);
            }
            else if (c.Offer is { } o)
            {
                Cell(0, Units.Power(o.Kw), T("gewünscht"), quiet);
                Cell(1, T($"{o.Price:N0} $ je MWh"), T($"{World.IncomeAt(o.Kw, o.Price):N0} $ je min"), quiet);
                Cell(2, T($"{o.Bonus:N0} $"), "", quiet); Cell(3, T($"{o.Fine:N0} $"), "", quiet);
            }
            else
            {
                Cell(0, Units.Power(c.SuppliedKw), T("ohne Zusage"), quiet);
                Cell(1, T($"{c.Plan.DollarsPerMwh:N0} $ je MWh"), T($"{World.IncomeAt(c.SuppliedKw, c.Plan.DollarsPerMwh):N0} $ je min"), quiet);
                Cell(2, "", "", quiet); Cell(3, "", "", quiet);
            }
            _trust.Visible = c.Offered;
            _trust.Value = c.Trust;
            (_what.Text, _why.Text) = (status.What, Short(status.Why));
            _what.AddThemeColorOverride("font_color", status.Bad ? Warning : status.Good ? Overview.Deal : status.Quiet ? Dim : quiet);
            TooltipText = status.Why; // falls der Platz nicht reicht
        }
    }
}
