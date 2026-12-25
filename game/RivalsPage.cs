using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

public partial class ContractsWindow
{
    /// <summary>Reiter „Konkurrenten“ nach ui/konkurrenten/konkurrenten.md: links wer wie viel versorgt, rechts eine Firma, die eigenen Preise oder die Meldungen.</summary>
    sealed partial class RivalsPage : Control
    {
        const int You = -1, NewsList = -2;
        readonly Func<World> _world;
        int _picked = You;
        Layer? _layer;
        int _boards;
        int _sure; double _sureLeft; // 1 = Kaufen, 2 = Bündnis beenden: Der nächste Klick gilt

        readonly Choice _layers;
        readonly Label _sum = Text("", 24, UiTheme.Text), _exam = Text("", 18, UiTheme.Muted, false);
        readonly MarkBar _whole = new(32, 6);
        readonly VBoxContainer _list;
        readonly List<FirmRow> _rows = new();
        readonly NewsRow _newsRow;
        readonly VBoxContainer _firm = Column(0), _you = Column(0), _news = Column(0);

        public bool ShowsNews => _picked == NewsList;

        public RivalsPage(Func<World> world)
        {
            _world = world;
            var (left, right) = Halves(this);
            left.AddChild(_layers = new Choice(Layers.All.Select(l => l.Name).ToArray(), new Vector2(132, 52), 8, i => { _layer = (Layer)i; if (_picked >= 0) _picked = You; Refresh(false); }));
            _layers.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            left.AddChild(Gap(16));
            var line = Flat();
            line.AddChild(Wide(Text(T("Du und deine Partner"), 20, UiTheme.Text)));
            line.AddChild(_sum);
            left.AddChild(line);
            left.AddChild(Gap(8));
            left.AddChild(_whole);
            left.AddChild(Gap(12));
            left.AddChild(_exam);
            left.AddChild(Gap(14));
            left.AddChild(Rule(Line));
            left.AddChild(Scroll(_list = Column(0)));
            left.AddChild(Gap(8));
            left.AddChild(Rule(Line));
            left.AddChild(_newsRow = new NewsRow(() => Pick(NewsList)));

            foreach (var page in new[] { _firm, _you, _news }) { page.SizeFlagsVertical = SizeFlags.ExpandFill; right.AddChild(page); }
            BuildFirm(); BuildYou(); BuildNews();
        }

        void Pick(int who) { _picked = who; _sure = 0; Refresh(false); }

        public override void _Process(double delta) { if (_sure != 0 && (_sureLeft -= delta) <= 0) _sure = 0; }

        // ---- Links ----

        public void Refresh(bool news)
        {
            var w = _world(); var m = w.Realm.Rivals;
            var open = w.Realm.Boards.Where(b => m.On(b.Spec.Layer).Any()).ToList();
            if (open.Count == 0) return;
            if (_layer is not { } chosen || open.All(b => b.Spec.Layer != chosen) || open.Count != _boards) { _layer = open[^1].Spec.Layer; _picked = _picked == NewsList ? NewsList : You; }
            _boards = open.Count;
            var board = open.First(b => b.Spec.Layer == _layer);
            _layers.Visible = open.Count > 1;
            for (int i = 0; i < Layers.All.Count; i++) _layers[i].Visible = open.Any(b => (int)b.Spec.Layer == i);
            _layers.Picked = (int)board.Spec.Layer;

            // Erst du, dann wer zu dir hält, dann die anderen
            var firms = m.On(board.Spec.Layer).OrderBy(r => r.State switch { RivalState.Owned => 0, RivalState.Partner => 1, _ => 2 }).ThenBy(r => r.Index).ToList();
            if (_picked >= 0 && firms.All(r => r.Index != _picked)) _picked = You;
            int allied = m.AlliedPercent(board), need = m.ExamPercent;
            Say(_sum, T($"{allied} %"));
            _whole.Stack([need / 100.0], firms.Select(r => (m.PercentOf(r, board) / 100.0, RivalsArt.ColorOf(r.Info))).Prepend((m.YourPercent(board) / 100.0, RivalsArt.You)));
            Say(_exam, board.Exam == ExamState.Passed ? T("Diese Ebene hast du geschafft") : allied >= need ? T($"Genug Kunden für die Prüfung, dafür braucht es {need} %") : T($"Ab {need} % darf die Prüfung starten"));
            while (_rows.Count < firms.Count + 1) { var row = new FirmRow(); _rows.Add(row); _list.AddChild(row); }
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].Visible = i <= firms.Count;
                if (i == 0) _rows[i].Show(null, "", m.YourPercent(board), _picked == You, () => Pick(You));
                else if (i <= firms.Count) { var r = firms[i - 1]; _rows[i].Show(r.Info, StateOf(r), m.PercentOf(r, board), _picked == r.Index, () => Pick(r.Index)); }
            }
            _newsRow.Show(_picked == NewsList, news);

            (_firm.Visible, _you.Visible, _news.Visible) = (_picked >= 0, _picked == You, _picked == NewsList);
            if (_picked >= 0) ShowFirm(w, board, m.All[_picked]); else if (_picked == You) ShowYou(w, board); else ShowNews(w);
        }

        static string StateOf(Rival r) => r.State switch { RivalState.Partner => T("Partner"), RivalState.Owned => T("gehört dir"), RivalState.Waiting => T("noch nicht da"), _ => T("Konkurrent") };

        sealed partial class FirmRow : PickRow
        {
            readonly Art _sign = new(64, 64, most: 4);
            readonly Label _name = Clip(Text("", 22, UiTheme.Text)), _word = Text("", 20, UiTheme.Muted, false), _part = Text("", 24, UiTheme.Text);
            public FirmRow() : base(76)
            {
                var row = Flat(20);
                AddChild(row);
                row.AddChild(_sign);
                var words = Wide(Column(0));
                words.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                words.AddChild(_name); words.AddChild(_word);
                row.AddChild(words);
                row.AddChild(_part);
            }
            public void Show(RivalInfo? r, string word, int percent, bool picked, Action click)
            {
                (Click, Picked) = (click, picked);
                _sign.Picture = RivalsArt.Sign(r);
                Say(_name, r?.Name ?? T("Du")); Say(_word, word); Say(_part, T($"{percent} %"));
                _word.Visible = word != "";
            }
        }

        sealed partial class NewsRow : PickRow
        {
            readonly ColorRect _dot = Dot();
            public NewsRow(Action click) : base(60)
            {
                Click = click;
                var row = Flat(18);
                AddChild(row);
                row.AddChild(Text(T("Meldungen"), 22, UiTheme.Text));
                row.AddChild(_dot);
            }
            public void Show(bool picked, bool news) => (Picked, _dot.Visible) = (picked, news);
        }

        // ---- Ein Ort mit Balken und Preis ----

        sealed partial class PlaceRow : VBoxContainer
        {
            readonly Label _name = Clip(Text("", 20, UiTheme.Text)), _none = Text("", 18, UiTheme.Muted, false), _why = Clip(Text("", 18, UiTheme.Muted, false));
            readonly MarkBar _bar = new(20);
            readonly Choice _price;
            readonly HBoxContainer _second = Flat();
            Func<World>? _world; int _place; Layer _layer;

            public PlaceRow()
            {
                AddThemeConstantOverride("separation", 0);
                MouseFilter = MouseFilterEnum.Ignore;
                AddChild(Gap(7));
                var row = Flat(20);
                row.CustomMinimumSize = new Vector2(0, 44);
                AddChild(row);
                _name.CustomMinimumSize = new Vector2(150, 0);
                row.AddChild(_name);
                row.AddChild(Wide(_bar));
                _price = new Choice(RivalRules.PriceNames, new Vector2(102, 44), 6, i => { _world!().Do(CommandType.PlacePrice, _place, i - 1, c: (int)_layer); });
                row.AddChild(_price);
                _none.CustomMinimumSize = new Vector2(318, 0);
                _none.HorizontalAlignment = HorizontalAlignment.Center;
                row.AddChild(_none);
                _second.AddChild(new Control { CustomMinimumSize = new Vector2(170, 0), MouseFilter = MouseFilterEnum.Ignore });
                _second.AddChild(Wide(_why));
                AddChild(_second);
                AddChild(Gap(7));
                AddChild(Rule(Line));
            }

            public void Show(Func<World> world, Board b, Place p, string why)
            {
                (_world, _place, _layer) = (world, p.Index, b.Spec.Layer);
                var m = world().Realm.Rivals;
                Say(_name, p.Name);
                var parts = m.On(_layer).OrderBy(r => r.State == RivalState.Active).ThenBy(r => r.Index).Select(r => (r.ShareAt(_layer, p.Index) / 1000.0, RivalsArt.ColorOf(r.Info)));
                _bar.Stack([], parts.Prepend((m.YourShareAt(b, p) / 1000.0, RivalsArt.You)));
                _price.Visible = p.Connected && !p.Own;
                _price.Picked = m.PriceStepOf(_layer, p.Index) + 1;
                bool still = m.PricesFixed(b); _price.Off = still;
                if (still && _price.Visible && why == "") why = T("In der Prüfung bleibt dein Preis");
                _none.Visible = !_price.Visible;
                Say(_none, p.Own ? T("deine eigene Region") : T("noch ohne deine Leitung"));
                _second.Visible = why != "";
                Say(_why, why);
            }
        }

        static void Fill(List<PlaceRow> rows, VBoxContainer box, Func<World> world, Board b, List<(Place place, string why)> places)
        {
            while (rows.Count < places.Count) { var row = new PlaceRow(); rows.Add(row); box.AddChild(row); }
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].Visible = i < places.Count;
                if (i < places.Count) rows[i].Show(world, b, places[i].place, places[i].why);
            }
        }

        // ---- Rechts: eine Firma ----

        readonly Art _sign = new(96, 96, most: 3), _house = new(160, 132, down: true, most: 1);
        readonly Label _name = Text("", 34, UiTheme.Text), _motto = Wrap(Text("", 18, UiTheme.Muted, false)), _power = Wrap(Text("", 18, UiTheme.Text, false));
        readonly VBoxContainer _bond = Column(0), _placeBox = Column(0);
        readonly Label _bondWord = Text("", 20, UiTheme.Text), _advice = Text("", 18, UiTheme.Muted, false), _pact = Text(T("Bündnis möglich"), 18, UiTheme.Muted, false), _placesHead = Text(T("Orte"), 18, UiTheme.Muted, false), _pricesHead = Text(T("dein Preis"), 18, UiTheme.Muted, false);
        readonly MarkBar _bondBar = new(24, 5);
        readonly List<PlaceRow> _firmPlaces = new();
        readonly HBoxContainer _deals = Flat(28);
        readonly Label _buyText = Wrap(Text("", 18, UiTheme.Muted, false)), _pactText = Wrap(Text("", 18, UiTheme.Muted, false)), _owned = Wrap(Text("", 20, UiTheme.Text, false));
        readonly Button _buy = Hud.MakeButton(new Vector2(0, 58)), _join = Hud.MakeButton(new Vector2(0, 58));

        void BuildFirm()
        {
            var head = Flat(24);
            _firm.AddChild(head);
            head.AddChild(_sign);
            var words = Wide(Column(0));
            words.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            words.AddChild(_name); words.AddChild(_motto); words.AddChild(_power);
            head.AddChild(words);
            head.AddChild(_house);
            _firm.AddChild(Gap(14));

            _firm.AddChild(_bond);
            var line = Flat();
            line.AddChild(Wide(Text(T("Verhältnis zu dir"), 20, UiTheme.Text)));
            line.AddChild(_bondWord);
            _bond.AddChild(line);
            _bond.AddChild(Gap(6));
            _bond.AddChild(_bondBar);
            var under = new Control { CustomMinimumSize = new Vector2(0, 34), MouseFilter = MouseFilterEnum.Ignore };
            under.AddChild(_advice); under.AddChild(_pact);
            _advice.Position = new Vector2(0, 8);
            under.Resized += () => _pact.Position = new Vector2(Mathf.Round(under.Size.X * (RivalRules.PartnerFrom + 100) / 200f - _pact.GetCombinedMinimumSize().X / 2), 8);
            _bond.AddChild(under);

            var titles = Flat();
            titles.AddChild(Wide(_placesHead));
            _pricesHead.CustomMinimumSize = new Vector2(318, 0);
            _pricesHead.HorizontalAlignment = HorizontalAlignment.Center;
            titles.AddChild(_pricesHead);
            _firm.AddChild(Gap(8));
            _firm.AddChild(titles);
            _firm.AddChild(Gap(4));
            _firm.AddChild(Rule(Line));
            _firm.AddChild(Scroll(_placeBox));
            _firm.AddChild(Gap(10));
            _firm.AddChild(Rule(Line));
            _firm.AddChild(Gap(14));
            _firm.AddChild(_owned);
            _firm.AddChild(_deals);
            foreach (var (title, text, button, click) in new[] { (T("Kaufen"), _buyText, _buy, (Action)Buy), (T("Bündnis"), _pactText, _join, Join) })
            {
                var box = Wide(Column(0));
                box.SizeFlagsStretchRatio = 1;
                box.AddChild(Text(title, 20, UiTheme.Text));
                text.CustomMinimumSize = new Vector2(0, 52);
                text.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                box.AddChild(text);
                box.AddChild(Gap(8));
                button.ClipText = true;
                button.Pressed += click;
                box.AddChild(button);
                _deals.AddChild(box);
            }
        }

        bool Sure(int what) { if (_sure == what) { _sure = 0; return true; } (_sure, _sureLeft) = (what, 3); return false; }
        void Buy() { if (Sure(1)) _world().Do(CommandType.BuyRival, _picked); Refresh(false); }
        void Join()
        {
            bool on = _world().Realm.Rivals.All[_picked].State != RivalState.Partner;
            if (on || Sure(2)) { if (_world().Do(CommandType.Partner, _picked, on ? 1 : 0) != 0 && !on) _endedAt = _world().Tick; } // das weiß man selbst
            Refresh(false);
        }

        void ShowFirm(World w, Board b, Rival r)
        {
            var m = w.Realm.Rivals; var l = b.Spec.Layer; var info = r.Info;
            var house = RivalsArt.House(info);
            _sign.Picture = RivalsArt.Sign(info);
            (_house.Picture, _house.Visible) = (house, house != null);
            Say(_name, info.Name); Say(_motto, info.Motto); Say(_power, RivalsArt.PowerText(info));

            bool owned = r.State == RivalState.Owned;
            _bond.Visible = !owned;
            Say(_bondWord, r.Relation switch { >= RivalRules.PartnerFrom => T("gut"), >= 10 => T("freundlich"), > -10 => T("neutral"), > -35 => T("angespannt"), _ => T("feindlich") });
            double at = (r.Relation + 100) / 200.0;
            _bondBar.Set([(RivalRules.PartnerFrom + 100) / 200.0], (Math.Min(0.5, at), Math.Max(0.5, at), Bar));
            Say(_advice, b != w.Realm.Top ? "" : r.Relation >= RivalRules.PartnerFrom ? T("Günstige Preise verderben es") : T("Teure Preise verbessern es"));

            var places = new List<(Place, string)>();
            foreach (var p in b.Places.Where(p => r.ShareAt(l, p.Index) > 0).OrderByDescending(p => r.ShareAt(l, p.Index))) places.Add((p, owned ? "" : Why(m, b, p, r)));
            if (r.Target >= 0 && r.Target < b.Places.Count && l == b.Spec.Layer && w.Realm.Top == b && places.All(p => p.Item1.Index != r.Target)) places.Add((b.Places[r.Target], b.Exam is ExamState.Coming or ExamState.Running ? T("Wartet deine Prüfung ab") : Coming((r.EnterAt - w.Tick) / World.TicksPerSecond)));
            Say(_placesHead, places.Count > 0 ? T("Orte") : T("Zurzeit keine Orte")); _pricesHead.Visible = places.Count > 0;
            Fill(_firmPlaces, _placeBox, _world, b, places);

            _owned.Visible = owned; _deals.Visible = !owned;
            Say(_owned, T($"Diese Firma gehört dir. {info.PerkText}, und ihre Orte zählen für dich."));
            var no = m.WhyNotBuy(r);
            long price = m.PriceOf(r);
            Say(_buyText, info.Sells ? T($"{info.PerkText}, für immer. Ihre Orte gehören dann dir.") : T("Diese Firma kann niemand kaufen."));
            _buy.Disabled = no != DealLimit.None;
            _buy.Text = no == DealLimit.None ? _sure == 1 ? T("Wirklich kaufen?") : T($"Kaufen für {BoardText.Money(price)}") : no == DealLimit.Money ? T($"{BoardText.Money(price)}, dir fehlen {BoardText.Money(price - w.Money)}") : Reason(no, r, m.HighestOf(r) is { } high && high != l ? high : null);

            bool partner = r.State == RivalState.Partner;
            no = partner ? m.WhyNotEnd(r) : m.WhyNotPartner(r);
            Say(_pactText, T($"{info.PartnerText}. Ihr Anteil zählt für die Prüfung mit."));
            _join.Disabled = no != DealLimit.None;
            _join.Text = no != DealLimit.None ? Reason(no, r) : partner ? _sure == 2 ? T("Wirklich beenden?") : T("Bündnis beenden") : T("Bündnis schließen");
        }

        /// <summary>Volle Minuten, damit die Zeile nicht jede Sekunde zappelt.</summary>
        static string Coming(long seconds) => seconds > 60 ? T($"Will in {(seconds + 59) / 60} min hierher") : T("Kommt gleich hierher");

        /// <param name="other">Verhandelt wird auf einer anderen Ebene als der gezeigten</param>
        static string Reason(DealLimit no, Rival r, Layer? other = null) => no switch
        {
            DealLimit.NeverSells => T("Verkauft nie"),
            DealLimit.TooSmall => T($"Erst ab {RivalRules.BuyFrom} % {On(other)}"),
            DealLimit.Unproven => T("Erst ein paar Minuten beliefern"),
            DealLimit.NotTwice => other == null ? T("Du musst doppelt so groß sein") : T($"Erst doppelt so groß {On(other)}"),
            DealLimit.StillStrong => T($"Erst wenn sie {(other == null ? "" : $"{On(other)} ")}unter {r.Info.SellsBelow} % fällt"),
            DealLimit.Asks => Factions.Of(r.Info.Asks!.Value.Faction) is var f ? T($"{f.Said} {(f.One ? T("muss") : T("müssen"))} dir vertrauen") : "",
            DealLimit.Relation => T("Erst bei besserem Verhältnis"),
            DealLimit.OnePartner => T("Du hast schon einen Partner"),
            DealLimit.Exam => T("Nicht während der Prüfung"),
            _ => T("Nur auf der neuesten Ebene"),
        };

        static string On(Layer? l) => l switch { null => T("auf dieser Ebene"), Layer.Country => T("im Land"), Layer.Continent => T("auf dem Kontinent"), _ => T("auf dem Planeten") };

        /// <summary>Warum führt sie hier? Höchstens die zwei größten Unterschiede.</summary>
        static string Why(Rivals m, Board b, Place p, Rival r)
        {
            if (p.Own) return T("Weicht deiner Region");
            if (!p.Connected || m.LeaderAt(b, p) != r) return "";
            var (you, they) = (m.YourBid(b, p), m.BidOf(r, b, p));
            if (r.State == RivalState.Partner) return b.Exam == ExamState.Passed ? "" : T("Zählt für die Prüfung mit");
            var why = new (int more, string text)[]
            {
                (they.Fight - you.Fight, T("macht Kampfpreise")), (they.Price - you.Price, T("billiger als du")), (they.Opinion - you.Opinion, T("beliebter als du")),
                (they.Habit - you.Habit, you.Habit < 0 ? T("bei dir war es dunkel") : T("gilt als verlässlich")), (they.Home - you.Home, T("dort zu Hause")),
            }.Where(x => x.more >= 4).OrderByDescending(x => x.more).Take(2).Select(x => x.text).ToList();
            if (you.Sum > they.Sum)
            {
                // Aufholen kann nur, wer neue Kunden auch versorgen könnte. In der Prüfung steht der Markt still
                if (b.Exam is ExamState.Coming or ExamState.Running) return why.Count == 0 ? T("Noch vorn") : T($"Noch vorn: {string.Join(", ", why)}");
                if (!Rivals.CanServe(p)) return p.Limit switch
                {
                    PlaceLimit.FullLine => T("Noch vorn. Für neue Kunden ist deine Leitung zu voll"),
                    PlaceLimit.Evening => T("Noch vorn. Neue Kunden kommen erst mit mehr Strom am Abend"),
                    _ => T("Noch vorn. Neue Kunden kommen erst, wenn dein Strom reicht"),
                };
                return why.Count == 0 ? T("Noch vorn, aber du holst auf") : T($"Noch vorn: {string.Join(", ", why)}. Du holst auf");
            }
            return why.Count == 0 ? T("War zuerst da") : T($"Führt hier: {string.Join(", ", why)}");
        }

        // ---- Rechts: du ----

        readonly List<PlaceRow> _yourPlaces = new();
        readonly VBoxContainer _yourBox = Column(0);
        readonly Label _tradeText = Text("", 18, UiTheme.Muted, false);
        Choice _trade = null!;

        void BuildYou()
        {
            var head = Flat(24);
            _you.AddChild(head);
            head.AddChild(new Art(96, 96, most: 6) { Picture = RivalsArt.Sign(null) });
            var words = Wide(Column(4));
            words.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            words.AddChild(Text(T("Deine Preise"), 34, UiTheme.Text));
            words.AddChild(Wrap(Text(T("Günstig bringt Kunden und lässt Orte schneller wachsen. Teuer bringt mehr Geld."), 20, UiTheme.Muted, false)));
            head.AddChild(words);
            _you.AddChild(Gap(24));
            _you.AddChild(Rule(Line));
            _you.AddChild(Scroll(_yourBox));
            _you.AddChild(Gap(10));
            _you.AddChild(Rule(Line));
            _you.AddChild(Gap(14));
            var row = Flat(20);
            _you.AddChild(row);
            var texts = Wide(Column(0));
            texts.AddChild(Text(T("Bei Ausfall Strom von anderen kaufen"), 20, UiTheme.Text));
            texts.AddChild(_tradeText);
            row.AddChild(texts);
            row.AddChild(_trade = new Choice([T("An"), T("Aus")], new Vector2(88, 48), 8, i => { _world().Do(CommandType.Trade, 1 - i); Refresh(false); }));
        }

        void ShowYou(World w, Board b)
        {
            var m = w.Realm.Rivals;
            Fill(_yourPlaces, _yourBox, _world, b, b.Places.Where(p => !p.IsHome).OrderByDescending(p => p.Connected && !p.Own).ThenBy(p => p.Index).Select(p => (p, "")).ToList());
            _trade.Picked = m.Trades ? 0 : 1;
            bool partner = m.On(b.Spec.Layer).Any(r => r.State == RivalState.Partner);
            Say(_tradeText, T($"Höchstens {RivalRules.BridgeSeconds / 60} Minuten je Ort, zum doppelten Preis{(partner ? T(", beim Partner ein Viertel teurer") : "")}"));
        }

        // ---- Rechts: Meldungen ----

        readonly List<(HBoxContainer row, Label when, Art sign, Label text)> _lines = new();

        void BuildNews()
        {
            _news.AddChild(Text(T("Meldungen"), 34, UiTheme.Text));
            _news.AddChild(Gap(16));
            _news.AddChild(Rule(Line));
            for (int i = 0; i < Rivals.NewsKept; i++)
            {
                var row = Flat(20);
                row.CustomMinimumSize = new Vector2(0, 50);
                var when = Text("", 18, UiTheme.Muted, false);
                when.CustomMinimumSize = new Vector2(110, 0);
                var sign = new Art(32, 32, most: 2);
                var text = Wide(Wrap(Text("", 20, UiTheme.Text, false)));
                row.AddChild(when); row.AddChild(sign); row.AddChild(text);
                _news.AddChild(row);
                _lines.Add((row, when, sign, text));
            }
        }

        void ShowNews(World w)
        {
            var m = w.Realm.Rivals; var news = m.News.Reverse().ToList();
            for (int i = 0; i < _lines.Count; i++)
            {
                var (row, when, sign, text) = _lines[i];
                row.Visible = i < news.Count;
                if (i >= news.Count) continue;
                var n = news[i];
                long minutes = (w.Tick - n.Tick) / (60 * World.TicksPerSecond);
                Say(when, minutes == 0 ? T("gerade eben") : T($"vor {minutes} min"));
                Say(text, m.TextOf(n));
                sign.Picture = n.Faction >= 0 ? RivalsArt.Tiny(Factions.All[n.Faction]) : RivalsArt.Sign(n.Kind == NewsKind.YouLead || n.Firm < 0 ? null : m.All[n.Firm].Info);
            }
        }
    }
}
