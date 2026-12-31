using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Der eine Spielstand auf der Festplatte. Geschrieben wird erst daneben und dann getauscht, damit nie ein halber entsteht.
/// Nur das Fenster mit der Sperre darf lesen und schreiben. Jedes Format hat seinen eigenen Dateinamen: Frühere Versionen fänden sonst den neuen Stand,
/// schrieben ihn verkürzt zurück oder legten ihn als unlesbar beiseite.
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

    /// <summary>Versionen bis 0.12 kennen nur spielstand.json. Kein Bindestrich im Namen, daran trennt Prune den Tag ab.</summary>
    static string NameOf(int format) => format == 1 ? "spielstand.json" : $"spielstand{format}.json";
    internal static readonly string Name = NameOf(SaveGame.Version);
    public static string FilePath = ProjectSettings.GlobalizePath("user://" + Name);
    /// <summary>Wo die Versionen davor ihren Stand haben, der jüngste zuerst. Ihre Dateien werden nur gelesen, damit man dort weiterspielen kann wie vorher.</summary>
    static string[] Older => [.. Enumerable.Range(SaveGame.OldestVersion, SaveGame.Version - SaveGame.OldestVersion).Reverse().Select(f => Path.Combine(Path.GetDirectoryName(FilePath)!, NameOf(f)))];
    static FileStream? _lock; // Windows gibt sie auch nach einem Absturz frei

    /// <summary>Lässt die Datei bei jedem Problem unverändert liegen.</summary>
    public static Result Open()
    {
        if (!TryLock()) return new(State.OtherWindow);
        string text; string? old;
        try
        {
            if ((old = Inherited()) != null && StillOpen(old)) return new(State.OtherWindow);
            text = File.ReadAllText(old ?? FilePath);
        }
        catch (FileNotFoundException) { return new(State.None); }
        catch (Exception e) { GD.Print($"Spielstand gesperrt: {e.Message}"); return new(State.Busy); }
        World world;
        try { world = SaveGame.Read(text); }
        catch (Exception e) { GD.Print($"Spielstand nicht lesbar: {e.Message}"); return new(State.Unreadable); }
        if (old != null && !TakeOver(old, text)) return new(State.Busy);
        KeepCopy();
        return new(State.Loaded, world);
    }

    /// <summary>
    /// Der Stand der Version davor, solange unter dem eigenen Namen noch gar nichts liegt. Auch etwas Beiseitegelegtes zählt, sonst käme nach „Neues Spiel“ das
    /// alte wieder. Lässt er sich nicht lesen, bleibt er es, bis man eine Sicherung lädt oder neu anfängt.
    /// </summary>
    static string? Inherited()
    {
        if (File.Exists(FilePath) || Named("*").Length > 0) return null;
        string? old = Older.FirstOrDefault(p => File.Exists(p) || Named("*", p).Length > 0);
        return File.Exists(old) ? old : null;
    }

    /// <summary>Läuft die Version davor gerade? Dann speichert sie noch, und ihr letzter Fortschritt käme nicht mehr mit.</summary>
    static bool StillOpen(string old)
    {
        try { if (File.Exists(old + ".offen")) new FileStream(old + ".offen", FileMode.Open, System.IO.FileAccess.Read, FileShare.None).Dispose(); return false; }
        catch (Exception e) { GD.Print($"Eine frühere Version ist noch offen: {e.Message}"); return true; }
    }

    /// <summary>Schreibt den alten Stand und seine Sicherungen unter dem eigenen Namen ab.</summary>
    static bool TakeOver(string old, string text)
    {
        try
        {
            string part = FilePath + ".neu";
            WriteThrough(part, text);
            File.SetLastWriteTime(part, File.GetLastWriteTime(old)); // von wann er ist, steht später an seiner Sicherung
            File.Move(part, FilePath);
        }
        catch (Exception e) { GD.PushWarning($"Spielstand der früheren Version ließ sich nicht übernehmen: {e.Message}"); return false; }
        try { foreach (string copy in Named("sicherung", old)) File.Copy(copy, Own(copy), true); }
        catch (Exception e) { GD.PushWarning($"Eine frühere Sicherung ließ sich nicht übernehmen: {e.Message}"); }
        return true;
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
    /// <summary>Dateien neben einem Spielstand, sonst neben dem eigenen, die neueste zuerst. Der Tag steht im Namen, das Datum der Datei gehört dem Stand darin.</summary>
    static string[] Named(string kind, string? of = null) => [.. Directory.GetFiles(Path.GetDirectoryName(FilePath)!, Path.GetFileNameWithoutExtension(of ?? FilePath) + $".{kind}-*.json").OrderDescending(StringComparer.Ordinal)];
    /// <summary>Was hinter „spielstand“ und der Nummer steht, zum Beispiel „.alt-20261231-170500.json“.</summary>
    static string Tail(string path) => Path.GetFileName(path) is var name ? name[name.IndexOf('.')..] : "";
    /// <summary>Wie eine Datei neben einem früheren Stand hieße, läge sie neben dem eigenen.</summary>
    static string Own(string path) => Path.Combine(Path.GetDirectoryName(FilePath)!, Path.GetFileNameWithoutExtension(FilePath) + Tail(path));

    /// <summary>Ein beiseitegelegter Stand: wo er liegt, von wann er ist und wie weit das Spiel darin war.</summary>
    public readonly record struct Found(string Path, DateTime When, long Tick);
    /// <summary>Die neueste Sicherung, die sich laden lässt. Auf Wunsch nur eine, die im Spiel vor einem Tick liegt.</summary>
    public static Found? Backup(long before = long.MaxValue) => Readable("sicherung", Inherited() ?? FilePath).Where(f => f.Tick < before).Select(f => (Found?)f).FirstOrDefault();
    /// <summary>Die Spiele, die man mit „Neues Spiel“ zuletzt beiseitegelegt hat, auch die aus früheren Versionen, das neueste zuerst.</summary>
    public static Found[] LastGames() => [.. Readable("alt", [FilePath, .. Older]).Take(3)];

    static IEnumerable<Found> Readable(string kind, params string[] of)
    {
        string[] paths = [];
        try { paths = [.. of.SelectMany(p => Named(kind, p)).OrderByDescending(Tail, StringComparer.Ordinal)]; }
        catch (Exception e) { GD.Print($"Keine älteren Stände: {e.Message}"); }
        foreach (string path in paths)
        {
            long tick;
            try { tick = SaveGame.Read(File.ReadAllText(path)).Tick; }
            catch (Exception e) { GD.Print($"{Path.GetFileName(path)} nicht lesbar: {e.Message}"); continue; }
            yield return new(path, File.GetLastWriteTime(path), tick);
        }
    }

    /// <summary>Macht eine dieser Dateien wieder zum Spielstand. Nur, wenn dort gerade keiner liegt. Was einer früheren Version gehört, bleibt auch dort liegen.</summary>
    public static bool BringBack(string path)
    {
        try
        {
            string from = path;
            if (Path.GetFileName(path) != Path.GetFileName(Own(path))) File.Copy(path, from = FilePath + ".neu", true);
            File.Move(from, FilePath);
            return true;
        }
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
            WriteThrough(part, SaveGame.Write(w));
            File.Move(part, FilePath, true);
            return true;
        }
        catch (Exception e) { GD.PushWarning($"Speichern fehlgeschlagen: {e.Message}"); return false; }
    }

    /// <summary>Erst ganz auf den Datenträger, sonst ist nach einem Stromausfall die neue Datei leer und die alte weg.</summary>
    static void WriteThrough(string path, string text) { using var file = new FileStream(path, FileMode.Create); file.Write(Encoding.UTF8.GetBytes(text)); file.Flush(true); }

    /// <summary>
    /// Macht Platz für ein neues Spiel, das alte bleibt daneben liegen. Auch seine Sicherungen heißen ab jetzt anders. Sonst böte das neue Spiel sie nach
    /// einem Fehler als eigene an.
    /// </summary>
    public static bool SetAside(string why)
    {
        string aside = Beside($"{why}-{DateTime.Now:yyyyMMdd-HHmmss}");
        try { if (Inherited() is { } old) File.Copy(old, aside); else File.Move(FilePath, aside); } // der Stand einer früheren Version bleibt auch dort liegen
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
