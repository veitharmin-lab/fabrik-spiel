using System.Text.Json;
using Fabrik.Sim;

/// <summary>Grundriss als JSON für den Look und für Bilder. Koordinaten in Feldern ab der linken oberen Ecke der Stadt.</summary>
static class LayoutJson
{
    static readonly string[] Grounds = ["", "strasse", "platz", "hof", "garten"], Dirs = ["E", "S", "W", "N"];

    public static string Write(MapData m, CityLayout l)
    {
        const int edge = 12; // so viel Gelände drumherum
        var ground = new List<object>();
        for (int y = 0; y < l.Height; y++) for (int x = 0; x < l.Width; x++)
            if (l.Ground[y * l.Width + x] is var g and not CityGround.None) ground.Add(new { x, y, art = Grounds[(int)g] });
        var land = new List<string>();
        for (int y = l.Y - edge; y < l.Y + l.Height + edge; y++)
            land.Add(string.Concat(Enumerable.Range(l.X - edge, l.Width + 2 * edge).Select(x => m.InBounds(x, y) ? ".WwFs=K"[(int)m[x, y]] : ' ')));
        return JsonSerializer.Serialize(new
        {
            typ = l.Type, biom = m.Biome.Id, seed = m.Seed, karteX = l.X, karteY = l.Y, breite = l.Width, hoehe = l.Height,
            boden = ground,
            baufelder = l.Lots.Select(b => new { x = b.X, y = b.Y, b = b.W, t = b.H, bauart = b.Kind, variante = b.Variant }),
            anschluesse = l.Sockets.Select(s => new { x = s.X, y = s.Y, richtung = Dirs[(int)s.Dir] }),
            schmuck = l.Decor.Select(d => new { x = d.X, y = d.Y, art = d.Kind }),
            gelaendeRand = edge, gelaendeZeichen = ". Wiese, W Wald, w Wasser, F Fels, s Straße, = Brücke, K Kohle", gelaende = land,
        }, new JsonSerializerOptions { WriteIndented = false, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }
}
