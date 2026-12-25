using System;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Der Wechsel in eine andere Region: Dort gilt eine andere Welt, deshalb entsteht alles neu, was sie zeigt.
public partial class Main
{
    TravelCover? _cover;
    /// <summary>Gerade unterwegs, dabei steht alles still.</summary>
    internal bool Traveling => _cover != null;
    internal Hud Hud => _hud;

    /// <summary>Ab jetzt spielt man in dieser Welt weiter.</summary>
    internal void Enter(World world)
    {
        foreach (var old in new Node?[] { _hud, _region, _view, _camera }) if (old != null) { RemoveChild(old); old.QueueFree(); }
        _region = null;
        (Tool, Held, _markFrom, _lastRemoved) = (Tool.None, null, null, null);
        _building = _removing = _mining = false;
        (_flyTo, _zoomAt, _zoomGoal, _look, _accumulator) = (null, null, HomeZoom, Vector2.Zero, 0);
        SetUp(world);
    }

    /// <summary>Reist in eine andere Region. Hinter dem Vorhang wird die alte eingepackt und die neue aufgebaut.</summary>
    internal async void Travel(int place)
    {
        if (_blocked || Traveling || !Sim.Regions.CanTravel(place)) return;
        var site = Sim.Realm.MapOf(Layer.Country).Places[place];
        AddChild(_cover = new TravelCover { Place = site.Title, About = site.Climate.Name() });
        try
        {
            await _cover.Close();
            var sim = Sim;
            if (!sim.Regions.IsIdle(place) && sim.Regions.PlanOf(place) is { } plan && !sim.Regions.HasReady(place)) sim.Regions.Supply(plan, await Task.Run(plan.Build));
            sim.Do(CommandType.Travel, place);
            if (sim.Successor is { } next) { Enter(next); Save(); }
            else { GD.PrintErr($"Die Reise nach {site.Name} ging nicht"); _hud.TravelFailed(place); } // dann bleibt alles, wie es war
            // Das Bild der neuen Region malt sich noch, danach ruckelt nichts mehr
            for (ulong start = Time.GetTicksMsec(); _region is { Ready: false } && Time.GetTicksMsec() - start < 6000;) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        catch (Exception e) { GD.PrintErr($"Reise: {e}"); if (Sim.Regions.Active != place) _hud.TravelFailed(place); }
        var cover = _cover; _cover = null;
        cover.Open();
    }
}

/// <summary>Ruhiger Vorhang zwischen zwei Regionen: Name, Klima und die Fernleitung, der man folgt.</summary>
public sealed partial class TravelCover : CanvasLayer
{
    public required string Place, About;
    Scene _scene = null!;

    public override void _Ready()
    {
        Layer = 50; // über allen Fenstern
        AddChild(_scene = new Scene { Of = this, MouseFilter = Control.MouseFilterEnum.Stop, Modulate = Colors.Transparent, Theme = UiTheme.Shared });
        _scene.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    /// <summary>Zieht zu und steht dann einen Augenblick, damit man den Namen lesen kann.</summary>
    public async Task Close()
    {
        var t = CreateTween();
        t.TweenProperty(_scene, "modulate", Colors.White, 0.45);
        t.TweenInterval(0.9);
        await ToSignal(t, Tween.SignalName.Finished);
    }

    public void Open()
    {
        _scene.MouseFilter = Control.MouseFilterEnum.Ignore;
        var t = CreateTween();
        t.TweenProperty(_scene, "modulate", Colors.Transparent, 0.8);
        t.TweenCallback(Callable.From(QueueFree));
    }

    sealed partial class Scene : Control
    {
        public required TravelCover Of;
        static readonly Color Sky = new("20262c"), Earth = new("181d22"), Rope = new("4a5560");

        public override void _Ready() => TextureFilter = TextureFilterEnum.Linear;

        public override void _Draw()
        {
            float ground = Mathf.Round(Size.Y * 0.68f), step = 460, scale = 1.25f;
            DrawRect(new Rect2(0, 0, Size.X, ground), Sky);
            DrawRect(new Rect2(0, ground, Size.X, Size.Y - ground), Earth);
            var tower = LineArt.Tower[LineArt.TurnFor(Vector2.Right)];
            var tips = LineArt.TowerTips[LineArt.TurnFor(Vector2.Right)];
            var foot = new Vector2(tower.Offset.X + tower.Source.Size.X * Atlas.Scale / 2, tower.Offset.Y + tower.Source.Size.Y * Atlas.Scale) * scale; // Mitte unten
            var corners = new System.Collections.Generic.List<Vector2>();
            for (float x = (Size.X / 2 + step / 2) % step - step; x < Size.X + step; x += step) corners.Add(new Vector2(x, ground + 10) - foot); // in der Mitte bleibt Platz für den Namen
            for (int i = 0; i + 1 < corners.Count; i++)
                foreach (var tip in tips)
                {
                    var (a, b) = (corners[i] + tip * scale, corners[i + 1] + tip * scale);
                    var rope = new Vector2[17];
                    for (int k = 0; k < rope.Length; k++) { float f = k / 16f; rope[k] = a.Lerp(b, f) + new Vector2(0, 34 * 4 * f * (1 - f)); }
                    DrawPolyline(rope, Rope, 2, true);
                }
            foreach (var c in corners) DrawTextureRectRegion(Atlas.Texture, new Rect2(c + tower.Offset * scale, tower.Source.Size * Atlas.Scale * scale), tower.Source, new Color(0.62f, 0.66f, 0.7f));
            Middle(Of.Place, UiTheme.SemiBold, 44, Size.Y * 0.24f, UiTheme.Text);
            Middle(Of.About, UiTheme.Medium, 24, Size.Y * 0.24f + 38, UiTheme.Muted);
        }

        void Middle(string text, Font font, int size, float y, Color color) => DrawString(font, new Vector2(0, Mathf.Round(y)), text, HorizontalAlignment.Center, Size.X, size, color);
    }
}
