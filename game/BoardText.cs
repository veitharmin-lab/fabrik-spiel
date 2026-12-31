using System;
using Fabrik.Sim;

namespace Fabrik;

/// <summary>Zahlen für Land, Kontinent und Planet. Gerechnet wird dort in MW, MW mal Sekunde und Dollar.</summary>
public static class BoardText
{
    static readonly string[] Watts = ["MW", "GW", "TW"];

    public static string Mw(double mw) => Write(mw, null);
    /// <summary>„22,6 von 23,1 GW“, beide in derselben Einheit. Sind sie gleich, nur eine Zahl.</summary>
    public static string Mw(double mw, double of) => Write(mw, of);

    static string Write(double value, double? of)
    {
        double most = Math.Max(Math.Abs(value), Math.Abs(of ?? 0));
        int step = most >= 999_500 ? 2 : most >= 999.5 ? 1 : 0;
        double scale = Math.Pow(1000, step);
        string format = step == 0 ? "#,0" : "#,0.#", now = (value / scale).ToString(format), all = ((of ?? value) / scale).ToString(format);
        return $"{(now == all ? now : T($"{now} von {all}"))} {Watts[step]}";
    }

    /// <summary>„96.000 $“, ab einer Million „1,5 Mio. $“, ab einer Milliarde „1,2 Mrd. $“.</summary>
    public static string Money(long dollars) => Math.Abs(dollars) switch
    {
        >= 999_500_000 => T($"{dollars / 1e9:#,0.##} Mrd. $"),
        >= 999_950 => T($"{dollars / 1e6:#,0.#} Mio. $"),
        _ => T($"{dollars:#,0} $"),
    };

    /// <summary>„40 s“, „2 min 10 s“, „12 min“. Eine Sekunde im Spiel ist eine Sekunde am Bildschirm.</summary>
    public static string Time(double seconds)
    {
        int s = (int)Math.Round(seconds);
        return s < 60 ? T($"{s} s") : s % 60 == 0 || s >= 600 ? T($"{s / 60} min") : T($"{s / 60} min {s % 60} s");
    }

    public static string Km(Board b, int hundredths) => T($"{(long)hundredths * b.Spec.KmPerCell / 100:#,0} km");

    /// <summary>Wie die Heimat auf dieser Ebene heißt.</summary>
    public static string Home(Layer l) => l switch { Layer.Country => T("deine Region"), Layer.Continent => T("dein Land"), _ => T("dein Kontinent") };
}
