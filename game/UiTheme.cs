using Godot;

namespace Fabrik;

/// <summary>
/// Aussehen der Oberfläche im Material „Stahl“, ein gemeinsames Theme für alles. Farben und Regeln stehen in ui/ui-material.md.
/// </summary>
public static class UiTheme
{
    const string Folder = "res://game/ui/";
    const int Scale = 2; // ein Bildpixel = 2 x 2 Einheiten, wie in der Welt
    /// <summary>Namen für Sonderformen, zu setzen als ThemeTypeVariation.</summary>
    public const string ToolButton = "Werkzeug", LowButton = "Niedrig", Title = "Titel", Money = "Geld", Tip = "Hinweis", Name = "Name", KeyCap = "Taste";
    /// <summary>
    /// Vier Stufen, an denen man auf jeder Karte dasselbe erkennt: was es ist (Title), was es bringt (Effect), was davor noch fehlt (Need), was es kostet (Cost).
    /// Kosten und Voraussetzung baut UiBlocks fertig zusammen.
    /// </summary>
    public const string Effect = "Wirkung", Need = "Voraussetzung", Cost = "Kosten";

    public static readonly Color Surface = new("262d35"), Text = new("e2dfd2"), Muted = new("b0b5b1");
    public static readonly Color Bright = new("f4f1e6"), Off = new("949b9b"), Sunk = new("14181d");
    public static readonly Font Medium = LoadFont("Barlow-Medium.ttf"), SemiBold = LoadFont("Barlow-SemiBold.ttf");
    public static readonly Theme Shared = Build();

    static Theme Build()
    {
        var t = new Theme { DefaultFont = Medium, DefaultFontSize = 18 };
        t.SetColor("font_color", "Label", Muted);
        t.SetStylebox("panel", "PanelContainer", Frame());

        t.SetStylebox("normal", "Button", Key("knopf"));
        t.SetStylebox("hover", "Button", Key("knopf_maus"));
        t.SetStylebox("pressed", "Button", Key("knopf_gedrueckt"));
        t.SetStylebox("hover_pressed", "Button", Key("knopf_gedrueckt"));
        t.SetStylebox("disabled", "Button", Key("knopf_aus"));
        t.SetStylebox("focus", "Button", new StyleBoxEmpty());
        t.SetFont("font", "Button", SemiBold);
        t.SetConstant("h_separation", "Button", 10);
        t.SetColor("font_color", "Button", Text);
        foreach (var state in new[] { "hover", "pressed", "hover_pressed", "focus" }) t.SetColor($"font_{state}_color", "Button", Bright);
        t.SetColor("font_disabled_color", "Button", Off);
        t.SetColor("icon_disabled_color", "Button", new Color(0.8f, 0.8f, 0.8f, 0.7f)); // sonst verschwinden dunkle Bilder

        t.SetTypeVariation(ToolButton, "Button"); // das Werkzeug in der Hand bleibt hell umrandet
        t.SetStylebox("pressed", ToolButton, Key("knopf_gewaehlt"));
        t.SetStylebox("hover_pressed", ToolButton, Key("knopf_gewaehlt"));
        t.SetTypeVariation(LowButton, "Button"); // für lange Listen
        foreach (var (state, look) in new[] { ("normal", "knopf"), ("hover", "knopf_maus"), ("pressed", "knopf_gedrueckt"), ("hover_pressed", "knopf_gedrueckt"), ("disabled", "knopf_aus") })
        {
            var low = Key(look);
            (low.ContentMarginTop, low.ContentMarginBottom) = (2, 6);
            t.SetStylebox(state, LowButton, low);
        }

        foreach (var state in new[] { "normal", "focus", "read_only" }) t.SetStylebox(state, "LineEdit", new StyleBoxFlat { BgColor = new("14181d"), ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 6, ContentMarginBottom = 6 });
        t.SetColor("font_color", "LineEdit", Text);
        t.SetColor("caret_color", "LineEdit", Text);
        t.SetColor("font_placeholder_color", "LineEdit", Off);

        Label(Title, 24);
        Label(Money, 34);
        Label(Name, 20);
        Label(KeyCap, 18);
        Label(Effect, 20);
        t.SetColor("font_color", Effect, Bright);
        t.SetConstant("line_spacing", Effect, -2); // zweizeilig noch ein Block
        Label(Cost, 18);
        Label(Need, 18);
        t.SetFont("font", Need, Medium);
        t.SetColor("font_color", Need, Muted);
        t.SetStylebox("normal", KeyCap, new StyleBoxFlat { BgColor = Surface, ContentMarginLeft = 6, ContentMarginRight = 6 });
        t.SetStylebox("background", "ProgressBar", new StyleBoxFlat { BgColor = new("14181d"), BorderColor = Surface });
        t.SetStylebox("fill", "ProgressBar", new StyleBoxFlat { BgColor = new("9aa9b2") });
        t.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = new Color(Muted, 0.35f), Thickness = 2 });
        Label(Tip, 18);
        t.SetStylebox("normal", Tip, new StyleBoxFlat { BgColor = Surface, ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 5, ContentMarginBottom = 6 });
        void Label(string name, int size)
        {
            t.SetTypeVariation(name, "Label");
            t.SetFont("font", name, SemiBold);
            t.SetFontSize("font_size", name, size);
            t.SetColor("font_color", name, Text);
        }

        // Dialogfenster: Der Rahmen reicht über das Fenster hinaus und trägt oben den Titel
        var window = Frame();
        (window.ExpandMarginLeft, window.ExpandMarginTop, window.ExpandMarginRight, window.ExpandMarginBottom) = (16, 52, 16, 20);
        t.SetStylebox("embedded_border", "Window", window);
        t.SetStylebox("embedded_unfocused_border", "Window", window);
        t.SetFont("title_font", "Window", SemiBold);
        t.SetFontSize("title_font_size", "Window", 24);
        t.SetColor("title_color", "Window", Text);
        t.SetConstant("title_height", "Window", 40);
        t.SetConstant("close_h_offset", "Window", 24);
        t.SetConstant("close_v_offset", "Window", 32);
        t.SetIcon("close", "Window", Picture("zeichen_schliessen"));
        t.SetIcon("close_pressed", "Window", Picture("zeichen_schliessen"));
        t.SetStylebox("panel", "AcceptDialog", new StyleBoxFlat { BgColor = Surface, ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6 });
        return t;
    }

    /// <summary>Die untersten 2 Zeilen des Rahmenbilds sind Schatten, innen bleibt der Abstand gleich.</summary>
    static StyleBoxTexture Frame() => Box("rahmen_stahl", 8, 10);

    internal static StyleBoxTexture Key(string name)
    {
        var box = Box(name, 5, 5);
        (box.ContentMarginLeft, box.ContentMarginRight, box.ContentMarginTop, box.ContentMarginBottom) = (14, 14, 6, 10); // unten sitzt die Kante des Knopfs
        return box;
    }

    static StyleBoxTexture Box(string name, int margin, int bottom) => new()
    {
        Texture = Picture(name),
        TextureMarginLeft = margin * Scale, TextureMarginTop = margin * Scale, TextureMarginRight = margin * Scale, TextureMarginBottom = bottom * Scale,
    };

    /// <summary>
    /// Bild in doppelter Größe. Godot vergrößert Ränder nicht mit, und schon vergrößert bleiben die Pixel auch
    /// scharf, wenn das Fenster krumm skaliert. Mit Breite und Höhe wird es mittig auf eine Fläche gesetzt.
    /// </summary>
    public static ImageTexture Picture(string name, int width = 0, int height = 0)
    {
        var img = new Image();
        var err = img.LoadPngFromBuffer(FileAccess.GetFileAsBytes($"{Folder}{name}.png")); // ohne Import durch den Editor, wie beim Atlas
        if (err != Error.Ok) throw new System.InvalidOperationException($"{name}.png lässt sich nicht laden: {err}");
        img.Convert(Image.Format.Rgba8);
        if (width > 0)
        {
            var area = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
            area.BlitRect(img, new Rect2I(Vector2I.Zero, img.GetSize()), (new Vector2I(width, height) - img.GetSize()) / 2);
            img = area;
        }
        img.Resize(img.GetWidth() * Scale, img.GetHeight() * Scale, Image.Interpolation.Nearest);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>Dasselbe Bild in Grau, für Gesperrtes.</summary>
    public static ImageTexture Gray(string name) => Recolored(name, c => { float l = c.Luminance * 0.72f; return new Color(l, l, l, c.A); });
    /// <summary>Nur der Umriss, für alles, was noch weiter weg ist.</summary>
    public static ImageTexture Black(string name) => Recolored(name, c => new Color(0.04f, 0.05f, 0.06f, c.A));

    static ImageTexture Recolored(string name, System.Func<Color, Color> paint)
    {
        var img = Picture(name).GetImage();
        for (int y = 0; y < img.GetHeight(); y++)
            for (int x = 0; x < img.GetWidth(); x++) img.SetPixel(x, y, paint(img.GetPixel(x, y)));
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>Alle Ziffern gleich breit, sonst zappelt das Geld.</summary>
    static FontVariation LoadFont(string file) => new()
    {
        BaseFont = new FontFile { Data = FileAccess.GetFileAsBytes(Folder + file) },
        SpacingSpace = 2, // Barlows Leerzeichen ist sehr schmal
        OpentypeFeatures = new Godot.Collections.Dictionary { [TextServerManager.GetPrimaryInterface().NameToTag("tnum")] = 1 },
    };
}
