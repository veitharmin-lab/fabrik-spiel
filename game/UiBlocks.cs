using Godot;

namespace Fabrik;

/// <summary>
/// Fertige Bausteine für Karten im Katalog, in der Forschung und bei Verträgen, damit Kosten und Voraussetzungen überall gleich aussehen.
/// Die Schriftstufen dazu stehen in UiTheme (Title, Effect, Need, Cost). Klicks gehen durch sie hindurch.
/// </summary>
public static partial class UiBlocks
{
    static TextureRect Sign(string name) => new() { Texture = UiTheme.Picture(name), StretchMode = TextureRect.StretchModeEnum.KeepCentered, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };

    /// <summary>Was es kostet: dunkles Schild mit Zeichen. Reicht es nicht, wird es blass.</summary>
    public sealed partial class CostTag : PanelContainer
    {
        /// <summary>Zeichen für Geld und für Stücke, die fertig aus der Fabrik kommen.</summary>
        public const string Money = "zeichen_geld", Stock = "zeichen_lager";
        readonly Label _text = new() { ThemeTypeVariation = UiTheme.Cost, MouseFilter = MouseFilterEnum.Ignore };
        readonly TextureRect _sign = Sign(Money);
        string _shown = Money;

        public CostTag()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = UiTheme.Sunk, ContentMarginLeft = 8, ContentMarginRight = 10, ContentMarginTop = 2, ContentMarginBottom = 4 });
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 8);
            AddChild(row);
            row.AddChild(_sign);
            row.AddChild(_text);
        }

        public void Set(string text, bool enough, string sign = Money)
        {
            _text.Text = text;
            _text.SelfModulate = enough ? Colors.White : new Color(0.66f, 0.66f, 0.66f);
            _sign.SelfModulate = _text.SelfModulate;
            if (sign == _shown) return;
            _sign.Texture = UiTheme.Picture(_shown = sign);
        }
    }

    /// <summary>Was noch fehlt: Schloss und ein Satz, darunter wie weit man ist. Ist es erfüllt, steht dort ein Haken und der Balken fällt weg.</summary>
    public sealed partial class NeedRow : VBoxContainer
    {
        static readonly Texture2D Locked = UiTheme.Picture("zeichen_schloss"), Met = UiTheme.Picture("zeichen_haken");
        readonly Label _text = new() { ThemeTypeVariation = UiTheme.Need, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        readonly TextureRect _sign = Sign("zeichen_schloss");
        readonly ProgressBar _bar = new() { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 12), MouseFilter = MouseFilterEnum.Ignore };

        public NeedRow()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            AddThemeConstantOverride("separation", 6);
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 8);
            AddChild(row);
            row.AddChild(_sign);
            row.AddChild(_text);
            AddChild(_bar);
        }

        public string Text => _text.Text;

        /// <param name="need">0: ohne Balken</param>
        public void Set(string text, bool met, long done = 0, long need = 0)
        {
            _text.Text = text;
            _sign.Texture = met ? Met : Locked;
            _bar.Visible = !met && need > 1; // ein Balken, der nur leer oder voll sein kann, sagt nichts
            _bar.MaxValue = need;
            _bar.Value = done;
        }
    }
}
