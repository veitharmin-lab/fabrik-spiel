using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Anzeige für den Markt: vorher das Ziel zum Freischalten, danach Kurs, Lager und Verkaufsregeln.</summary>
public partial class MarketPanel : VBoxContainer
{
    public required Main Main;
    Label _info = null!, _min = null!, _result = null!;
    Button _open = null!, _shipping = null!;
    HBoxContainer _minRow = null!;
    PriceChart _chart = null!;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(270, 0);
        AddChild(new Label { Text = "Markt" });
        _info = new Label();
        AddChild(_info);
        _chart = new PriceChart { Main = Main, CustomMinimumSize = new Vector2(270, 70) };
        AddChild(_chart);

        _minRow = new HBoxContainer();
        AddChild(_minRow);
        var less = Hud.MakeButton(new Vector2(40, 36)); less.Text = "−";
        var more = Hud.MakeButton(new Vector2(40, 36)); more.Text = "+";
        less.Pressed += () => Main.Sim.Market.ChangeMinPrice(-1);
        more.Pressed += () => Main.Sim.Market.ChangeMinPrice(1);
        _min = new Label { HorizontalAlignment = HorizontalAlignment.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _minRow.AddChild(less); _minRow.AddChild(_min); _minRow.AddChild(more);

        _shipping = Hud.MakeButton(new Vector2(270, 58));
        _shipping.Pressed += () => Main.Sim.SetShipping(!Main.Sim.Hub.Shipping);
        AddChild(_shipping);
        _result = new Label();
        AddChild(_result);
        _open = Hud.MakeButton(new Vector2(270, 58));
        _open.Pressed += () => Main.Sim.TryOpenMarket();
        AddChild(_open);
    }

    public override void _Process(double delta)
    {
        var sim = Main.Sim;
        var m = sim.Market;
        _chart.Visible = _minRow.Visible = _shipping.Visible = _result.Visible = m.Open;
        _open.Visible = !m.Open && sim.MarketAvailable;
        if (!m.Open)
        {
            _info.Text = sim.MarketAvailable
                ? "Bessere Preise als in der Basis,\naber die Ware muss dorthin."
                : $"Öffnet nach {Market.UnlockPlates} verkauften Platten\n({sim.PlatesSold} von {Market.UnlockPlates})";
            _open.Text = $"Markt eröffnen\n{Market.UnlockCost:N0} $";
            _open.Disabled = sim.Money < Market.UnlockCost;
            return;
        }
        _info.Text = $"Kurs {m.Price} %: {sim.PlateValue * m.Price / 100.0:F2} $ je Platte\nBasis zahlt {sim.PlateValue} $\nLager am Markt: {m.Stock} / {Market.Capacity}";
        _min.Text = $"Verkaufen ab {m.MinPrice} %";
        _shipping.Text = sim.Hub.Shipping
            ? $"Basis: liefert zum Markt\nLager {sim.Hub.Stock} / {Hub.Capacity}"
            : "Basis: verkauft sofort\nAnklicken zum Beliefern";
        _result.Text = sim.Hub.Shipping && !sim.Hub.Connected
            ? "Band fehlt: von der Laderampe der\nBasis bis zum Markt bauen (M)"
            : $"Mehr verdient als in der Basis:\n{m.ExtraCents / 100:N0} $";
        _chart.QueueRedraw();
    }
}

/// <summary>Kursverlauf der letzten Minuten mit Basispreis und Mindestkurs.</summary>
public partial class PriceChart : Control
{
    public required Main Main;

    public override void _Draw()
    {
        var m = Main.Sim.Market;
        float Y(int percent) => Size.Y * (1 - Mathf.Clamp(percent / (float)Market.DemandMax, 0, 1));
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.35f));
        DrawLine(new Vector2(0, Y(100)), new Vector2(Size.X, Y(100)), new Color(1, 1, 1, 0.3f), 1);
        DrawLine(new Vector2(0, Y(m.MinPrice)), new Vector2(Size.X, Y(m.MinPrice)), new Color(0.45f, 0.95f, 0.45f, 0.8f), 1);
        if (m.History.Count < 2) return;
        var points = new Vector2[m.History.Count];
        for (int i = 0; i < points.Length; i++)
            points[i] = new Vector2(i * Size.X / (Market.HistorySeconds - 1), Y(m.History[i]));
        DrawPolyline(points, new Color(1, 0.88f, 0.4f), 2);
    }
}
