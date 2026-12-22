using System;
using System.IO;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Der eine Spielstand auf der Festplatte. Geschrieben wird erst daneben und dann getauscht, damit nie ein halber entsteht.</summary>
public static class SaveFile
{
    public static string FilePath = ProjectSettings.GlobalizePath("user://spielstand.json");

    public static bool Write(World w)
    {
        try
        {
            string part = FilePath + ".neu";
            File.WriteAllText(part, SaveGame.Write(w));
            File.Move(part, FilePath, true);
            return true;
        }
        catch (Exception e) { GD.PushWarning($"Speichern fehlgeschlagen: {e.Message}"); return false; }
    }

    /// <summary>null, wenn es keinen lesbaren Spielstand gibt. Ein kaputter wird beiseitegelegt, nie überschrieben.</summary>
    public static World? Load()
    {
        if (!File.Exists(FilePath)) return null;
        try { return SaveGame.Read(File.ReadAllText(FilePath)); }
        catch (Exception e)
        {
            GD.PushWarning($"Spielstand nicht lesbar: {e.Message}");
            SetAside("defekt");
            return null;
        }
    }

    public static void SetAside(string why)
    {
        try { File.Move(FilePath, Path.ChangeExtension(FilePath, $".{why}-{DateTime.Now:yyyyMMdd-HHmmss}.json")); }
        catch (Exception e) { GD.PushWarning($"Spielstand ließ sich nicht verschieben: {e.Message}"); }
    }
}
