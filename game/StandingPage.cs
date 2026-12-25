using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

public partial class ContractsWindow
{
    /// <summary>Reiter „Ansehen“ nach ui/vertraege/vertraege.md: links die Gruppen, rechts was die gewählte denkt, warum, und die Kampagne.</summary>
    sealed partial class StandingPage : Control
    {
        readonly Func<World> _world;
        Faction _picked;
        readonly VBoxContainer _list;
        readonly Dictionary<Faction, GroupRow> _rows = new();
        readonly Art _picture = new(300, 236, down: true, most: 2);
        readonly Label _name = Text("", 34, UiTheme.Text), _want = Wrap(Text("", 20, UiTheme.Muted, false));
        readonly MarkBar _bar = new(28, 6);
        readonly Marks _marks = new();
        readonly ReasonRow[] _reasons = new ReasonRow[5];
        readonly Label _trend = Wrap(Text("", 20, UiTheme.Text, false)), _cost = Text("", 24, UiTheme.Text), _note = Wrap(Text("", 18, UiTheme.Muted, false));
        readonly Choice _levels;

        public StandingPage(Func<World> world)
        {
            _world = world;
            var (left, right) = Halves(this);
            left.AddChild(Rule(Line));
            left.AddChild(Scroll(_list = Column(0)));

            var head = Flat(40);
            right.AddChild(head);
            head.AddChild(_picture);
            var words = Wide(Column(4));
            words.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            words.AddChild(_name); words.AddChild(_want);
            head.AddChild(words);
            right.AddChild(Gap(14));
            right.AddChild(_bar);
            right.AddChild(Gap(8));
            right.AddChild(_marks);
            right.AddChild(Gap(12));
            right.AddChild(Rule(Line));
            for (int i = 0; i < _reasons.Length; i++) right.AddChild(_reasons[i] = new ReasonRow());
            right.AddChild(Gap(12));
            right.AddChild(_trend);
            right.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

            var line = Flat();
            line.AddChild(Wide(Text(T("Image-Kampagne"), 20, UiTheme.Text)));
            line.AddChild(_cost);
            right.AddChild(line);
            right.AddChild(Gap(8));
            right.AddChild(_levels = new Choice(StandingRules.LevelNames, new Vector2(0, 60), 10, i => { _world().Do(CommandType.Campaign, (int)_picked, i); Refresh(); }));
            right.AddChild(Gap(8));
            right.AddChild(_note);
        }

        public void Refresh()
        {
            var w = _world(); var s = w.Realm.Standing;
            if (!s.Exists(_picked)) _picked = Faction.Towns;
            foreach (var f in Factions.All)
            {
                bool here = s.Exists(f.Faction);
                if (here && !_rows.ContainsKey(f.Faction)) _list.AddChild(_rows[f.Faction] = new GroupRow(f, () => { _picked = f.Faction; Refresh(); }));
                if (_rows.TryGetValue(f.Faction, out var row)) { row.Visible = here; if (here) row.Show(s, f.Faction == _picked); }
            }
            Show(w, s, Factions.Of(_picked));
        }

        static double Along(int opinion) => (opinion + 100) / 200.0;

        void Show(World w, Standing s, FactionInfo f)
        {
            int opinion = s.OpinionOf(f.Faction), level = s.LevelOf(f.Faction), lift = s.IsPaused(f.Faction) ? 0 : s.LiftOf(f.Faction, level), goal = Math.Clamp(s.Natural(f.Faction) + lift, -100, 100);
            _picture.Picture = RivalsArt.Picture(f, true) ?? RivalsArt.Picture(f, false);
            Say(_name, f.Name);
            Say(_want, f.Want);
            double now = Along(opinion), then = Math.Abs(goal - opinion) > 2 ? Along(goal) : now; // blass: wohin es sich gerade bewegt
            var faint = Bar.Darkened(0.5f);
            _bar.Set(f.Always ? [Along(StandingRules.Loyal)] : [Along(StandingRules.Access), Along(StandingRules.Loyal)], then >= now ? [(0, now, Bar), (now, then, faint)] : [(0, then, Bar), (then, now, faint)]);
            _marks.Show(f, s, w.Realm.Top != null);

            var why = s.Why(f.Faction).Select(r => (Text: Factions.TextOf(r.Reason, s.Deeds[r.Reason]), r.Points)).ToList();
            if (Math.Abs(f.Base) >= 10) why.Add((f.Base > 0 ? T("Von Haus aus freundlich") : T("Von Haus aus misstrauisch"), f.Base));
            why = why.OrderByDescending(r => Math.Abs(r.Points)).Take(_reasons.Length - 1).ToList();
            if (lift > 0) why.Add((T("Image-Kampagne"), lift));
            for (int i = 0; i < _reasons.Length; i++) _reasons[i].Show(i < why.Count ? why[i] : null);

            long shut = s.ShutFor(f.Faction);
            bool hot = s.IsHot(f.Faction);
            Say(_trend, hot ? T("Eine Zeitung stellt Fragen zu deiner Werbung. Mit einer kleineren Kampagne beruhigt es sich wieder.")
                : why.Count == 0 && Math.Abs(goal - opinion) <= 2 ? T("Du bist hier noch niemandem aufgefallen.")
                : goal > opinion + 2 ? T("Dein Ansehen steigt langsam.") : goal < opinion - 2 ? T("Dein Ansehen sinkt langsam.") : T("Dein Ansehen hält sich."));
            Tint(_trend, hot ? Warning : UiTheme.Text);

            long cost = s.CostOf(f.Faction, level), income = Income(w);
            Say(_cost, level == 0 ? T("kostet nichts") : T($"{BoardText.Money(cost)} pro Minute"));
            _levels.Picked = level; int top = 0;
            for (int i = 0; i < StandingRules.Lift.Length; i++)
            {
                long price = s.CostOf(f.Faction, i);
                bool more = i == 0 || i == level || s.LiftOf(f.Faction, i) > s.LiftOf(f.Faction, i - 1); // eine größere, die nicht mehr hebt, braucht keiner
                _levels[i].Disabled = !more || i > 0 && shut > 0;
                if (more) top = i;
                _levels[i].Text = i == 0 || price == 0 || !more ? StandingRules.LevelNames[i] : $"{StandingRules.LevelNames[i]}, {BoardText.Money(price)}";
            }
            bool coal = f.PointsFor(Reason.Coal) < StandingRules.Access && s.Deeds[Reason.Coal] >= 15;
            string enough = top < StandingRules.Lift.Length - 1 ? T(" Eine größere hebt es gerade nicht weiter.") : ""; // warum die übrigen Knöpfe grau sind
            Say(_note, shut > 0 ? T($"Nach dem Skandal glaubt dir hier niemand mehr. In {BoardText.Time(Math.Ceiling(shut / (60.0 * World.TicksPerSecond)) * 60)} kannst du es wieder versuchen.")
                : s.IsPaused(f.Faction) ? T("Dafür reicht dein Geld gerade nicht, die Kampagne ruht.")
                : s.LiftOf(f.Faction, StandingRules.Lift.Length - 1) == 0 ? T("Hier brauchst du gerade keine.")
                : level == 0 ? T("Hebt das Ansehen, solange sie läuft. Danach sinkt es wieder.") + enough
                : $"{(income > 0 && cost * 100 / income is >= 1 and var part ? T($"Das sind {part} % deiner Einnahmen.") : T("Das fällt kaum auf."))}{(coal ? T(" Mit mehr Kohle wird es teurer.") : "")}{enough}");
            Tint(_note, s.IsPaused(f.Faction) ? Warning : UiTheme.Muted);
        }

        /// <summary>Alles, was je Minute hereinkommt, aus allen Ebenen.</summary>
        static long Income(World w) => w.IncomePerMinute + w.Regions.IncomePerMinute + w.Realm.Boards.Sum(b => b.IncomePerMinute);

        sealed partial class GroupRow : PickRow
        {
            readonly FactionInfo _info;
            readonly Art _picture = new(136, 104, down: true, most: 2);
            readonly Label _name = Text("", 22, UiTheme.Text), _word = Clip(Text("", 18, UiTheme.Muted, false)), _side = Text("", 18, UiTheme.Muted, false);
            readonly MarkBar _bar = new(18);

            public GroupRow(FactionInfo f, Action click) : base(116)
            {
                (_info, Click) = (f, click);
                var row = Flat(20);
                AddChild(row);
                row.AddChild(_picture);
                var words = Wide(Column(2));
                words.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                row.AddChild(words);
                words.AddChild(_name);
                var line = Flat(12);
                line.AddChild(Wide(_word)); line.AddChild(_side);
                words.AddChild(line);
                words.AddChild(Gap(4));
                words.AddChild(_bar);
                _name.Text = f.Name;
            }

            public void Show(Standing s, bool picked)
            {
                Picked = picked;
                _picture.Picture = RivalsArt.Picture(_info, false);
                int opinion = s.OpinionOf(_info.Faction);
                Say(_word, _info.Word(opinion));
                bool hot = s.IsHot(_info.Faction);
                Say(_side, hot ? T("Zeitung fragt nach") : s.ShutFor(_info.Faction) > 0 ? T("Skandal") : s.IsPaused(_info.Faction) ? T("Kampagne ruht") : s.LevelOf(_info.Faction) > 0 ? T("Kampagne läuft") : "");
                Tint(_side, hot || s.IsPaused(_info.Faction) ? Warning : UiTheme.Muted);
                _bar.Set([Along(_info.Always ? StandingRules.Loyal : StandingRules.Access)], (0, Along(opinion), Bar));
            }
        }

        /// <summary>Ein Grund: links in Worten, rechts wie stark. Genaue Punkte erst beim Draufzeigen.</summary>
        sealed partial class ReasonRow : VBoxContainer
        {
            readonly Label _text = Clip(Text("", 20, UiTheme.Muted, false)), _how = Text("", 20, UiTheme.Text);
            string _much = "", _points = "";
            bool _over;
            public ReasonRow()
            {
                AddThemeConstantOverride("separation", 0);
                MouseFilter = MouseFilterEnum.Pass;
                MouseEntered += () => { _over = true; Say(_how, _points); };
                MouseExited += () => { _over = false; Say(_how, _much); };
                var row = Flat(20);
                row.CustomMinimumSize = new Vector2(0, 36);
                row.AddChild(Wide(_text)); row.AddChild(_how);
                AddChild(row);
                AddChild(Rule(Line));
            }
            public void Show((string Text, int Points)? reason)
            {
                Visible = reason != null;
                if (reason is not { } r) return;
                Say(_text, r.Text);
                string much = Math.Abs(r.Points) >= 35 ? T("stark") : Math.Abs(r.Points) >= 15 ? "" : T("leicht");
                _much = (r.Points > 0 ? T($"hebt {much}") : much == "" ? T("zieht runter") : T($"zieht {much} runter")).TrimEnd();
                _points = $"{r.Points:+0;-0} {Low(Math.Abs(r.Points) == 1 ? T("Punkt") : T("Punkte"))}";
                Say(_how, _over ? _points : _much);
            }
        }

        /// <summary>Unter dem Balken: was es ab den beiden Strichen gibt. Der erste Text steht links von seinem Strich, der zweite rechts.</summary>
        sealed partial class Marks : Control
        {
            readonly Label[] _titles = [Text("", 18, UiTheme.Text), Text("", 18, UiTheme.Text)], _texts = [Text("", 18, UiTheme.Muted, false), Text("", 18, UiTheme.Muted, false)];
            public Marks() { CustomMinimumSize = new Vector2(0, 50); MouseFilter = MouseFilterEnum.Ignore; foreach (var l in _titles.Concat(_texts)) AddChild(l); }
            public void Show(FactionInfo f, Standing s, bool boards)
            {
                bool open = s.IsOpen(f.Faction), loyal = s.IsLoyal(f.Faction);
                Set(0, StandingRules.Access, f.Always ? "" : f.Cities != null ? T("Verträge") : T("Halber Vorteil"), f.Always ? "" : f.Cities != null ? T($"mit {f.Cities}") : f.HalfText, open);
                // Die Vorteile gelten für die Karten ab dem Land. Vorher zählen nur die Verträge
                if (!boards) Set(1, StandingRules.Loyal, T("Treue Kunden"), f.Always ? T("zahlen etwas mehr") : T($"zahlen bis {StandingRules.LoyalPricePercent} % mehr"), loyal);
                else Set(1, StandingRules.Loyal, f.Cities != null ? T("Treue Kunden zahlen mehr") : T("Ganzer Vorteil"), f.PerkText, loyal);
            }
            void Set(int i, int opinion, string title, string text, bool reached)
            {
                Say(_titles[i], title); Say(_texts[i], text);
                Tint(_titles[i], reached ? UiTheme.Text : Dim); Tint(_texts[i], reached ? UiTheme.Muted : Dim);
                float x = 4 + (float)Along(opinion) * (Size.X - 8);
                foreach (var (l, y) in new[] { (_titles[i], 0), (_texts[i], 24) })
                {
                    float width = l.GetCombinedMinimumSize().X;
                    l.Size = l.GetCombinedMinimumSize();
                    l.Position = new Vector2(Mathf.Round(i == 0 ? x + 2 - width : Math.Min(x - 2, Size.X - width)), y);
                }
            }
        }
    }
}
