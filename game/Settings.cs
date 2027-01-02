using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Alles, was eine Taste haben kann. Die Namen stehen in der Einstellungsdatei, Umbenennen vergisst die Belegung.</summary>
public enum Act { Up, Left, Down, Right, Slot1, Slot2, Slot3, Slot4, Slot5, Slot6, Slot7, Slot8, Demolish, Catalog, Rotate, PutAway, Helpers, City, Upgrades, Pause, Save, Contracts, Blueprint, Research, Forecast, NextView, NextBar, Lexicon }

/// <summary>
/// Bild, Ton, Tastenbelegung und welche Diagramme man sehen will. Liegt neben dem Spielstand in einer eigenen Datei und gilt für alle Spielstände.
/// Esc ist fest: Es schließt Fenster und öffnet das Menü, sonst käme man nach einem Vertun nicht mehr heraus.
/// </summary>
public static class Settings
{
    public static readonly (Act act, string name, Key key)[] Defaults =
    {
        (Act.Up, "Nach oben", Key.W), (Act.Left, "Nach links", Key.A), (Act.Down, "Nach unten", Key.S), (Act.Right, "Nach rechts", Key.D),
        (Act.Rotate, "Drehen", Key.R), (Act.PutAway, "Weglegen", Key.Q), (Act.Helpers, "Gehilfen schicken", Key.F), (Act.City, "Zur Stadt schauen", Key.M),
        (Act.Pause, "Pause", Key.Space), (Act.Upgrades, "Upgrades", Key.U), (Act.Save, "Speichern", Key.F5),
        (Act.Slot1, "Leiste Platz 1", Key.Key1), (Act.Slot2, "Leiste Platz 2", Key.Key2), (Act.Slot3, "Leiste Platz 3", Key.Key3), (Act.Slot4, "Leiste Platz 4", Key.Key4),
        (Act.Slot5, "Leiste Platz 5", Key.Key5), (Act.Slot6, "Leiste Platz 6", Key.Key6), (Act.Slot7, "Leiste Platz 7", Key.Key7), (Act.Slot8, "Leiste Platz 8", Key.Key8),
        (Act.Demolish, "Abriss", Key.X), (Act.Catalog, "Baukatalog", Key.B), (Act.Contracts, "Verträge", Key.V), (Act.Blueprint, "Bauplan aufnehmen", Key.C), (Act.Research, "Forschung", Key.T),
        (Act.Forecast, "Vorschau (Karte)", Key.N), (Act.NextView, "Nächste Ansicht", Key.I), (Act.NextBar, "Nächste Belegung", Key.Tab), (Act.Lexicon, "Lexikon", Key.L),
    };
    public static readonly Vector2I[] Sizes = { new(1280, 720), new(1600, 900), new(1920, 1080), new(2560, 1440), new(3840, 2160) };
    /// <summary>0 = so viele, wie der Bildschirm zeigt, -1 = ohne Grenze.</summary>
    public static readonly int[] Rates = { 0, 30, 60, 120, 144, 240, -1 };
    public static readonly int[] Scales = { 80, 100, 125 };

    public static bool Fullscreen { get; private set; }
    public static bool VSync { get; private set; } = true;
    public static int Rate { get; private set; }
    public static int UiScale { get; private set; } = 100;
    /// <summary>Solange niemand eine wählt, die des Systems: Deutsch, wenn es deutsch ist, sonst Englisch.</summary>
    public static Fabrik.Sim.Language Language { get; private set; }
    /// <summary>Lautstärken in Prozent: alles zusammen, die Fabrik, Natur und Stadt. 70 ist so laut wie gemischt.</summary>
    public static readonly int[] Volumes = { 0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100 };
    const int Mixed = 70;
    public static int Volume { get; private set; } = Mixed;
    public static int VolumeFactory { get; private set; } = Mixed;
    public static int VolumeNature { get; private set; } = Mixed;
    /// <summary>Fenstergröße, null = nie geändert.</summary>
    public static Vector2I? WindowSize { get; private set; }

    static readonly Dictionary<Act, Key> Keys = new();
    static readonly Dictionary<Act, string> Labels = new();
    /// <summary>Zählt bei jeder Änderung hoch, daran erkennt die Oberfläche, dass Texte neu müssen.</summary>
    public static int Version { get; private set; }
    /// <summary>Ohne Pfad wird nichts gelesen und geschrieben, so laufen Prüfungen immer mit den Grundeinstellungen.</summary>
    internal static string? FilePath;

    static Settings() => ResetKeys();

    public static Key KeyOf(Act a) => Keys[a];
    /// <summary>Beschriftung der Taste auf der eigenen Tastatur.</summary>
    public static string Label(Act a) => Labels[a];
    public static bool Held(Act a) => Input.IsPhysicalKeyPressed(Keys[a]);

    /// <summary>Liegt eine Taste doppelt, zählt die Aktion, die in der Liste zuerst kommt.</summary>
    public static Act? ActOf(Key k)
    {
        foreach (var (act, _, _) in Defaults) if (Keys[act] == k) return act;
        return null;
    }

    public static bool IsDouble(Act a)
    {
        foreach (var (other, key) in Keys) if (other != a && key == Keys[a]) return true;
        return false;
    }

    public static void Bind(Act a, Key k) { Set(a, k); Changed(); }
    static void Set(Act a, Key k) { Keys[a] = k; Labels[a] = LabelOf(k); }
    public static void ResetKeys()
    {
        foreach (var (act, _, key) in Defaults) Set(act, key);
        Changed();
    }

    public static void SetFullscreen(bool on) { Fullscreen = on; Changed(); ApplyWindow(); }
    public static void SetWindowSize(Vector2I size) { WindowSize = size; Changed(); ApplyWindow(); }
    public static void SetVSync(bool on) { VSync = on; Changed(); ApplyRate(); }
    public static void SetRate(int rate) { Rate = rate; Changed(); ApplyRate(); }
    public static void SetUiScale(int percent) { UiScale = percent; Changed(); }

    /// <summary>Die Oberfläche muss danach neu entstehen, siehe Main.Retell.</summary>
    public static void SetLanguage(Fabrik.Sim.Language language) { Speak(language); Changed(); }
    static void Speak(Fabrik.Sim.Language language)
    {
        Languages.Use(Language = language);
        foreach (var (act, key) in Keys) Labels[act] = LabelOf(key); // „Leertaste“ oder „Space“
    }
    public static void SetVolume(int percent) { Volume = percent; Changed(); Sounds.ApplyVolume(); }
    public static void SetVolumeFactory(int percent) { VolumeFactory = percent; Changed(); Sounds.ApplyVolume(); }
    public static void SetVolumeNature(int percent) { VolumeNature = percent; Changed(); Sounds.ApplyVolume(); }

    static void Changed() { Version++; Write(); }

    // ---- Anwenden ----

    public static Rect2I Room => DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());

    /// <summary>Größen, die auf diesen Bildschirm passen.</summary>
    public static List<Vector2I> FittingSizes()
    {
        var all = new List<Vector2I>();
        foreach (var s in Sizes) if (s.X <= Room.Size.X && s.Y <= Room.Size.Y) all.Add(s);
        if (all.Count == 0) all.Add(Sizes[0]);
        return all;
    }

    public static void ApplyAll() { ApplyRate(); Sounds.ApplyVolume(); if (Fullscreen || WindowSize != null || Cramped) ApplyWindow(); }

    /// <summary>Niemand hat eine Größe gewählt, und die übliche von 1600 x 900 passt mit Rand und Titelzeile nicht auf diesen Bildschirm. Dann füllt das Fenster ihn aus.</summary>
    static bool Cramped => WindowSize == null && Room.Size is { X: > 0, Y: > 0 } room && (room.X < Sizes[1].X + 16 || room.Y < Sizes[1].Y + 40);

    static void ApplyWindow()
    {
        if (FilePath == null) return;
        var mode = Fullscreen ? DisplayServer.WindowMode.Fullscreen : Cramped ? DisplayServer.WindowMode.Maximized : DisplayServer.WindowMode.Windowed;
        if (DisplayServer.WindowGetMode() != mode) DisplayServer.WindowSetMode(mode);
        if (Fullscreen || WindowSize is not { } size) return;
        var fitting = FittingSizes();
        if (!fitting.Contains(size)) size = fitting[^1]; // zuletzt an einem größeren Bildschirm gespielt
        DisplayServer.WindowSetSize(size);
        DisplayServer.WindowSetPosition(Room.Position + ((Room.Size - size) / 2).Max(new Vector2I(0, 32))); // Titelzeile bleibt greifbar
    }

    static void ApplyRate()
    {
        DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        // VSync greift nicht auf jedem System, ohne Grenze liefe die Grafikkarte dauerhaft auf Volllast
        float hz = DisplayServer.ScreenGetRefreshRate();
        Engine.MaxFps = Rate switch { 0 => hz > 0 ? Mathf.CeilToInt(hz) : 144, < 0 => 0, _ => Rate };
    }

    // ---- Datei ----

    /// <summary>
    /// Jede Testfassung hat ihren eigenen Ordner. Beim ersten Start übernimmt sie Einstellungen und Ansichten aus der, mit der zuletzt gespielt wurde, Spielstände nicht.
    /// </summary>
    internal static void TakeOver(string path)
    {
        const string family = "Kilowatt-County-"; string home = ProjectSettings.GlobalizePath("user://").TrimEnd('/', '\\'), own = Path.GetFileName(home);
        if (!own.StartsWith(family) || File.Exists(path)) return;
        string inside = Path.GetRelativePath(home, path); // im Testlabor ein Ordner tiefer
        try
        {
            var last = Directory.GetDirectories(Path.GetDirectoryName(home)!, family + "*").Where(d => Path.GetFileName(d) != own).Select(d => new FileInfo(Path.Combine(d, inside))).Where(f => f.Exists).MaxBy(f => f.LastWriteTimeUtc);
            if (last == null) return;
            foreach (string name in (string[])[last.Name, "ansichten.cfg"])
                if (Path.Combine(last.DirectoryName!, name) is var from && File.Exists(from)) File.Copy(from, Path.Combine(Path.GetDirectoryName(path)!, name));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"Einstellungen der vorigen Testfassung nicht übernommen: {e.Message}"); }
    }

    public static void Load(string path)
    {
        FilePath = null; // beim Einlesen nicht gleich wieder schreiben
        var file = new ConfigFile();
        if (file.Load(path) == Error.Ok) // fehlt sie oder ist sie kaputt, gelten die Grundeinstellungen
        {
            // Jeder Wert einzeln geprüft, damit ein falscher nicht alles verstellt
            int Number(string key, int[] allowed, int otherwise, string section = "bild") =>
                file.GetValue(section, key, otherwise) is { VariantType: Variant.Type.Int } v && Array.IndexOf(allowed, v.AsInt32()) >= 0 ? v.AsInt32() : otherwise;
            Fullscreen = file.GetValue("bild", "vollbild", false).AsBool();
            VSync = file.GetValue("bild", "vsync", true).AsBool();
            Rate = Number("bilder", Rates, 0);
            UiScale = Number("oberflaeche", Scales, 100);
            (Volume, VolumeFactory, VolumeNature) = (Number("alles", Volumes, Mixed, "ton"), Number("fabrik", Volumes, Mixed, "ton"), Number("natur", Volumes, Mixed, "ton"));
            WindowSize = file.GetValue("bild", "fenster", Vector2I.Zero) is { VariantType: Variant.Type.Vector2I } w && Array.IndexOf(Sizes, w.AsVector2I()) >= 0 ? w.AsVector2I() : null;
            foreach (var (act, _, key) in Defaults)
                Set(act, Enum.TryParse(file.GetValue("tasten", act.ToString(), file.GetValue("tasten", OldName(act), "")).AsString(), out Key k) && k is not (Key.None or Key.Escape) ? k : key);
        }
        Speak(Languages.Parse(file.GetValue("spiel", "sprache", "").AsString()) ?? (OS.GetLocaleLanguage() == "de" ? Fabrik.Sim.Language.German : Fabrik.Sim.Language.English));
        FilePath = path;
        Version++;
    }

    /// <summary>In Version 0.3 hingen die Tasten noch fest an den Gebäuden.</summary>
    static string OldName(Act a) => a switch { Act.Slot1 => "Belt", Act.Slot2 => "Miner", Act.Slot3 => "Plant", Act.Slot4 => "Cable", Act.Slot5 => "Pole", _ => "-" };

    static void Write()
    {
        if (FilePath == null) return;
        var file = new ConfigFile();
        file.SetValue("bild", "vollbild", Fullscreen);
        file.SetValue("bild", "vsync", VSync);
        file.SetValue("bild", "bilder", Rate);
        file.SetValue("bild", "oberflaeche", UiScale);
        file.SetValue("ton", "alles", Volume);
        file.SetValue("ton", "fabrik", VolumeFactory);
        file.SetValue("ton", "natur", VolumeNature);
        if (WindowSize is { } size) file.SetValue("bild", "fenster", size);
        file.SetValue("spiel", "sprache", Languages.All[(int)Language].Id);
        foreach (var (act, key) in Keys) file.SetValue("tasten", act.ToString(), key.ToString());
        if (file.Save(FilePath) is not Error.Ok and var err) GD.PushWarning($"Einstellungen nicht gespeichert: {err}");
    }

    static string LabelOf(Key physical)
    {
        var k = physical;
        // Gespeichert ist der Platz auf der Tastatur. Auf einer deutschen steht dort, wo die englische Y hat, ein Z.
        if (DisplayServer.GetName() != "headless" && DisplayServer.KeyboardGetLabelFromPhysical(physical) is not Key.None and var printed) k = printed;
        return k switch
        {
            Key.Space => T("Leertaste"),
            Key.Shift => T("Umschalt"),
            Key.Ctrl => T("Strg"),
            Key.Enter => T("Eingabe"),
            Key.KpEnter => T("Num Eingabe"),
            Key.Backspace => T("Rücktaste"),
            Key.Tab => T("Tab"),
            Key.Capslock => T("Feststell"),
            Key.Up => T("Pfeil hoch"),
            Key.Down => T("Pfeil runter"),
            Key.Left => T("Pfeil links"),
            Key.Right => T("Pfeil rechts"),
            Key.Delete => T("Entf"),
            Key.Insert => T("Einfg"),
            Key.Home => T("Pos1"),
            Key.End => T("Ende"),
            Key.Pageup => T("Bild hoch"),
            Key.Pagedown => T("Bild runter"),
            _ => OS.GetKeycodeString(k) is { Length: > 0 } name ? name.Replace("Kp ", "Num ") : T($"Taste {(long)k}"),
        };
    }
}
