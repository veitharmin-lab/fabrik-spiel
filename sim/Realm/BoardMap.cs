using System.Text;

namespace Fabrik.Sim;

/// <summary>Zusammenhängendes Vorkommen. Alle Werke daran teilen sich den Vorrat.</summary>
public sealed class Field(Deposit kind, int[] cells, long max)
{
    public readonly Deposit Kind = kind;
    /// <summary>In dieser Reihenfolge wird abgebaut.</summary>
    public readonly int[] Cells = cells;
    /// <summary>Vorrat in MW mal Sekunde, bei Erdwärme die Wärme im Boden.</summary>
    public readonly long Max = max;
    public long Left { get; internal set; } = max;
    public int Percent => (int)(Left * 100 / Max);
    /// <summary>So viele Felder sind schon ausgebaggert.</summary>
    public int Dug => Kind == Deposit.Coal ? Cells.Length - (int)((Left * Cells.Length + Max - 1) / Max) : 0;
    public bool Empty => Left <= 0;
}

/// <summary>Karte einer Ebene: Gelände, Flüsse, Vorkommen und Orte. Ändert sich nach dem Erzeugen nicht mehr.</summary>
public sealed class BoardMap
{
    public readonly LayerSpec Spec;
    public readonly int Width, Height;
    public readonly Ground[] Ground;
    /// <summary>Wasser im Fluss, 0 = keiner.</summary>
    public readonly byte[] River;
    /// <summary>Wohin der Fluss von hier fließt, -1 = nirgends.</summary>
    public readonly short[] RiverTo;
    /// <summary>Wie gut ein Staudamm hier wäre, in Prozent.</summary>
    public readonly byte[] Dam;
    /// <summary>Höhe über dem Meer, 0 bis 255. Für Schatten und Flüsse.</summary>
    public readonly byte[] Relief;
    /// <summary>Zu welchem Ort das Feld gehört, 255 = zu keinem.</summary>
    public readonly byte[] Owner;
    /// <summary>Nummer in Fields plus eins, 0 = kein Vorkommen.</summary>
    public readonly byte[] FieldAt;
    public readonly List<Field> Fields = new();
    public readonly List<PlaceSite> Places = new();
    /// <summary>Wo der Ausschnitt auf der Kugel liegt, Mitte in Grad.</summary>
    public double Lon { get; internal set; }
    public double Lat { get; internal set; }

    public BoardMap(LayerSpec spec)
    {
        Spec = spec; (Width, Height) = (spec.Width, spec.Height);
        int n = Width * Height;
        Ground = new Ground[n]; River = new byte[n]; RiverTo = new short[n]; Dam = new byte[n]; Relief = new byte[n]; Owner = new byte[n]; FieldAt = new byte[n];
        Array.Fill(RiverTo, (short)-1); Array.Fill(Owner, (byte)255);
    }

    public int Count => Ground.Length;
    public int X(int cell) => cell % Width;
    public int Y(int cell) => cell / Width;
    /// <summary>Nummer des Felds oder -1 außerhalb. Auf dem Planeten geht es rechts herum weiter.</summary>
    public int Cell(int x, int y)
    {
        if (y < 0 || y >= Height) return -1;
        if (Spec.Wraps) x = (x % Width + Width) % Width;
        return x < 0 || x >= Width ? -1 : y * Width + x;
    }

    /// <summary>Alle Felder im Abstand bis r, ohne die Mitte.</summary>
    public IEnumerable<int> Around(int cell, int r = 1)
    {
        int cx = X(cell), cy = Y(cell);
        for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
                if ((x != cx || y != cy) && Cell(x, y) is >= 0 and var c) yield return c;
    }

    public bool IsWater(int cell) => Ground[cell] is Fabrik.Sim.Ground.Sea or Fabrik.Sim.Ground.Lake;
    public Field? FieldOn(int cell) => FieldAt[cell] == 0 ? null : Fields[FieldAt[cell] - 1];
    public bool HasWater(int cell) => River[cell] > 0 || Around(cell).Any(c => River[c] > 0 || IsWater(c));
    public bool IsCoast(int cell) => !IsWater(cell) && Around(cell).Any(c => Ground[c] == Fabrik.Sim.Ground.Sea);

    /// <summary>Breitengrad einer Zeile.</summary>
    public double LatOf(double y) => Spec.Layer == Layer.Planet ? 90 - (y + 0.5) * 180 / Height : Lat - (y + 0.5 - Height / 2.0) * Spec.KmPerCell / PlanetShape.KmPerDegree;
    public double LonOf(double x)
    {
        if (Spec.Layer == Layer.Planet) return Lon + (x + 0.5) * 360 / Width - 180;
        return Lon + (x + 0.5 - Width / 2.0) * Spec.KmPerCell / (PlanetShape.KmPerDegree * PlanetShape.SinCos(Lat).Cos);
    }

    /// <summary>Entfernung zweier Felder in Hundertsteln eines Felds. Auf der Kugel werden die Wege zu den Polen hin kürzer.</summary>
    public int Distance(int a, int b)
    {
        long dx = Math.Abs(X(a) - X(b)) * 100, dy = Math.Abs(Y(a) - Y(b)) * 100;
        if (Spec.Wraps)
        {
            dx = Math.Min(dx, Width * 100 - dx);
            dx = dx * Fixed.Cos((int)(((long)Y(a) + Y(b) + 1 - Height) * 250 / Height)) / Fixed.One;
        }
        return (int)Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// Wo diese Karte in der nächstgrößeren liegt: linke obere Ecke und Größe in deren Feldern. Beim Rauszoomen schrumpft sie genau dorthin.
    /// </summary>
    public (double X, double Y, double Width, double Height) FrameIn(BoardMap upper)
    {
        double k = (double)Spec.KmPerCell / upper.Spec.KmPerCell, x, y;
        if (upper.Spec.Layer == Layer.Planet) { x = (Lon - upper.Lon + 180) * upper.Width / 360; y = (90 - Lat) * upper.Height / 180; }
        else
        {
            x = upper.Width / 2.0 + (Lon - upper.Lon) * PlanetShape.KmPerDegree * PlanetShape.SinCos(upper.Lat).Cos / upper.Spec.KmPerCell;
            y = upper.Height / 2.0 - (Lat - upper.Lat) * PlanetShape.KmPerDegree / upper.Spec.KmPerCell;
        }
        return (x - Width * k / 2, y - Height * k / 2, Width * k, Height * k);
    }

    // ---- Spielstand: jede Karte als ein paar kurze Texte ----

    internal string[] Pack() =>
    [
        string.Concat(Ground.Select(g => (char)('a' + (int)g))), Convert.ToBase64String(River), Convert.ToBase64String(RiverTo.SelectMany(BitConverter.GetBytes).ToArray()),
        Convert.ToBase64String(Dam), Convert.ToBase64String(Relief), Convert.ToBase64String(Owner),
    ];

    internal void Unpack(string[] d)
    {
        if (d.Length != 6 || d[0].Length != Count) throw new InvalidDataException("Landkarte passt nicht zur Ebene");
        for (int i = 0; i < Count; i++) Ground[i] = (Ground)(d[0][i] - 'a');
        Copy(d[1], River); Copy(d[3], Dam); Copy(d[4], Relief); Copy(d[5], Owner);
        var to = Convert.FromBase64String(d[2]);
        for (int i = 0; i < Count; i++) RiverTo[i] = BitConverter.ToInt16(to, i * 2);
        static void Copy(string text, byte[] target) { var b = Convert.FromBase64String(text); if (b.Length != target.Length) throw new InvalidDataException("Landkarte ist unvollständig"); b.CopyTo(target, 0); }
    }

    internal void AddField(Field f)
    {
        Fields.Add(f);
        foreach (int c in f.Cells) FieldAt[c] = (byte)Fields.Count;
    }

    /// <summary>Grobes Bild als Text, für Prüfläufe.</summary>
    public string Sketch()
    {
        var s = new StringBuilder();
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int c = y * Width + x;
                int place = Places.FindIndex(p => p.X == x && p.Y == y);
                s.Append(place >= 0 ? (char)('0' + place) : FieldOn(c) is { } f ? "?KGOE"[(int)f.Kind] : River[c] > 0 ? '~' : ".o,f^Md*"[(int)Ground[c]]);
            }
            s.Append('\n');
        }
        return s.ToString();
    }
}

/// <summary>Ein Ort, wie ihn der Generator festlegt.</summary>
public sealed record PlaceSite(int X, int Y, string Name, PlaceType Type, Climate Climate, int StartMw, int GoalMw, int Price, Law Law)
{
    /// <summary>Der Name in der eingestellten Sprache. Name selbst bleibt deutsch, so steht er im Spielstand.</summary>
    public string Title => PlaceNames.Shown(Name);
}
