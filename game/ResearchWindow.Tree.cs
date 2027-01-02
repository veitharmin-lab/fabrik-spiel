using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Der Baum selbst: Kästchen, Wege dazwischen und die kleine Karte beim Draufzeigen. Für die Region und für Land, Kontinent und Planet derselbe.
public partial class ResearchWindow
{
    /// <summary>Feld mit Kästchen und Wegen. Der Weg zur gewählten Stufe leuchtet, gestrichelt, soweit er noch fehlt. Arbeiten Labore, wandern Punkte zu ihr.</summary>
    sealed partial class Tree : Control
    {
        const float Groove = 12, Wire = 4, Speed = 110, Gap = 260; // Breiten, dann Einheiten pro Sekunde und Abstand der wandernden Punkte
        readonly List<TechNode> _nodes = [];
        readonly TipCard _tip = new() { Visible = false, ZIndex = 1 };
        int _picked = -1, _hover = -1;
        bool _busy;
        double _time;

        public Tree()
        {
            (CustomMinimumSize, ClipContents, MouseFilter) = (Field, true, MouseFilterEnum.Ignore);
            AddChild(new Paper { Size = Field, MouseFilter = MouseFilterEnum.Ignore, ShowBehindParent = true });
        }

        /// <summary>Ganz zarte Kreuze wie auf Zeichenpapier.</summary>
        sealed partial class Paper : Control
        {
            public override void _Draw()
            {
                var ink = Ground.Lerp(Line, 0.45f);
                for (float x = Middle.X % 59; x < Size.X; x += 59)
                    for (float y = Middle.Y % 59; y < Size.Y; y += 59) { DrawRect(new Rect2(x - 3, y, 7, 1), ink); DrawRect(new Rect2(x, y - 3, 1, 7), ink); }
            }
        }

        /// <param name="before">Davon hängt sie ab, -1 = von nichts</param>
        /// <param name="way">Von dort bis zu ihr, Ecken nur waagerecht und senkrecht. Das letzte Stück endet in der Mitte des Kästchens</param>
        public TechNode Add(int id, int before, Vector2[] way, string name, string picture, Color strip, Action pick, float wide)
        {
            var n = new TechNode(this, id, before, way, name, picture, strip, pick, wide);
            n.Hovered += on => { _hover = on ? id : _hover == id ? -1 : _hover; ShowTip(); QueueRedraw(); };
            _nodes.Add(n);
            return n;
        }
        /// <summary>Erst danach liegt die Karte über allen Kästchen.</summary>
        public void Done() => AddChild(_tip);

        public void Show(int picked, bool busy)
        {
            if (_picked != picked) _time = 0;
            (_picked, _busy) = (picked, busy);
            QueueRedraw();
        }

        TechNode? Of(int id) => _nodes.Find(n => n.Id == id && n.State != TechState.Hidden);
        IEnumerable<TechNode> WayTo(int id) { for (var n = Of(id); n != null; n = Of(n.Before)) yield return n; }

        void ShowTip()
        {
            if (Of(_hover) is not { } n) { _tip.Visible = false; return; }
            _tip.Show(n.State == TechState.Dark ? new(T("Noch unbekannt")) : new(n.Name, n.Price));
            _tip.ResetSize();
            var size = _tip.GetCombinedMinimumSize();
            float right = n.At.X + Node / 2 + 10;
            _tip.Position = new Vector2(right + size.X > Size.X - 4 ? n.At.X - Node / 2 - 10 - size.X : right, Math.Max(4, n.At.Y - Node / 2)).Round();
        }

        public override void _Process(double delta)
        {
            if (!IsVisibleInTree()) return;
            bool moving = false;
            foreach (var n in _nodes) if (n.State == TechState.Done && n.Filled < 1) { n.Filled = Math.Min(1, n.Filled + (float)delta * 2); moving = true; }
            _time += delta;
            if (moving || _busy) QueueRedraw();
            if (_tip.Visible) ShowTip();
        }

        public override void _Draw()
        {
            var shown = _nodes.Where(n => n.State != TechState.Hidden).ToArray();
            foreach (var n in shown) Lay(n.Way, Groove, Hollow);
            foreach (var n in shown) Lay(n.Way, Wire, Line);
            foreach (var n in shown) if (n.State == TechState.Done) Lay(Part(n.Way, n.Filled), Wire, Reached);
            // Was die gewählte Stufe öffnet, dann der Weg zu ihr und der zu der, auf die man zeigt
            foreach (var n in shown) if (n.Before == _picked) Dash(n.Way, Reached);
            foreach (int id in new[] { _picked, _hover })
                foreach (var n in WayTo(id))
                {
                    if (n.State == TechState.Done) Lay(Part(n.Way, n.Filled), Wire, UiTheme.Text); else Dash(n.Way, UiTheme.Text);
                    if (n.Id != _picked) DrawRect(new Rect2(n.At - new Vector2(Node / 2 + 3, Node / 2 + 3), new Vector2(Node + 6, Node + 6)), new Color(UiTheme.Text, 0.55f), false, 2);
                }
            if (!_busy || Of(_picked) is not { State: not TechState.Done } goal) return;
            var all = new List<Vector2>();
            foreach (var n in WayTo(goal.Id).Reverse()) all.AddRange(n.Way);
            float length = Length(all);
            for (float at = (float)(_time * Speed % Gap); at < length; at += Gap)
                for (int i = 0; i < 4; i++) if (at - i * 7 > 0) { var p = Part(all, (at - i * 7) / length)[^1].Round(); DrawRect(new Rect2(p - new Vector2(4, 4), new Vector2(8, 8)), new Color(UiTheme.Text, 1 - i * 0.27f)); }
        }

        static float Length(IReadOnlyList<Vector2> way) { float l = 0; for (int i = 1; i < way.Count; i++) l += way[i].DistanceTo(way[i - 1]); return l; }
        /// <summary>Nur der Anfang davon.</summary>
        static List<Vector2> Part(IReadOnlyList<Vector2> way, float part)
        {
            float left = Length(way) * part; var done = new List<Vector2> { way[0] };
            for (int i = 1; i < way.Count && left > 0; i++)
            {
                float d = way[i].DistanceTo(way[i - 1]);
                if (d == 0) continue;
                done.Add(way[i - 1].Lerp(way[i], Math.Min(1, left / d))); left -= d;
            }
            return done;
        }
        void Lay(IReadOnlyList<Vector2> way, float wide, Color color)
        {
            for (int i = 1; i < way.Count; i++) DrawRect(new Rect2(way[i - 1].Min(way[i]) - new Vector2(wide, wide) / 2, (way[i] - way[i - 1]).Abs() + new Vector2(wide, wide)), color);
        }
        void Dash(IReadOnlyList<Vector2> way, Color color)
        {
            const float on = 10, off = 8;
            float skip = 0;
            for (int i = 1; i < way.Count; i++)
            {
                var (a, b) = (way[i - 1], way[i]); float d = a.DistanceTo(b);
                float at = skip;
                for (; at < d; at += on + off) Lay([a.Lerp(b, at / d), a.Lerp(b, Math.Min(d, at + on) / d)], Wire, color);
                skip = at - d;
            }
        }
    }

    /// <summary>Eine Stufe im Baum: Knopf mit Bild, Name darunter. Unten füllt sich ein Streifen, bis man sie bezahlen kann, dann steht oben ein Punkt wie an den Knöpfen der Leiste. Ist sie erforscht, ist er voll, mit Haken.</summary>
    sealed class TechNode
    {
        public readonly int Id, Before;
        public readonly Vector2[] Way;
        public readonly string Name;
        public Vector2 At => Way[^1];
        public TechState State { get; private set; } = TechState.Hidden;
        /// <summary>So weit ist der Weg zu ihr schon aufgefüllt. Wächst nur, wenn man zusieht.</summary>
        public float Filled = 1;
        /// <summary>Zweite Zeile beim Draufzeigen.</summary>
        public string Price { get; private set; } = "";
        public event Action<bool>? Hovered;

        readonly Button _button;
        readonly TextureRect _image;
        readonly Label _name;
        readonly ColorRect _strip, _hollow, _dot;
        readonly Tick _tick;
        readonly Texture2D _color, _gray, _black;
        readonly Color _kind;
        bool _begun;

        public TechNode(Tree on, int id, int before, Vector2[] way, string name, string picture, Color strip, Action pick, float wide)
        {
            (Id, Before, Way, Name, _kind) = (id, before, way, name, strip);
            _button = Hud.MakeButton(new Vector2(Node, Node));
            (_button.Position, _button.Size, _button.ToggleMode, _button.ThemeTypeVariation) = (At - new Vector2(Node, Node) / 2, new Vector2(Node, Node), true, UiTheme.ToolButton);
            _button.Pressed += pick;
            _button.MouseEntered += () => Hovered?.Invoke(true);
            _button.MouseExited += () => Hovered?.Invoke(false);
            on.AddChild(_button);
            (_color, _gray, _black) = (UiTheme.Picture(picture), UiTheme.Gray(picture), UiTheme.Black(picture));
            _image = PictureIn(_button, _color, Node - 20);
            _button.AddChild(_hollow = new ColorRect { Color = Hollow, Position = new Vector2(8, Node - 9), Size = new Vector2(Node - 16, 4), MouseFilter = MouseFilterEnum.Ignore });
            _button.AddChild(_strip = new ColorRect { Position = new Vector2(8, Node - 9), Size = new Vector2(0, 4), MouseFilter = MouseFilterEnum.Ignore });
            _button.AddChild(_dot = new ColorRect { Color = UiTheme.Text, Position = new Vector2(Node - 16, 8), Size = new Vector2(8, 8), MouseFilter = MouseFilterEnum.Ignore });
            _button.AddChild(_tick = new Tick { Position = new Vector2(Node - 24, 8) });
            if (wide < 150) wide = Math.Max(100, Soft(name).Split(' ', '\u00AD').Max(w => UiTheme.SemiBold.GetStringSize(w, fontSize: 18).X) + 4); // eng nebeneinander: zwei Wörter lieber untereinander, aber keins zerteilt
            _name = Wrap(Text(Soft(name), 18, UiTheme.Text));
            (_name.Size, _name.Position, _name.HorizontalAlignment, _name.VerticalAlignment, _name.MouseFilter) = (new Vector2(wide, 26), At + new Vector2(-wide / 2, Node / 2 + 5), HorizontalAlignment.Center, VerticalAlignment.Top, MouseFilterEnum.Ignore);
            _name.AddThemeConstantOverride("line_spacing", -2);
            on.AddChild(_name);
        }

        /// <param name="paid">So viel davon könnte man schon bezahlen, 0 bis 1</param>
        public void Show(TechState state, bool picked, double paid, string price)
        {
            _button.SetPressedNoSignal(picked);
            Price = price;
            _strip.Size = new Vector2((float)Math.Round((Node - 16) * (state == TechState.Done ? 1 : paid)), 4);
            _dot.Visible = state == TechState.Open && paid >= 1;
            if (state == State && _begun) return;
            bool news = _begun && state == TechState.Done && _button.IsVisibleInTree();
            (_begun, State) = (true, state);
            _button.Visible = state != TechState.Hidden;
            _button.Disabled = state == TechState.Dark; // davon verrät auch ein Klick nichts
            _button.AddThemeStyleboxOverride("normal", UiTheme.Key(state switch { TechState.Done => "knopf_gedrueckt", TechState.Open => "knopf", _ => "knopf_aus" }));
            _button.SelfModulate = state == TechState.Dark ? new Color(0.6f, 0.6f, 0.6f) : Colors.White;
            _image.Texture = state switch { TechState.Dark => _black, TechState.Next => _gray, _ => _color };
            _strip.Visible = _hollow.Visible = state is TechState.Open or TechState.Done;
            _strip.Color = state == TechState.Done ? _kind : new Color(UiTheme.Muted, 0.8f);
            _tick.Visible = state == TechState.Done;
            _name.Visible = state is TechState.Next or TechState.Open or TechState.Done;
            _name.AddThemeColorOverride("font_color", state == TechState.Next ? Off : UiTheme.Text);
            if (!news) return;
            Filled = 0; // die Leitung füllt sich, dann leuchtet das Kästchen kurz auf
            var t = _button.CreateTween();
            t.TweenInterval(0.35); t.TweenProperty(_button, "modulate", new Color(1.5f, 1.5f, 1.45f), 0.12); t.TweenProperty(_button, "modulate", Colors.White, 0.5);
        }
    }

    /// <summary>Haken aus Bildpunkten.</summary>
    sealed partial class Tick : Control
    {
        public Tick() => (MouseFilter, CustomMinimumSize, Size) = (MouseFilterEnum.Ignore, new Vector2(16, 14), new Vector2(16, 14));
        public override void _Draw()
        {
            foreach (var (shift, color) in new[] { (2, Hollow), (0, UiTheme.Text) })
                for (int i = 0; i < 7; i++) DrawRect(new Rect2(i * 2, (i < 3 ? 3 + i : 7 - i) * 2 + shift, 2, 4), color);
        }
    }
}
