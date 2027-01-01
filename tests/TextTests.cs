using static Fabrik.Sim.Texts;
using System.Globalization;
using System.Text.RegularExpressions;
using Fabrik.Sim;

/// <summary>Zweisprachigkeit: Suche, Platzhalter, Zahlen, und dass die Sprache nie in Spielstand oder Prüfsumme gerät.</summary>
static class TextTests
{
    public static void Run(Action<string, bool, string> check)
    {
        void Is(string name, string got, string want) => check(name, got == want, got == want ? "" : $"„{got}“ statt „{want}“");
        double mw = 1840.5; int n = 3;
        try
        {
            Languages.Use(Language.German);
            Is("Deutsch bleibt, wie es im Code steht", T("Neues Spiel") + T($"{mw:N1} MW") + Low("Minen") + Up("wartet"), "Neues Spiel1.840,5 MWMinenwartet");

            var eve = new DateTime(2026, 3, 24, 18, 3, 0);
            Is("Datum und Zahlen brauchen das Betriebssystem nicht", eve.ToString("d. MMMM, HH:mm") + $" {-1234567.5:N1} {0.5:P0} {1234:N0} {1.25}", "24. März, 18:03 -1.234.567,5 50 % 1.234 1,25");

            Languages.Use(Language.English);
            Is("Und auf Englisch", eve.ToString("d MMMM, HH:mm") + $" {-1234567.5:N1} {0.5:P0} {1234:N0} {1.25}", "24 March, 18:03 -1,234,567.5 50% 1,234 1.25");
            Is("Einfacher Text", T("Neues Spiel"), "New game");
            Is("Ohne Übersetzung bleibt es deutsch", T("Gibt es nicht im Spiel"), "Gibt es nicht im Spiel");
            check("Und fällt beim Prüfen auf", Languages.Missing.Contains("Gibt es nicht im Spiel"), "");
            Is("Werte und Zahlen", T($"{1234:N0} $ pro Minute"), "$1,234 per minute");
            Is("Gleiches Wort, andere Bedeutung", T("Mast") + ", " + T("Mast", "Fernleitung"), "Pole, Tower");
            Is("Mit Werten und Bedeutung", T($"in {T("10 min")}", "Zeitraum"), "last 10 min");
            Is("Klein mitten im Satz", Low("Mines") + Low("MW") + Low(""), "minesMW");
            Is("Groß am Anfang", Up("waiting") + Up("kW") + Up(""), "WaitingkW");
            string F(string format, params object?[] values) => string.Format(TextFormat.Now, format, values);
            Is("Einzahl und Mehrzahl", F("{0} {0:?mirror|mirrors}, {1} {1:?town|towns}", 1, n), "1 mirror, 3 towns");
            Is("Klein und groß in der Übersetzung", F("{0:low} {1:cap} {2:0.0}", "Wind", "sun", 1.25), "wind Sun 1.3");

            var table = Languages.Read("en");
            var broken = new List<string>();
            foreach (var (german, english) in table)
            {
                // Mit lauter Einsen gefüllt darf keine Übersetzung abstürzen
                try { F(english.Replace("{0:low}", "{0}"), Enumerable.Repeat<object?>(1, 12).ToArray()); } catch (FormatException) { if (german.Contains('{')) broken.Add(german); }
            }
            check($"Alle {table.Count} Übersetzungen lassen sich füllen", broken.Count == 0, string.Join(" | ", broken.Take(5)));

            var names = new HashSet<string>(); var german2 = new List<string>();
            for (int seed = 1; seed <= 12; seed++)
                foreach (var layer in Enum.GetValues<Layer>())
                    foreach (var p in BoardGenerator.Generate(seed, layer, (Climate)(seed % 6), 1500).Places) if (Regex.IsMatch(p.Title, "[äöüß]")) german2.Add($"{p.Name}: {p.Title}");
            check("Ortsnamen sind übersetzt", german2.Count == 0, string.Join(", ", german2.Take(5)));

            // Dieselbe Welt, einmal in jeder Sprache
            (ulong, string) Play(Language language)
            {
                Languages.Use(language);
                var w = World.NewRegion(3, Biomes.Find("wiese"), Difficulty.Normal);
                w.Credit(50_000);
                for (int i = 0; i < 4000; i++) w.Step();
                return ((ulong)w.Checksum(), Regex.Replace(SaveGame.Write(w), "\"Saved\":\"[^\"]*\"", ""));
            }
            var (a, b) = (Play(Language.German), Play(Language.English));
            check("Gleiches Spiel in beiden Sprachen", a.Item1 == b.Item1, "");
            check("Gleicher Spielstand in beiden Sprachen", a.Item2 == b.Item2, "");
        }
        finally { Languages.Use(Language.German); }
    }
}
