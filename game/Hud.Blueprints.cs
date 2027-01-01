using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Kategorie "Baupläne" im Baukatalog: zuerst ein Feld zum Aufnehmen, dahinter die gemerkten, der neueste zuerst.
public partial class Hud
{
    Control _planGrid = null!;
    Label _catalogHint = null!;
    HBoxContainer _catalogBody = null!;
    GridContainer _catalogGrid = null!;
    readonly List<(Blueprint plan, Button card, Label gives, Label price, Button delete)> _plans = new();
    Blueprint? _asking;
    bool _plansNew;

    void BuildBlueprintGroup(Control grid)
    {
        _planGrid = grid;
        var b = MakeButton(new Vector2(286, 202));
        b.Pressed += () => { _catalogOpen = false; Main.StartMarking(); };
        b.Name = "Aufnehmen";
        grid.AddChild(b);
        var pic = new MarkPicture { Position = new Vector2(68, 26), Size = new Vector2(150, 96), MouseFilter = Control.MouseFilterEnum.Ignore };
        b.AddChild(pic);
        var text = new Label { Text = T("Bereich aufnehmen"), ThemeTypeVariation = UiTheme.Name, HorizontalAlignment = HorizontalAlignment.Center, Size = new Vector2(286, 0), Position = new Vector2(0, 146), MouseFilter = Control.MouseFilterEnum.Ignore };
        b.AddChild(text);
    }

    void UpdateBlueprints(bool open)
    {
        var sim = Main.Sim;
        _plansNew &= !open;
        _planGrid.GetNode<Button>("Aufnehmen").Visible = open;
        if (!_plans.Select(p => p.plan).Reverse().SequenceEqual(sim.Blueprints))
        {
            foreach (var old in _plans) { _planGrid.RemoveChild(old.card); old.card.QueueFree(); }
            _plans.Clear();
            for (int i = sim.Blueprints.Count - 1; i >= 0; i--) _plans.Add(MakePlanCard(sim.Blueprints[i]));
        }
        foreach (var (plan, card, gives, price, delete) in _plans)
        {
            card.Visible = open;
            if (!open) continue;
            long cost = sim.CostOf(plan);
            gives.Text = Up(Catalog.About(sim, plan).gives);
            int pieces = 0, have = 0; // Windräder und Batterien kosten nichts, müssen aber fertig dastehen
            foreach (var k in Catalog.Pieces) { int n = plan.Count(k); pieces += n; if (n > 0) have += System.Math.Min(n, sim.PiecesOf(k)); }
            price.Text = have < pieces || cost == 0 && pieces > 0 ? T($"{have} von {pieces} fertig") : T($"{cost:N0} $"); // was noch fehlt, geht vor
            price.AddThemeColorOverride("font_color", have == pieces && cost <= sim.Money ? UiTheme.Text : TooExpensive);
            if (_asking == plan && !card.GetGlobalRect().HasPoint(Mouse)) _asking = null;
            delete.Text = _asking == plan ? T("Löschen?") : "×";
            delete.Visible = card.GetGlobalRect().HasPoint(Mouse);
        }
    }

    (Blueprint, Button, Label, Label, Button) MakePlanCard(Blueprint plan)
    {
        var b = MakeButton(new Vector2(286, 202));
        b.Pressed += () => { _catalogOpen = false; Main.TakeBlueprint(plan); };
        _planGrid.AddChild(b);
        b.AddChild(new BlueprintPicture(plan, () => Main.Sim) { Position = new Vector2(14, 12), Size = new Vector2(258, 116) });
        Label Text(Vector2 at, string text, string? look = null, HorizontalAlignment side = HorizontalAlignment.Left)
        {
            var l = new Label { Text = text, Position = at, Size = new Vector2(258, 0), HorizontalAlignment = side, MouseFilter = Control.MouseFilterEnum.Ignore };
            if (look != null) l.ThemeTypeVariation = look;
            b.AddChild(l);
            return l;
        }
        var gives = Text(new Vector2(14, 134), "", UiTheme.Name);
        var price = Text(new Vector2(14, 136), "", null, HorizontalAlignment.Right);
        var holds = Text(new Vector2(14, 164), Catalog.About(Main.Sim, plan).holds);
        (holds.ClipText, holds.TextOverrunBehavior, holds.Size) = (true, TextServer.OverrunBehavior.TrimEllipsis, new Vector2(258, 0)); // erst danach gilt die Breite
        var delete = MakeButton(new Vector2(36, 34));
        delete.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        delete.GrowHorizontal = Control.GrowDirection.Begin;
        (delete.OffsetLeft, delete.OffsetRight, delete.OffsetTop, delete.OffsetBottom) = (-44, -8, 8, 42);
        delete.Pressed += () => { if (_asking == plan) { Main.DeleteBlueprint(plan); _asking = null; } else _asking = plan; };
        b.AddChild(delete);
        return (plan, b, gives, price, delete);
    }

    /// <summary>Ein gestrichelter Rahmen wie beim Umranden.</summary>
    sealed partial class MarkPicture : Control
    {
        public override void _Draw()
        {
            var c = UiTheme.Muted;
            var corners = new[] { Vector2.Zero, new Vector2(Size.X, 0), Size, new Vector2(0, Size.Y) };
            for (int i = 0; i < 4; i++) DrawDashedLine(corners[i], corners[(i + 1) % 4], c, 3, 11);
            var mine = UiTheme.Picture("symbol_mine"); var plant = UiTheme.Picture("symbol_kraftwerk");
            DrawTexture(mine, new Vector2(Size.X * 0.27f, Size.Y / 2) - mine.GetSize() / 2);
            DrawTexture(plant, new Vector2(Size.X * 0.72f, Size.Y / 2) - plant.GetSize() / 2);
        }
    }
}
