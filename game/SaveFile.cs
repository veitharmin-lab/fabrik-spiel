using System;
using System.IO;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Der eine Spielstand auf der Festplatte. Geschrieben wird erst daneben und dann getauscht, damit nie ein halber entsteht.
/// Nur das Fenster mit der Sperre darf lesen und schreiben.
/// </summary>
public static class SaveFile
{
    public enum State
    {
        None,        // noch keiner da
        Loaded,
        OtherWindow, // ein zweites Spielfenster ist offen
        Busy,        // Datei ist da, lässt sich aber gerade nicht öffnen
        Unreadable,  // beschädigt oder aus einer anderen Version
    }
    public readonly record struct Result(State State, World? World = null);

    public static string FilePath = ProjectSettings.GlobalizePath("user://spielstand.json");
    static FileStream? _lock; // Windows gibt sie auch nach einem Absturz frei

    /// <summary>Lässt die Datei bei jedem Problem unverändert liegen.</summary>
    public static Result Open()
    {
        if (!TryLock()) return new(State.OtherWindow);
        string text;
        try { text = File.ReadAllText(FilePath); }
        catch (FileNotFoundException) { return new(State.None); }
        catch (Exception e) { GD.Print($"Spielstand gesperrt: {e.Message}"); return new(State.Busy); }
        try { return new(State.Loaded, SaveGame.Read(text)); }
        catch (Exception e) { GD.Print($"Spielstand nicht lesbar: {e.Message}"); return new(State.Unreadable); }
    }

    static bool TryLock()
    {
        if (_lock != null) return true;
        try
        {
            _lock = new FileStream(FilePath + ".offen", FileMode.OpenOrCreate, System.IO.FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception e) { GD.Print($"Spielstand schon in Benutzung: {e.Message}"); return false; }
    }

    internal static void Unlock() { _lock?.Dispose(); _lock = null; }

    public static bool Write(World w)
    {
        if (_lock == null) return false;
        try
        {
            string part = FilePath + ".neu";
            File.WriteAllText(part, SaveGame.Write(w));
            File.Move(part, FilePath, true);
            return true;
        }
        catch (Exception e) { GD.PushWarning($"Speichern fehlgeschlagen: {e.Message}"); return false; }
    }

    public static bool SetAside(string why)
    {
        try { File.Move(FilePath, Path.ChangeExtension(FilePath, $".{why}-{DateTime.Now:yyyyMMdd-HHmmss}.json")); return true; }
        catch (Exception e) { GD.PushWarning($"Spielstand ließ sich nicht verschieben: {e.Message}"); return false; }
    }
}
