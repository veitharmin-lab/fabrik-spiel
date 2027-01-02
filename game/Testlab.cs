using System;
using System.IO;
using System.Linq;
using Fabrik.Sim;
using Fabrik.Testlabor;
using Godot;

namespace Fabrik;

/// <summary>
/// Das Testlabor im laufenden Programm: Start mit --labor. Jede Partie hat ihren eigenen Ordner mit Spielstand und Sicherungen, das gewöhnliche Spiel und seine
/// Einstellungen fasst es nie an. Die Vorlagen liegen in testlabor/ neben dem Programm oder im Repository. Regeln: testlabor/LIESMICH.md.
/// </summary>
public static class Testlab
{
    /// <summary>Die Partie, die gerade läuft. Bleibt über einen Neustart der Szene hinweg stehen.</summary>
    internal static LabGame? Current;
    internal static LabCatalog? Catalog;
    /// <summary>Wo Partien und eigene Einstellungen liegen.</summary>
    internal static string Root = ProjectSettings.GlobalizePath("user://testlabor");
    internal static string Games => Path.Combine(Root, "partien");

    static string? Argument(string name) => OS.GetCmdlineUserArgs().Where(a => a == name || a.StartsWith(name + "=")).Select(a => a.Length > name.Length ? a[(name.Length + 1)..] : "").FirstOrDefault();
    public static bool Asked => Argument("--labor") != null;

    /// <summary>Neben dem fertigen Programm, sonst im Repository. --labor-ordner= zeigt auf einen anderen.</summary>
    internal static string FindFolder() => Argument("--labor-ordner") is { Length: > 0 } other ? other
        : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "testlabor") is var beside && File.Exists(Path.Combine(beside, "katalog.json")) ? beside : ProjectSettings.GlobalizePath("res://testlabor");

    /// <summary>Einstellungen, Katalog und was auf der Befehlszeile stand. Falsch, wenn das Programm gleich wieder endet.</summary>
    internal static bool Prepare(Node scene)
    {
        Directory.CreateDirectory(Root);
        Settings.TakeOver(Path.Combine(Root, "einstellungen.cfg")); Settings.Load(Path.Combine(Root, "einstellungen.cfg"));
        if (Catalog != null) return true; // Neustart der Szene, die Befehlszeile galt nur beim ersten Mal
        if (Languages.Parse(Argument("--sprache")) is { } spoken) Settings.SetLanguage(spoken);
        try { Catalog = LabCatalog.Load(FindFolder()); } catch (Exception e) { GD.PrintErr($"Katalog des Testlabors: {e.Message}"); }
        string wish = Argument("--labor")!;
        bool End(int code) { scene.GetTree().Quit(code); return false; }
        if (Catalog == null) { GD.PrintErr($"Kein Testlabor in {FindFolder()}"); return wish == "" || End(2); } // ohne Wunsch sagt es auch der Bildschirm
        if (wish == "") return true;
        if (wish == "liste") { foreach (var e in Catalog.Entries) GD.Print($"{e.Id,-12} {Catalog.Groups[e.Gruppe]} · {e.Titel}: {e.Frage}"); return End(0); }
        if (wish == "weiter") { if (Saved() is [var last, ..]) return Open(last); GD.PrintErr("Es gibt noch keine Partie"); return End(2); }
        if (Catalog.Find(wish) is not { } entry) { GD.PrintErr($"Vorlage „{wish}“ gibt es nicht, --labor=liste zeigt alle"); return End(2); }
        try
        {
            long? money = Argument("--geld") is { } m ? long.Parse(m) : null;
            (int, int)? at = Argument("--ort") is { } o && o.Split('x') is [var x, var y] ? (int.Parse(x), int.Parse(y)) : null;
            Open(Begin(entry, money, at, Argument("--titel")));
            GD.Print($"Partie: {Current!.Folder}");
            return true;
        }
        catch (Exception e) when (e is ArgumentException or FormatException or OverflowException or IOException) { GD.PrintErr(e.Message); return End(2); }
    }

    internal static LabGame Begin(LabEntry e, long? money = null, (int, int)? at = null, string? title = null) => Catalog!.Begin(Games, SaveFile.Name, e, money, at, title);
    internal static System.Collections.Generic.List<LabGame> Saved() => LabCatalog.Games(Games, SaveFile.Name);

    /// <summary>Ab jetzt ist der Spielstand der dieser Partie. Gelesen wird er beim nächsten Aufbau der Szene wie jeder andere.</summary>
    internal static bool Open(LabGame g)
    {
        SaveFile.Unlock();
        SaveFile.FilePath = Path.Combine(g.Folder, SaveFile.Name);
        Current = g; Main.BrokeBefore = false;
        return true;
    }

    internal static void Close() { SaveFile.Unlock(); Current = null; }

    /// <summary>Wie eine Partie heißt: eigener Name, sonst der ihrer Vorlage.</summary>
    internal static string NameOf(LabGame g) => g.Title != "" ? g.Title : Catalog?.Find(g.Template)?.Titel.ToString() ?? g.Template;
}
