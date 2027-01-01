using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Mine und Kraftwerk. Regel fürs ganze Spiel: Anschlüsse und Funktion
/// zeigt die Form (Rutsche, Trichter, Isolatoren), nie ein aufgemalter Pfeil.
/// </summary>
public partial class WorldView
{
    static readonly Vector2 CellHalf = new(TileW / 2, TileH / 2);

    /// <summary>c ist die Mitte des Stücks.</summary>
    void DrawItem(ItemType type, Vector2 c)
    {
        Pic(Atlas.ItemShadow[(int)type], c - CellHalf);
        Pic(Atlas.Item[(int)type], c - CellHalf);
    }

    /// <summary>Arbeitsfortschritt 0 bis 1, weich zwischen zwei Ticks.</summary>
    float SmoothProgress(Miner m, int perTick) =>
        Mathf.Max(0, m.Progress - (m.Working ? perTick * (1 - Main.Alpha) : 0)) / Miner.ProgressNeeded;

    // ---- Mine: Schaufelrad vor der Halde, Trichter, Rutsche zum Band ----

    void DrawMiner(Vector2 o, Dir dir, Miner? m)
    {
        // Ohne Mine, also in der Vorschau, zählt der Boden darunter
        var ore = m?.Ore ?? Sim.OreUnder(Mathf.RoundToInt(o.X / TileW), Mathf.RoundToInt(o.Y / TileH)).Item;
        int d = (int)dir, stage = Looks.Mine(Sim);
        Pic(Atlas.Mine.Body[stage][d], o);
        if (m is { Power: > 0 }) Pic(Atlas.Mine.Light[d], o, _daylight.Bright);
        Pic(Atlas.Mine.Heap(ore)[d], o);
        // Das Rad dreht nur, solange gefördert wird, und bleibt sonst stehen, wo es war
        float progress = m == null ? 0 : SmoothProgress(m, Sim.MinerStep(m));
        int turn = (int)(progress * BucketsPerPiece * Atlas.Mine.Turns);
        // Die Schaufeln sind gefüllt, sobald es einmal gelaufen ist. Im Stau steht es also voll da
        if (m != null && (m.Working || m.Output > 0 || m.Progress > 0) && GetCanvasTransform().Scale.X > 0.36f) DrawBuckets(o, dir, stage, ore, turn);
        Pic(Atlas.Mine.Wheel[stage][d][turn % Atlas.Mine.Turns], o);
        if (m == null) return;
        int filled = m.Output >= Miner.OutputCapacity ? 3 : m.Output > 0 ? 2 : progress > 0.25f ? 1 : 0;
        if (filled > 0) Pic(Atlas.Mine.Hopper(ore)[d][filled - 1], o);
        if (OnPole(m)) Pic(Atlas.RoofInsulator, o + Roof(EntityKind.Miner, dir));

        DrawChute(o, dir, m.Ore, m.Output, progress);
    }

    /// <summary>So viele Schaufeln ergeben ein Stück auf dem Band.</summary>
    const int BucketsPerPiece = 3;

    /// <summary>Ware in den Schaufeln, von der Halde unten über den Scheitel bis über den Trichter. Die Halde liegt rechts, nur nach Westen links.</summary>
    void DrawBuckets(Vector2 o, Dir dir, int stage, ItemType ore, int turn)
    {
        int n = Atlas.Mine.Buckets[stage], d = (int)dir;
        var hub = o + Atlas.Mine.Hub[stage][d];
        float reach = Atlas.Mine.Reach[stage][d], share = turn % Atlas.Mine.Turns / (float)Atlas.Mine.Turns;
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Tau * (i + share) / n;
            if (a > Mathf.Pi * 0.86f && a < Mathf.Pi * 1.62f) continue; // ausgekippt
            Pic(Atlas.Mine.Lump(ore), hub + new Vector2(dir == Dir.West ? -Mathf.Cos(a) : Mathf.Cos(a), -Mathf.Sin(a)) * reach);
        }
    }

    /// <summary>Wartende Ware staut sich sichtbar auf der Rutsche, frische rutscht nach.</summary>
    void DrawChute(Vector2 o, Dir dir, ItemType type, int waiting, float progress, int size = 2)
    {
        var (from, to) = size == 4 ? dir switch
        {
            Dir.East => (new Vector2(215, 157), new Vector2(258, 163)),
            Dir.West => (new Vector2(41, 157), new Vector2(-2, 163)),
            Dir.South => (new Vector2(32, 140), new Vector2(32, 190)),
            _ => (new Vector2(32, 24), new Vector2(32, -13)),
        } : size == 3 ? dir switch
        {
            Dir.East => (new Vector2(151, 107), new Vector2(194, 113)),
            Dir.West => (new Vector2(41, 107), new Vector2(-2, 113)),
            Dir.South => (new Vector2(32, 90), new Vector2(32, 140)),
            _ => (new Vector2(32, 24), new Vector2(32, -13)),
        } : dir switch
        {
            Dir.East => (new Vector2(87, 55), new Vector2(130, 63)),
            Dir.West => (new Vector2(41, 55), new Vector2(-2, 63)),
            Dir.South => (new Vector2(32, 35), new Vector2(32, 90)),
            _ => (new Vector2(32, 24), new Vector2(32, -14)),
        };
        if (dir == Dir.North && Sim.At(Mathf.RoundToInt(o.X / TileW), Mathf.RoundToInt(o.Y / TileH) - 1) is Crossing) to.Y += 5; // sonst läge das vorderste Stück auf dem Rand des Decks
        int most = type is ItemType.Generator or ItemType.Blade or ItemType.Crystal or ItemType.Coke ? 3 : 4; // mehr passt nicht darauf
        float gap = 0.96f / most;
        waiting = Math.Min(waiting, most);
        float end = 1 - gap * waiting;
        float t = (progress - 0.6f) / 0.4f;
        if (t > 0 && end > 0) DrawItem(type, o + from.Lerp(to, Mathf.Min(t, end)));
        for (int i = waiting - 1; i >= 0; i--) DrawItem(type, o + from.Lerp(to, 1 - gap * i));
    }

    // ---- Kohlemühle: hinten der Trog, in der Mitte die Trommel, vorn dieselbe Rutsche wie bei der Mine ----

    void DrawMill(Vector2 o, Dir dir, Mill? m)
    {
        int d = (int)dir;
        float progress = m == null ? 0 : Mathf.Max(0, m.Progress - (m.Working ? Sim.MillStep(m) * (1 - Main.Alpha) : 0)) / Mill.ProgressNeeded;
        // Ein Stück braucht nur zwei Drittel einer Sekunde, deshalb eine Umdrehung auf zwei Stück
        int frame = m == null ? 0 : (int)((m.Turns + progress) * 3) % 6;
        Pic(Atlas.Mill[d][frame], o);
        if (m == null) return;
        if (m.Input > 0) Pic(Atlas.MillStock[d][Math.Min(2, (m.Input * 3 - 1) / MillRules.Capacity)], o);
        if (OnPole(m)) Pic(Atlas.RoofInsulator, o + Roof(EntityKind.Mill, dir));
        DrawChute(o, dir, ItemType.Dust, m.Output, progress);
    }

    // ---- Fabriken: hinten auf ganzer Breite hinein. Teile kommen vorn über die Rutsche, Großes liegt vorn auf dem Hof ----

    void DrawWorks(EntityKind kind, Vector2 o, Dir dir, Works? m)
    {
        if (!Atlas.Works.TryGetValue(kind, out var art)) return;
        int d = (int)dir;
        Pic(art.Body[d], o);
        void Level(Sprite[] pics, int have, int room) { if (have > 0 && pics.Length > 0) Pic(pics[Math.Min(pics.Length - 1, (have * pics.Length - 1) / room)], o); }
        float part = 0, step = 0; // wie weit das Stück ist, und wie weit der jetzige Schritt, beides 0 bis 1
        if (m != null)
        {
            int full = m.Recipe.StepTicks * 100;
            step = Mathf.Max(0, m.Progress - (m.Working ? m.Power * (1 - Main.Alpha) : 0)) / full;
            part = (m.Done + step) / m.Recipe.Steps;
            var ore = kind == EntityKind.SiliconFurnace ? ItemType.Quartz : ItemType.IronOre;
            if (art.Ore[d].Length > 0) { Level(art.Ore[d], m.StockOf(ore), m.Spec.RoomFor(ore)); Level(art.Fuel[d], m.StockOf(ItemType.Coal), m.Spec.RoomFor(ItemType.Coal)); }
            else { int have = 0, room = 0; foreach (var p in m.Recipe.In) { have += m.StockOf(p.Item); room += p.Room; } Level(art.Stock[d], have, room); }
        }
        // Bewegung heißt: Es arbeitet. Steht es, bleibt alles, wo es war
        float ticks = m == null ? 0 : (m.Done + step) * m.Recipe.StepTicks;
        if (art.Run[d].Length > 0) Pic(art.Run[d][(int)(ticks / (kind == EntityKind.RotorWorks ? 5 : kind == EntityKind.CrystalPuller ? 6 : 2)) % art.Run[d].Length], o); // Pressen und Seilwinde langsam, Spulen schneller
        bool behind = kind is EntityKind.BatteryWorks or EntityKind.ModuleWorks && dir == Dir.North; // dort liegt der Hof hinter dem Bauplatz
        if (behind) Yard();
        if (kind == EntityKind.ModuleWorks) { if (part > 0) Pic(art.Making[d][Math.Min(4, (int)(part * 5))], o); } // ohne Auftrag ist der Tisch leer
        else if (art.Making[d].Length > 0) Pic(art.Making[d][part <= 0 ? 0 : Math.Min(art.Making[d].Length - 1, 1 + (int)(part * (art.Making[d].Length - 1)))], o);
        if (art.Arm[d].Length > 0) Pic(art.Arm[d][ArmWay[(int)(ticks / 8) % ArmWay.Length]], o);
        if (art.Rod[d].Length > 0 && m != null)
        {
            // Der Kristall wächst im hellen Fenster. Reißt er, hängt oben der leere Hals, bis ein neuer beginnt
            if (part > 0) Pic(art.Rod[d][Math.Min(5, (int)(part * 6))], o, m.Power >= m.Spec.LeastPower ? _daylight.Bright : Colors.White);
            else if (m.Lost > 0 && !m.Working && art.TornRod[d] is { } torn) Pic(torn, o);
        }
        if (!behind) Yard();
        void Yard()
        {
            if (m is not { YardCount: > 0 }) return;
            // Liegt Großes und Kleines da, zeigt der Hof, wovon mehr da ist
            var pics = kind == EntityKind.Hall && m.Yard[0] * 2 > m.YardCount && art.Yard2[d].Length > 0 ? art.Yard2[d] : art.Yard[d];
            if (pics.Length > 0) Pic(pics[m.Spec.Yard > WorksSpec.YardRoom ? Math.Min(pics.Length - 1, (m.YardCount * pics.Length - 1) / m.Spec.Yard) : Math.Min(m.YardCount, pics.Length) - 1], o);
        }
        if (art.Crane[d].Length > 0)
        {
            float way = 0.5f - 0.5f * Mathf.Cos(ticks / (10 * World.TicksPerSecond) * Mathf.Tau); // einmal hin und her in zehn Sekunden, das geht in einem Stück genau auf
            Pic(art.Crane[d][0], o + (dir is Dir.East or Dir.West ? new Vector2(0, 78) : new Vector2(99, 0)) * way);
        }
        if (m == null) return;
        if (m.Working && art.Glow[d].Length > 0) Pic(art.Glow[d][(int)(_time / 0.15f) % art.Glow[d].Length], o, _daylight.Bright);
        if (m.Working && kind == EntityKind.Furnace) DrawSmoke(o + dir switch { Dir.East => new Vector2(170, -52), Dir.South => new(168, 12), Dir.West => new(22, -52), _ => new(168, -56) }, 0.5f);
        if (OnPole(m)) Pic(Atlas.RoofInsulator, o + Roof(kind, dir));
        if (m.Spec.HasChute) DrawChute(o, dir, m.Recipe.Out, m.Output, 1 - (1 - part) * (float)m.Recipe.Seconds / 2, m.Size); // erst fast fertig rutscht es heraus
    }

    static readonly int[] ArmWay = [0, 1, 2, 3, 2, 1];

    // ---- Windrad: Turm, darauf der Rotor. Er dreht so schnell, wie der Wind weht, aber nur, wenn Strom wegkann ----

    internal float RotorWay => _rotorWay;
    float _rotorWay, _wind = -1; // Grad, Windstärke mit weichen Übergängen

    void StepRotors(float delta)
    {
        if (Main.Stopped) return;
        _wind = _wind < 0 ? Sim.WindPercent : Mathf.Lerp(_wind, Sim.WindPercent, 1 - Mathf.Exp(-delta * 0.6f));
        _rotorWay = (_rotorWay + delta * 1.1f * _wind) % 360;
    }

    /// <summary>Bild des Rotors. Jedes Windrad steht etwas anders.</summary>
    int RotorFrame(Turbine? t)
    {
        if (t == null) return 0;
        float own = Shapes.Hash(t.X, t.Y) % 120;
        return (int)((own + (Connected(t) ? _rotorWay : 0)) / 10) % 12;
    }

    /// <summary>Hängt ein Kabel oder ein Mast daran?</summary>
    internal bool Connected(Source s)
    {
        if (s.Feeder != null) return true;
        for (var d = Dir.East; d <= Dir.North; d++) for (int i = 0; i < s.Size; i++) { var (x, y) = Edge(s.X, s.Y, s.Size, d, i); if (Sim.Wired(x, y, d)) return true; }
        return false;
    }

    /// <summary>Windrad ohne Rotor oder Batterie, mit den kurzen Leitungen zu allen Kabeln am Rand.</summary>
    void DrawHub(EntityKind kind, Vector2 o, Source? s)
    {
        if (!Atlas.Hubs.TryGetValue(kind, out var art)) return;
        Pic(art.Body, o);
        if (s is Store b && b.Level > 0.02 && art.Level.Length > 0) Pic(art.Level[Math.Min(art.Level.Length - 1, (int)(b.Level * art.Level.Length))], o, s is SandStore ? _daylight.Bright : Colors.White); // glühender Sand leuchtet
        if (s is Inverter or SandStore) DrawSunHub(o, s);
        if (s == null) { DrawRotor(kind, o, null); return; }
        for (int d = 0; d < 4; d++)
            for (int i = 0; i < Math.Min(s.Size, art.Lead[d].Length); i++)
            {
                var (x, y) = Edge(s.X, s.Y, s.Size, (Dir)d, i);
                if (Sim.Wired(x, y, (Dir)d)) { Pic(art.Lead[d][i], o); if ((Dir)d != Dir.North || i != 1 && s is not SandStore) DrawDrop(x, y, (Dir)d); } // hinten in der Mitte steht das Bauwerk davor
            }
    }

    void DrawRotor(EntityKind kind, Vector2 o, Turbine? t)
    {
        if (Atlas.Hubs.TryGetValue(kind, out var art) && art.Rotor.Length > 0) Pic(art.Rotor[RotorFrame(t) % art.Rotor.Length], o);
    }

    /// <summary>Beim Platzieren: so weit reicht der Windschatten der anderen. Nur die, die hier stören, sind deutlich.</summary>
    void DrawWindPlan(EntityKind kind, int x, int y)
    {
        static float Needs(EntityKind k) => k == EntityKind.Turbine2 ? WindRules.BigSpacing : WindRules.Spacing;
        var at = new Vector2(x, y) + Vector2.One * World.SizeOf(kind) / 2f;
        void Shade(EntityKind other, int ox, int oy)
        {
            var c = new Vector2(ox, oy) + Vector2.One * World.SizeOf(other) / 2f;
            float away = c.DistanceTo(at), full = Mathf.Max(Needs(kind), Needs(other)); // auch ein kleines nimmt dem großen Wind weg
            if (away >= full * 2.5f) return;
            var ring = new Vector2[49];
            for (int i = 0; i < ring.Length; i++) ring[i] = OnRing(c * new Vector2(TileW, TileH), i, full);
            if (away < full) DrawColoredPolygon(ring[..48], new Color(0.62f, 0.70f, 0.76f, 0.10f));
            DrawPolyline(ring, new Color(0.72f, 0.80f, 0.86f, away < full ? 0.6f : 0.18f), 3);
        }
        foreach (var t in Sim.Turbines) Shade(t.Kind, t.X, t.Y);
        foreach (var o in Sim.Orders) if (o is { Type: OrderType.Build, Kind: EntityKind.Turbine or EntityKind.Turbine2 }) Shade(o.Kind, o.X, o.Y);
    }

    // ---- Labor: kein Ein- oder Ausgang, nur der Isolator auf dem Dach. Licht heißt, es kommt Strom an ----

    void DrawLab(Vector2 o, Lab? l)
    {
        Pic(Atlas.Lab, o);
        if (l == null) return;
        if (l.Power > 0) Pic(Atlas.LabLight, o, _daylight.Bright);
        if (OnPole(l)) Pic(Atlas.RoofInsulator, o + LabRoof);
    }

    // ---- Kraftwerk 2: zwei Kammern, untere Ofenreihe für Kohle, obere für Staub ----

    void DrawPlant2(Vector2 o, Dir dir, Plant? p)
    {
        int d = (int)dir;
        DrawInlets(EntityKind.Plant2, o, dir, p, behind: true);
        Pic(Atlas.Plant2[d], o);
        DrawInlets(EntityKind.Plant2, o, dir, p, behind: false);
        if (p == null) return;
        int Level(int n) => Math.Min(3, (n * 4 - 1) / p.Spec.Capacity);
        if (p.Coal > 0) Pic(Atlas.Plant2Coal[d][Level(p.Coal)], o);
        if (p.Dust > 0) Pic(Atlas.Plant2Dust[d][Level(p.Dust)], o);
        float load = (float)p.LoadKw / Sim.MaxKwOf(p.Kind);
        if (p.AvailableKw > 0) Pic((p.Fuel == ItemType.Dust ? Atlas.Plant2Burner : Atlas.Plant2Glow)[d][Math.Clamp(Mathf.CeilToInt(load * 3) - 1, 0, 2)], o, _daylight.Bright);
        if (load > 0)
        {
            var (a, b) = dir switch
            {
                Dir.East => (new Vector2(190, -84), new Vector2(218, -66)),
                Dir.West => (new Vector2(66, -84), new Vector2(38, -66)),
                Dir.South => (new Vector2(212, 6), new Vector2(238, 6)),
                _ => (new Vector2(138, 12), new Vector2(164, 12)),
            };
            DrawSmoke(o + a, load);
            DrawSmoke(o + b, load, 0.37f);
        }
        DrawLeads(p.X, p.Y, p.Size, dir);
    }

    // ---- Kraftwerk: hinten Kohlebunker mit Trichtern, vorn Isolatoren für die Kabel ----

    void DrawPlant(Vector2 o, Dir dir, Plant? p)
    {
        int d = (int)dir, stage = Looks.Plant(Sim);
        DrawInlets(EntityKind.Plant, o, dir, p, behind: true);
        Pic(Atlas.Plant.Body[stage][d], o);
        DrawInlets(EntityKind.Plant, o, dir, p, behind: false);
        if (p == null) return;
        if (p.Coal > 0) Pic(Atlas.Plant.Stock[d][Math.Min(3, (p.Coal * 4 - 1) / Plant.CoalCapacity)], o);
        float load = (float)p.LoadKw / Sim.PlantMaxKw;
        // Glut bei dunklen Fenstern und ohne Rauch: Der Ofen ist an, aber niemand nimmt Strom ab
        if (p.AvailableKw > 0) Pic(Atlas.Plant.Load[stage][d][load > 0 ? Math.Clamp(Mathf.CeilToInt(load * 3), 1, 3) : 0], o, _daylight.Bright);
        if (load > 0)
        {
            DrawSmoke(o + Atlas.Plant.Chimney[d], load);
            var towers = Atlas.Plant.Towers[stage][d];
            for (int i = 0; i < towers.Length; i++) DrawSteam(o + towers[i], load, i * 0.37f);
        }
        DrawLeads(p.X, p.Y, p.Size, dir);
    }

    /// <summary>Dampf über den Kühltürmen: heller als Rauch, und er löst sich schnell auf.</summary>
    void DrawSteam(Vector2 mouth, float load, float phase)
    {
        const int puffs = 5;
        for (int i = 0; i < puffs; i++)
        {
            float t = (_time * 0.16f + (float)i / puffs + phase) % 1;
            Pic(Atlas.Smoke[2 + (int)(t * 4)], mouth + new Vector2(t * 26, -2 - t * (20 + 34 * load)), new Color(1.7f, 1.75f, 1.8f, Mathf.Min(1, (1 - t) * 1.6f) * (0.35f + 0.4f * load)));
        }
    }

    /// <summary>Rauch wird mit der Last dichter.</summary>
    void DrawSmoke(Vector2 mouth, float load, float phase = 0)
    {
        const int puffs = 8;
        int shown = 3 + Mathf.RoundToInt(5 * load);
        for (int i = 0; i < puffs; i++)
        {
            if (i * 5 % puffs >= shown) continue; // verteilt auslassen, damit keine Lücke entsteht
            float t = (_time * 0.22f + (float)i / puffs + phase) % 1;
            Pic(Atlas.Smoke[(int)(t * 6)], mouth + new Vector2(t * 60, -4 - t * (75 + 40 * t)), new Color(1, 1, 1, Mathf.Min(1, (1 - t) * 2.5f)));
        }
    }

    /// <summary>Kurze Leitungen vom Isolator zu jedem anliegenden Kabel.</summary>
    void DrawLeads(int x, int y, int size, Dir side)
    {
        for (int i = 0; i < size; i++)
        {
            var (cx, cy) = Edge(x, y, size, side, i);
            if (Sim.Wired(cx, cy, side)) Pic(CableLook.Lead[(int)side], new Vector2(cx * TileW, cy * TileH));
        }
    }

    /// <summary>Randfeld i einer Gebäudeseite.</summary>
    static (int x, int y) Edge(int x, int y, int n, Dir side, int i) => side switch
    {
        Dir.East => (x + n - 1, y + i), Dir.West => (x, y + i), Dir.South => (x + i, y + n - 1), _ => (x + i, y),
    };
}
