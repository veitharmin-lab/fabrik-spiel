using System;
using System.IO;
using System.Linq;
using System.Text;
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
        Broken,      // das Spiel selbst kam beim Rechnen nicht weiter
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
        World world;
        try { world = SaveGame.Read(text); }
        catch (Exception e) { GD.Print($"Spielstand nicht lesbar: {e.Message}"); return new(State.Unreadable); }
        KeepCopy();
        return new(State.Loaded, world);
    }

    const int Kept = 5;
    /// <summary>
    /// Der erste Stand, den man an einem Tag geladen hat, bleibt daneben liegen, von den letzten fünf Spieltagen. Nach einem Update zählt der Tag neu.
    /// So ist er noch da, wenn die Datei kaputtgeht oder eine neue Version sie überschrieben hat.
    /// </summary>
    static void KeepCopy()
    {
        try
        {
            if (!Named($"sicherung-{DateTime.Now:yyyyMMdd}").Any(p => p.EndsWith($"-{Build}.json")))
            {
                string copy = Beside($"sicherung-{DateTime.Now:yyyyMMdd-HHmmss}-{Build}");
                File.Copy(FilePath, copy + ".neu", true); File.Move(copy + ".neu", copy, true); // eine halbe Sicherung gilt sonst den ganzen Tag
            }
            Prune("sicherung");
        }
        catch (Exception e) { GD.PushWarning($"Sicherung ging nicht: {e.Message}"); }
    }

    /// <summary>Kennung des Rechenkerns, mit jeder Version eine andere.</summary>
    static readonly string Build = typeof(SaveGame).Module.ModuleVersionId.ToString("N")[..8];
    /// <summary>Lässt nur die letzten Tage liegen.</summary>
    static void Prune(string kind)
    {
        foreach (string old in Named(kind).GroupBy(p => Path.GetFileName(p).Split('-')[1][..8]).Skip(Kept).SelectMany(day => day)) File.Delete(old);
    }
    static string Beside(string name) => Path.ChangeExtension(FilePath, $".{name}.json");
    /// <summary>Dateien neben dem Spielstand, die neueste zuerst. Der Tag steht im Namen, das Datum der Datei gehört dem Stand darin.</summary>
    static string[] Named(string kind) => [.. Directory.GetFiles(Path.GetDirectoryName(FilePath)!, Path.GetFileNameWithoutExtension(FilePath) + $".{kind}-*.json").OrderDescending(StringComparer.Ordinal)];

    /// <summary>Die neueste Sicherung, die sich laden lässt, und von wann der Stand darin ist. Auf Wunsch nur eine, die im Spiel vor einem Tick liegt.</summary>
    public static (string Path, DateTime When)? Backup(long before = long.MaxValue) => Newest("sicherung", before);
    /// <summary>Der Stand, den man mit „Neues Spiel“ zuletzt beiseitegelegt hat.</summary>
    public static (string Path, DateTime When)? LastGame() => Newest("alt");

    static (string, DateTime)? Newest(string kind, long before = long.MaxValue)
    {
        try
        {
            foreach (string path in Named(kind))
                try { if (SaveGame.Read(File.ReadAllText(path)).Tick < before) return (path, File.GetLastWriteTime(path)); }
                catch (Exception e) { GD.Print($"{Path.GetFileName(path)} nicht lesbar: {e.Message}"); }
        }
        catch (Exception e) { GD.Print($"Keine älteren Stände: {e.Message}"); }
        return null;
    }

    /// <summary>Macht eine dieser Dateien wieder zum Spielstand. Nur, wenn dort gerade keiner liegt.</summary>
    public static bool BringBack(string path)
    {
        try { File.Move(path, FilePath); return true; }
        catch (Exception e) { GD.PushWarning($"Älterer Stand ließ sich nicht zurückholen: {e.Message}"); return false; }
    }

    /// <summary>Weiter mit einer Sicherung, der jetzige Spielstand bleibt daneben liegen. Erst wenn beide Kopien fertig sind, wird getauscht. So gibt es keinen Augenblick ohne Spielstand.</summary>
    public static bool UseBackup(string path)
    {
        string part = FilePath + ".neu";
        try
        {
            File.Copy(path, part, true);
            if (File.Exists(FilePath)) File.Copy(FilePath, Beside($"defekt-{DateTime.Now:yyyyMMdd-HHmmss}"), true);
            File.Move(part, FilePath, true);
            return true;
        }
        catch (Exception e) { GD.PushWarning($"Sicherung ließ sich nicht zurückholen: {e.Message}"); return false; }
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
            var text = Encoding.UTF8.GetBytes(SaveGame.Write(w));
            using (var file = new FileStream(part, FileMode.Create)) { file.Write(text); file.Flush(true); } // erst ganz auf den Datenträger, sonst ist nach einem Stromausfall die neue Datei leer und die alte weg
            File.Move(part, FilePath, true);
            return true;
        }
        catch (Exception e) { GD.PushWarning($"Speichern fehlgeschlagen: {e.Message}"); return false; }
    }

    /// <summary>
    /// Macht Platz für ein neues Spiel, das alte bleibt daneben liegen. Auch seine Sicherungen heißen ab jetzt anders. Sonst böte das neue Spiel sie nach
    /// einem Fehler als eigene an.
    /// </summary>
    public static bool SetAside(string why)
    {
        try { File.Move(FilePath, Beside($"{why}-{DateTime.Now:yyyyMMdd-HHmmss}")); }
        catch (Exception e) { GD.PushWarning($"Spielstand ließ sich nicht verschieben: {e.Message}"); return false; }
        try
        {
            foreach (string path in Named("sicherung")) File.Move(path, Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileName(path).Replace(".sicherung-", ".altsicherung-")), true);
            Prune("altsicherung");
        }
        catch (Exception e) { GD.PushWarning($"Eine alte Sicherung ließ sich nicht umbenennen: {e.Message}"); }
        return true;
    }
}
