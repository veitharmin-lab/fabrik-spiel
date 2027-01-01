using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Der Klang der Welt: Wind, Vögel, Stadt und die laufenden Maschinen, dazu alles, was geschieht (gebaut, Level, Strom weg).
/// Liest nur mit und ändert nie etwas am Spiel. Gleiche Maschinen teilen sich eine Schleife, so bleibt auch eine große Fabrik ruhig.
/// </summary>
public partial class Soundscape : Node2D
{
    public required Main Main;
    World Sim => Main.Sim;

    // ---- Schleifen ----

    sealed class Loop
    {
        public required Sounds.Sound Sound;
        public AudioStreamPlayer? Flat;     // Natur, stereo
        public AudioStreamPlayer2D? Placed; // Maschinen, dort, wo die meisten stehen
        public float Goal, Now;             // Stärke, 1 = wie in der Tabelle
        public double Sum, X, Y;            // Summe beim Nachsehen
        public Vector2 At;
        public bool Machine => Placed != null;
    }

    static readonly string[] Nature = { "wind", "voegel", "nachttiere", "stadt" };
    static readonly string[] Machines = { "mine_motor", "band", "kraftwerk", "turbine", "windrad", "umspannwerk", "muehle", "ofen", "fabrik", "labor", "pumpe", "diesel", "raffinerie", "zug" };
    readonly Dictionary<string, Loop> _loops = new();
    double _sinceScan = 1, _sinceSlow;

    public override void _Ready()
    {
        foreach (var name in Nature.Concat(Machines))
        {
            if (!Sounds.All.TryGetValue(name, out var s)) continue;
            var stream = (AudioStreamOggVorbis)s.Takes[0];
            stream.Loop = true;
            var l = _loops[name] = new Loop { Sound = s };
            if (Nature.Contains(name)) AddChild(l.Flat = new AudioStreamPlayer { Stream = stream, Bus = s.Bus });
            else { AddChild(l.Placed = new AudioStreamPlayer2D { Stream = stream, Bus = s.Bus }); Sounds.Place(l.Placed); }
        }
        GetTree().NodeAdded += Listen;
        foreach (var b in GetTree().Root.FindChildren("*", "BaseButton", true, false)) Listen(b);
    }

    public override void _ExitTree()
    {
        GetTree().NodeAdded -= Listen;
        foreach (var l in _loops.Values) { l.Flat?.Stop(); l.Placed?.Stop(); }
        Sounds.Silence();
    }

    /// <summary>Jeder Knopf klickt, auch die, die erst später entstehen.</summary>
    void Listen(Node n) { if (n is BaseButton b) b.Pressed += Click; }
    void Click() { if (IsInsideTree()) Sounds.Play(this, "klick"); }

    /// <summary>Für Prüfläufe: wie stark eine Schleife gerade klingt.</summary>
    internal float LevelOf(string loop) => _loops.TryGetValue(loop, out var l) ? l.Now : 0;

    // ---- Entfernung ----

    Vector2 _ear; // Mitte des Bildes in Feldern
    float _high = 8.6f; // Höhe darüber in Feldern, je weiter draußen, desto höher
    const float Home = 8.6f, Range = 45;

    /// <summary>Wie viel Kraft von hier ankommt: 1 = in der Mitte des Bildes beim normalen Zoom, 0 = nicht zu hören. x, y und Größe in Feldern.</summary>
    internal float Reach(double x, double y, double radius = 0)
    {
        double dx = x - _ear.X, dy = (y - _ear.Y) * WorldView.TileH / WorldView.TileW, d = Math.Max(0, Math.Sqrt(dx * dx + dy * dy) - radius);
        if (d >= Range) return 0;
        double near = Math.Pow(Home * Home / (d * d + _high * _high), 1.2);
        return (float)(Math.Min(2, near) * Math.Min(1, (Range - d) / 15));
    }

    internal static float Db(float power) => 10 * Mathf.Log(Mathf.Max(power, 1e-9f)) / Mathf.Log(10);

    void Hear(string name, Entity e, double strength)
    {
        if (strength <= 0) return;
        double x = e.X + e.Size / 2.0, y = e.Y + e.Size / 2.0, p = Reach(x, y) * strength;
        if (p <= 0 || !_loops.TryGetValue(name, out var l)) return;
        l.Sum += p; l.X += p * x; l.Y += p * y;
    }

    static double Share(double part, double whole) => whole <= 0 ? 0 : Math.Clamp(part / whole, 0, 1);

    /// <summary>Welche Maschinen gerade laufen und wie sehr. Neue Maschinen kommen hier dazu.</summary>
    void HearMachines()
    {
        foreach (var m in Sim.Miners) if (m.Working) Hear("mine_motor", m, 0.6);
        foreach (var b in Sim.Belts) if (b.Count > 0) Hear("band", b, 0.12);
        foreach (var p in Sim.Plants) if (p.LoadKw > 0) Hear("kraftwerk", p, (p.Size > 3 ? 1.4 : 0.8) * (0.4 + 0.6 * Share(p.LoadKw, p.Spec.BaseKw)));
        foreach (var b in Sim.Burners) if (b.LoadKw > 0) Hear(b.Kind == EntityKind.MotorHall ? "diesel" : "kraftwerk", b, 0.4 + 0.6 * Share(b.LoadKw, b.MaxKw));
        foreach (var t in Sim.Turbines) if (Main.View.Connected(t)) Hear("windrad", t, (t.Size > 2 ? 1 : 0.6) * (0.15 + Sim.WindPercent / 100.0));
        foreach (var t in Sim.SunTowers) if (t.HeatKw > 0) Hear("turbine", t, 1);
        foreach (var s in Sim.SandStores) if (s.LoadKw > 0) Hear("turbine", s, 0.7);
        foreach (var m in Sim.Mills) if (m.Working) Hear("muehle", m, 0.8);
        foreach (var w in Sim.Factories) if (w.Working) Hear(w.Kind is EntityKind.Furnace or EntityKind.ElectricFurnace or EntityKind.GlassFurnace or EntityKind.SiliconFurnace or EntityKind.CrystalPuller ? "ofen" : "fabrik", w, 0.8);
        foreach (var f in Sim.FreightYards) { if (f.Working) Hear("fabrik", f, 0.5); Hear("zug", f, Main.View.TrainSpeed(f)); }
        foreach (var l in Sim.Labs) if (l.Power > 0 && Sim.LabMode != LabMode.Off) Hear("labor", l, 0.8);
        foreach (var p in Sim.Pumps) if (p.Grams > 0) Hear("pumpe", p, 0.7);
        foreach (var p in Sim.WaterPumps) if (p.Grams > 0) Hear("pumpe", p, 0.35);
        foreach (var b in Sim.Boosters) if (b.Grams > 0) Hear("pumpe", b, 0.35);
        foreach (var r in Sim.Refiners) if (r.Power > 0 && r.Halt == RefinerHalt.None) Hear("raffinerie", r, 0.8);
        foreach (var p in Sim.Poles) if (p.Live) Hear("umspannwerk", p, 0.12);
        foreach (var b in Sim.Batteries) if (b.LoadKw > 0) Hear("umspannwerk", b, 0.4);
        foreach (var i in Sim.Inverters) if (i.LoadKw > 0) Hear("umspannwerk", i, 0.7);
        if (Sim.Station is { } g) Hear("umspannwerk", g, Sim.Finale < FinaleStage.Running ? 0.3 : 1.2);
    }

    /// <summary>Für Prüfläufe: ein Durchgang über alle Maschinen.</summary>
    internal void Measure() => Scan();

    /// <summary>Startbildschirm: Es gibt noch keine Welt, nur Wind und Vögel.</summary>
    bool Waiting => Main.Sim is null;

    void Scan()
    {
        foreach (var l in _loops.Values) l.Sum = l.X = l.Y = 0;
        if (Waiting) { Set("wind", 0.8f); Set("voegel", 1); return; }
        if (!Main.Stopped && !Main.OnMap) HearMachines();
        foreach (var l in _loops.Values)
        {
            if (!l.Machine) continue;
            // Zehn Minen sind lauter als eine, aber nicht zehnmal: Mehr als gut das Doppelte wird es nie
            l.Goal = (float)Math.Sqrt(l.Sum * 3.5 / (l.Sum + 2.5));
            if (l.Sum > 0) l.At = new((float)(l.X / l.Sum) * WorldView.TileW, (float)(l.Y / l.Sum) * WorldView.TileH);
        }
        float far = Main.IsFar || Main.OnMap ? 1 : 0, still = Main.Stopped ? 0.6f : 1;
        float t = Main.View.TimeOfDay ?? Sim.DayTick / (float)World.DayTicks;
        float day = Mathf.SmoothStep(-0.03f, 0.02f, t) * Mathf.SmoothStep(0.71f, 0.63f, t) + Mathf.SmoothStep(0.97f, 1.02f, t), night = Mathf.SmoothStep(0.69f, 0.77f, t) * Mathf.SmoothStep(1f, 0.94f, t);
        float close = Mathf.Clamp(Home / _high, 0.3f, 1);
        Set("wind", still * (far > 0 ? 0.6f * (1 - 0.8f * Main.Roundness) : 0.75f + 0.5f * Math.Min(Sim.WindPercent, 100) / 100f));
        Set("voegel", still * (1 - far) * close * day * Sounds.BirdsIn(Sim.BiomeId));
        Set("nachttiere", still * (1 - far) * close * night);
        float city = 0;
        foreach (var c in Sim.Cities)
        {
            float lit = (float)Share(c.SuppliedKw, c.DemandKw), size = c.Steps / (float)c.MaxSteps;
            city += Reach(c.Layout.X + c.Layout.Width / 2.0, c.Layout.Y + c.Layout.Height / 2.0, (c.Layout.Width + c.Layout.Height) / 5.0) * (0.15f + 0.85f * lit) * (0.35f + 0.65f * size);
        }
        Set("stadt", still * (1 - far) * Mathf.Sqrt(Mathf.Min(city, 1.6f)));
        void Set(string name, float goal) { if (_loops.TryGetValue(name, out var l)) l.Goal = goal; }
    }

    // ---- Ablauf ----

    public override void _Process(double delta)
    {
        Sounds.Now += delta;
        Sounds.SetAside(GetWindow().HasFocus() || Main.Testing || OS.HasFeature("movie") ? 1 : 0.25f);
        if (Waiting) { Scan(); foreach (var l in _loops.Values) Step(l, (float)delta); return; }
        var at = Main.ToScreen.AffineInverse() * (GetViewportRect().Size / 2);
        _ear = new(at.X / WorldView.TileW, at.Y / WorldView.TileH);
        _high = 6 / Mathf.Max(Main.CameraZoom, 0.001f);
        if ((_sinceScan += delta) >= 0.1) { _sinceScan = 0; Scan(); }
        Sounds.SetDistance(Mathf.Clamp(20_000 * Mathf.Pow(Home / Mathf.Max(_high, Home), 1.6f), 900, 20_000));
        foreach (var l in _loops.Values) Step(l, (float)delta);
        Watch(delta);
        if (!Main.Stopped && !Main.OnMap) Main.View.StepSound(this);
    }

    void Step(Loop l, float delta)
    {
        float speed = l.Goal > l.Now ? 2.5f : 4; // geht sanft an und etwas schneller aus
        l.Now = Mathf.Abs(l.Goal - l.Now) < 0.002f ? l.Goal : Mathf.Lerp(l.Now, l.Goal, 1 - Mathf.Exp(-delta * speed));
        float db = l.Sound.Volume + Mathf.LinearToDb(Mathf.Max(l.Now, 1e-5f));
        bool on = l.Now > 0.003f;
        if (l.Flat is { } flat)
        {
            flat.VolumeDb = db;
            if (on != flat.Playing) { if (on) flat.Play(Anywhere(l)); else flat.Stop(); }
        }
        else if (l.Placed is { } p)
        {
            if (on && !p.Playing) { p.GlobalPosition = l.At; p.Play(Anywhere(l)); } else if (!on && p.Playing) p.Stop();
            p.VolumeDb = db + Sounds.PanDb;
            p.GlobalPosition = p.GlobalPosition.Lerp(l.At, 1 - Mathf.Exp(-delta * 3));
        }
    }

    /// <summary>Schleifen fangen jedes Mal woanders an, sonst merkt man sich den Anfang.</summary>
    static float Anywhere(Loop l) => (float)GD.RandRange(0, l.Sound.Takes[0].GetLength() * 0.95);

    // ---- Was geschieht ----

    World? _seen;
    Tool _tool;
    bool _window;
    int _small, _big, _deals, _known, _passed, _orders;
    long _from;
    int[] _levels = [];
    bool[] _lit = [];
    double[] _turning = [];

    int Techs => ResearchTree.All.Count(t => Sim.Knows(t.Tech)) + RealmTree.All.Count(t => Sim.Realm.Research.Knows(t.Tech));
    int Passed => (Sim.Finale == FinaleStage.Done ? 1 : 0) + Enum.GetValues<Layer>().Count(l => Sim.Realm[l] is { Exam: ExamState.Passed });

    /// <summary>Vergleicht mit eben und spielt, was neu ist. So braucht der Rechenkern nichts vom Ton zu wissen.</summary>
    void Watch(double delta)
    {
        bool fresh = _seen != Sim; // geladen oder angekommen: Was schon da ist, macht kein Geräusch
        if (fresh) { _seen = Sim; _from = Sim.Tick; _levels = Sim.Cities.Select(c => c.Level).ToArray(); _lit = new bool[_levels.Length]; _turning = new double[_levels.Length]; _sinceSlow = 1; }

        var (small, big) = Main.View.PartCount;
        if (!fresh)
        {
            if (big > _big) Sounds.Play(this, "bauen");
            else if (small > _small) Sounds.Play(this, "legen");
            else if (Sim.Orders.Count > _orders) Sounds.Play(this, "legen", -7, 1.25f); // nur vorgemerkt
        }
        (_small, _big, _orders) = (small, big, Sim.Orders.Count);

        if (Main.Tool != _tool) { if (Main.Tool != Tool.None && !fresh) Sounds.Play(this, "klick"); _tool = Main.Tool; }
        if (Main.Hud.WindowOpen != _window) { _window = !_window; if (!fresh) Sounds.Play(this, "fenster", 0, _window ? 1 : 0.9f); }

        bool slow = (_sinceSlow += delta) >= 0.25;
        if (!slow) return;
        double passed = _sinceSlow; _sinceSlow = 0;
        int deals = Sim.Cities.Count(c => c.Contract != null), known = Techs, done = Passed;
        if (!fresh)
        {
            if (deals > _deals) Sounds.Play(this, "vertrag");
            if (known > _known) Sounds.Play(this, "forschung");
            if (done > _passed) Sounds.Play(this, "stufe", 2);
        }
        (_deals, _known, _passed) = (deals, known, done);
        bool starting = Sim.Tick - _from < World.TicksPerSecond; // der Strom verteilt sich erst mit den ersten Schritten
        for (int i = 0; i < _levels.Length; i++) // über den Landkarten schweigen die Städte, dort oben ist es sonst fast still
        {
            var c = Sim.Cities[i];
            float near = Db(Reach(c.Layout.X + c.Layout.Width / 2.0, c.Layout.Y + c.Layout.Height / 2.0, (c.Layout.Width + c.Layout.Height) / 4.0)) * 0.7f; // eine ferne Stadt stört weniger
            if (c.Level > _levels[i] && !fresh && !Main.OnMap) Sounds.Play(this, "stufe", Mathf.Max(-8, near));
            _levels[i] = c.Level;
            if (starting) { _lit[i] = Lit(c) > 0.5f; continue; }
            // Erst wenn es eine Sekunde so bleibt, sonst flackert auch der Ton
            if (_lit[i] ? Lit(c) > 0.4f : Lit(c) < 0.6f) { _turning[i] = 0; continue; }
            if ((_turning[i] += passed) < 1) continue;
            (_lit[i], _turning[i]) = (!_lit[i], 0);
            if (!Main.OnMap) Sounds.Play(this, _lit[i] ? "strom_da" : "strom_weg", Mathf.Max(-12, near));
        }
    }

    /// <summary>So viel von ihrem Strom bekommt die Stadt, 0 bis 1.</summary>
    static float Lit(City c) => c.Connected ? (float)Share(c.SuppliedKw, c.DemandKw) : 0;
}
