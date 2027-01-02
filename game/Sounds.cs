using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Lädt die Klänge und spielt sie ab. Wie laut, wie oft und in welcher Gruppe, steht je Klang in klang/klaenge.json,
/// die Dateien rechnet tools/klang/spiel/machen.py. Wann etwas klingt, entscheiden Soundscape und WorldView.Sound.
/// </summary>
public static class Sounds
{
    const string Folder = "res://game/klang/";
    /// <summary>Drei Regler: die Fabrik, Natur und Stadt, und alles zusammen. Zeichen (Knöpfe, Bauen, Erfolge) hören nur auf den gemeinsamen.</summary>
    static readonly string[] Groups = { "zeichen", "fabrik", "natur" };

    internal sealed class Sound
    {
        public required string Name, Bus;
        public required float Volume, Spread;
        public required double Gap;
        public required int Most;
        public required AudioStreamOggVorbis[] Takes;
        public double Last = -100;
        public int Take = -1;
        public readonly List<double> Ends = new(); // wann die laufenden zu Ende sind
    }

    static Dictionary<string, Sound>? _all;
    static readonly Dictionary<string, float> Birds = new();
    internal static IReadOnlyDictionary<string, Sound> All => _all ??= Load();
    internal static readonly List<string> Problems = new();
    static AudioEffectLowPassFilter _distance = null!;

    /// <summary>Wie viele Vögel in dieser Landschaft singen, 0 bis 1.</summary>
    internal static float BirdsIn(string biome) { _ = All; return Birds.GetValueOrDefault(biome, 1); }

    static Dictionary<string, Sound> Load()
    {
        var all = new Dictionary<string, Sound>();
        MakeBuses();
        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString(Folder + "klaenge.json"));
        foreach (var o in doc.RootElement.GetProperty("voegel_je_landschaft").EnumerateObject()) Birds[o.Name] = o.Value.GetSingle();
        foreach (var o in doc.RootElement.GetProperty("klaenge").EnumerateObject())
        {
            float Number(string key, float otherwise) => o.Value.TryGetProperty(key, out var v) ? v.GetSingle() : otherwise;
            int takes = (int)Number("arten", 0);
            string group = o.Value.GetProperty("gruppe").GetString()!;
            var streams = (takes == 0 ? new[] { o.Name } : Enumerable.Range(1, takes).Select(i => $"{o.Name}_{i}")).Select(Read).OfType<AudioStreamOggVorbis>().ToArray();
            if (streams.Length == 0 || Array.IndexOf(Groups, group) < 0) { Problem($"Klang {o.Name} fehlt oder hat keine Gruppe"); continue; }
            all[o.Name] = new Sound { Name = o.Name, Bus = group, Volume = Number("laut", 0), Spread = Number("streuung", 0), Gap = Number("abstand", 0), Most = (int)Number("stimmen", 1), Takes = streams };
        }
        return all;
    }

    /// <summary>Eine fehlende oder kaputte Datei macht das Spiel still, nie kaputt.</summary>
    static AudioStreamOggVorbis? Read(string name)
    {
        var bytes = FileAccess.GetFileAsBytes($"{Folder}{name}.ogg");
        var stream = bytes.Length == 0 ? null : AudioStreamOggVorbis.LoadFromBuffer(bytes);
        if (stream == null) Problem($"{name}.ogg lässt sich nicht lesen");
        return stream;
    }

    static void Problem(string text) { Problems.Add(text); GD.PrintErr(text); }

    // ---- Mischpult ----

    static void MakeBuses()
    {
        foreach (var name in Groups)
        {
            if (AudioServer.GetBusIndex(name) >= 0) continue;
            AudioServer.AddBus();
            int i = AudioServer.BusCount - 1;
            AudioServer.SetBusName(i, name);
            AudioServer.SetBusSend(i, "Master");
        }
        AudioServer.AddBusEffect(AudioServer.GetBusIndex("fabrik"), _distance = new AudioEffectLowPassFilter { CutoffHz = 20_000, Resonance = 0.5f });
        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1, PreGainDb = 0 }); // auch hundert Klänge zugleich übersteuern nie
        ApplyVolume();
    }

    /// <summary>Bei 70 klingt alles so, wie es gemischt ist, bei 100 gut 6 Dezibel lauter, bei 0 ist es still.</summary>
    static float Gain(int percent) => percent / 70f * (percent / 70f);

    /// <summary>Im Hintergrund, wenn man in einem anderen Fenster arbeitet, wird das Spiel leiser.</summary>
    static float _aside = 1;

    internal static void ApplyVolume()
    {
        if (AudioServer.GetBusIndex("fabrik") < 0) return; // noch nichts geladen
        void Set(int bus, float gain) { AudioServer.SetBusVolumeDb(bus, Mathf.LinearToDb(Mathf.Max(gain, 1e-5f))); AudioServer.SetBusMute(bus, gain <= 0); }
        Set(0, Gain(Settings.Volume) * _aside);
        Set(AudioServer.GetBusIndex("fabrik"), Gain(Settings.VolumeFactory));
        Set(AudioServer.GetBusIndex("natur"), Gain(Settings.VolumeNature));
    }

    internal static void SetAside(float gain) { if (Mathf.IsEqualApprox(gain, _aside)) return; _aside = gain; ApplyVolume(); }
    /// <summary>Von weit oben hört man von der Fabrik nur noch die tiefen Töne.</summary>
    internal static void SetDistance(float hz) { _ = All; if (Mathf.Abs(_distance.CutoffHz - hz) > 20) _distance.CutoffHz = hz; }

    // ---- Abspielen ----

    /// <summary>Uhr der Klänge in Sekunden, läuft mit den Bildern. So stimmt sie auch beim Aufnehmen, wo ein Bild länger dauert als sonst.</summary>
    internal static double Now;

    /// <summary>Welche Fassung jetzt dran ist, oder nichts, wenn derselbe Klang gerade erst kam.</summary>
    static (Sound sound, AudioStream take, float pitch)? Next(string name, int take, float pitch)
    {
        if (!All.TryGetValue(name, out var s)) return null;
        double now = Now;
        s.Ends.RemoveAll(e => e <= now);
        if (now - s.Last < s.Gap || s.Ends.Count >= s.Most) return null;
        if (take < 0) { take = s.Takes.Length == 1 ? 0 : (s.Take + 1 + (int)(GD.Randi() % (uint)(s.Takes.Length - 1))) % s.Takes.Length; } // nie zweimal dieselbe hintereinander
        s.Take = take % s.Takes.Length; s.Last = now;
        pitch *= 1 + (float)GD.RandRange(-s.Spread, s.Spread);
        var stream = s.Takes[s.Take];
        s.Ends.Add(now + stream.GetLength() / pitch);
        Played?.Invoke(name);
        return (s, stream, pitch);
    }

    /// <summary>Für Prüfläufe: was gerade zu hören war.</summary>
    internal static Action<string>? Played;

    static readonly List<AudioStreamPlayer> Flat = new();
    static readonly List<AudioStreamPlayer2D> Placed = new();
    static T? Free<T>(List<T> pool, Func<T, bool> busy, Node home, int most) where T : Node, new()
    {
        pool.RemoveAll(p => !GodotObject.IsInstanceValid(p) || !p.IsInsideTree()); // mit einem neuen Spiel entsteht alles neu, das alte ist schon aus dem Baum, aber noch nicht gelöscht
        foreach (var p in pool) if (!busy(p)) return p;
        if (pool.Count >= most) return null;
        var fresh = new T(); home.AddChild(fresh); pool.Add(fresh);
        return fresh;
    }

    /// <summary>Alles anhalten, was gerade klingt: Sonst meldet Godot beim Beenden Klänge, die noch liefen.</summary>
    internal static void Silence()
    {
        foreach (var p in Flat) if (GodotObject.IsInstanceValid(p)) p.Stop();
        foreach (var p in Placed) if (GodotObject.IsInstanceValid(p)) p.Stop();
        OS.DelayMsec(60); // das Mischpult läuft nebenher und gibt einen Klang erst beim übernächsten Durchgang frei
    }

    /// <summary>Ein Klang ohne Ort: Knöpfe, Fenster, Erfolge. Muss von einem Knoten im Baum kommen.</summary>
    /// <param name="gain">Dezibel zur Tabelle dazu</param>
    internal static void Play(Node home, string name, float gain = 0, float pitch = 1)
    {
        if (Next(name, -1, pitch) is not { } n || Free(Flat, p => p.Playing, home, 12) is not { } player) return;
        (player.Stream, player.Bus, player.VolumeDb, player.PitchScale) = (n.take, n.sound.Bus, n.sound.Volume + gain, n.pitch);
        player.Play();
    }

    /// <summary>Godot mischt einen Klang mit Ort in der Mitte auf jedes Ohr halb so kräftig.</summary>
    internal const float PanDb = 6;

    /// <summary>Ein Klang an einem Ort der Welt: Er kommt von dort, wo man es sieht.</summary>
    /// <param name="take">bestimmte Fassung, sonst wechseln sie zufällig</param>
    internal static void PlayAt(Node2D home, string name, Vector2 at, float gain = 0, float pitch = 1, int take = -1)
    {
        if (gain < -45 || Next(name, take, pitch) is not { } n || Free(Placed, p => p.Playing, home, 28) is not { } player) return;
        Place(player);
        (player.Stream, player.Bus, player.VolumeDb, player.PitchScale, player.GlobalPosition) = (n.take, n.sound.Bus, n.sound.Volume + gain + PanDb, n.pitch, at);
        player.Play();
    }

    /// <summary>Links und rechts macht Godot, laut und leise rechnen wir selbst, sonst zählte der Zoom nicht mit.</summary>
    internal static void Place(AudioStreamPlayer2D p) => (p.MaxDistance, p.Attenuation, p.AreaMask) = (1e7f, 0.0001f, 0);
}
