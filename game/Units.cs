using System;

namespace Fabrik;

/// <summary>
/// Echte Einheiten für alle Texte. Die Simulation zählt weiter in Stück, Feldern und kW, umgerechnet wird nur hier.
/// </summary>
public static class Units
{
    public const double KgPerPiece = 1;    // ein Stück Kohle oder ein Haufen Staub
    public const double MetersPerCell = 5; // Kantenlänge eines Feldes

    static readonly string[] Watts = { "kW", "MW", "GW" }, Masses = { "kg", "t", "kt" }, Meters = { "m", "km", "km" };

    /// <summary>Hält Zahl und Einheit in einer Zeile zusammen, für Sätze, die umbrechen: Zwischen beiden steht dann ein Leerzeichen, an dem keine Zeile endet.</summary>
    public static string Together(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"(?<=\d) (?=(\$|[kMG]W|MWh|kg|k?t|s|min|Std|h|%)(?![\p{L}\d]))", "\u00a0").Replace("+$", "+\u2060$").Replace("−$", "−\u2060$"); // im Englischen steht das Vorzeichen vor dem Dollar

    public static string Power(double kw) => Write(kw, null, Watts, "", 1);
    /// <summary>„2,6 von 4 MW“, oder nur „4 MW“, wenn nichts fehlt.</summary>
    public static string Power(double kw, double of) => Write(kw, of, Watts, "", 1);
    /// <summary>Was mindestens nötig ist, aufgerundet: ab 1 MW auf 100 kW genau, ab 10 MW ohne Komma, ab 1 GW auf 10 MW genau. Wer so viel liefert, dem reicht es sicher.</summary>
    public static string AtLeast(int kw) => Write(RoundUp(kw), null, Watts, "", 2);
    /// <summary>Dieselbe Zahl in kW, damit Summen aus gerundeten Werten aufgehen.</summary>
    public static int RoundUp(int kw)
    {
        int step = kw < 1000 ? 1 : kw < 10_000 ? 100 : kw <= 999_000 ? 1000 : 10_000;
        return (int)(((long)kw + step - 1) / step * step);
    }
    public static string Mass(double pieces) => Write(pieces * KgPerPiece, null, Masses, "", 2);
    /// <summary>Immer beide Zahlen, auch wenn sie gleich sind: „24 von 24 kg“.</summary>
    public static string Filled(double pieces, double of) => Write(pieces * KgPerPiece, of * KgPerPiece, Masses, "", 2, true);
    public static string Filled(double kw, double of, bool power) => power ? Write(kw, of, Watts, "", 1, true) : Filled(kw, of);
    public static string Rate(double perSecond) => Write(perSecond * KgPerPiece, null, Masses, "/s", 2);
    public static string Rate(double perSecond, double of) => Write(perSecond * KgPerPiece, of * KgPerPiece, Masses, "/s", 2);
    /// <summary>Stück pro Minute, nur die Zahl: „2 von 3“.</summary>
    public static string PerMinute(double perSecond, double of)
    {
        string now = (perSecond * 60).ToString("0.#"), all = (of * 60).ToString("0.#");
        return now == all ? now : T($"{now} von {all}");
    }
    public static string Energy(double kwh) => Write(kwh, null, Watts, "h", 2);
    public static string Energy(double kwh, double of) => Write(kwh, of, Watts, "h", 2, true);
    /// <summary>Verlust in Millionsteln je Feld als Prozent je Kilometer.</summary>
    public static string LossPerKm(int ppm) => T($"{ppm / 10_000.0 * 1000 / MetersPerCell:0.#} % je km");
    public static string Length(double cells) => Write(cells * MetersPerCell, null, Meters, "", 1);

    /// <summary>„24. Dezember, 18:03 Uhr“</summary>
    public static string Day(DateTime when) => when.ToString(T("d. MMMM, HH:mm")) + T(" Uhr");

    /// <summary>Die Einheit steht einmal am Ende und richtet sich nach dem größeren Wert.</summary>
    static string Write(double value, double? of, string[] units, string per, int digits, bool both = false)
    {
        double most = Math.Max(Math.Abs(value), Math.Abs(of ?? 0));
        int step = most >= 999_999.5 ? 2 : most >= 999.5 ? 1 : 0;
        double scale = Math.Pow(1000, step);
        string format = "#,0." + new string('#', step == 0 && units == Watts ? 0 : digits);
        string now = (value / scale).ToString(format), all = ((of ?? value) / scale).ToString(format);
        return (now == all && !both ? now : T($"{now} von {all}")) + $" {units[step]}{per}";
    }
}
