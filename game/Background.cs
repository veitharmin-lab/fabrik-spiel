using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace Fabrik;

/// <summary>
/// Malt nebenher, damit das Spiel nicht stockt. Beim Beenden bricht es ab, bevor Godot alles abräumt: Wer dann noch ein Bild anlegen will, lässt das Programm beim Schließen abstürzen.
/// </summary>
static class Background
{
    static readonly CancellationTokenSource Ending = new();
    static readonly List<Task> Running = new();

    /// <summary>So viele Kerne bleiben frei, das Spiel läuft ja weiter.</summary>
    public static ParallelOptions Leave(int free) => new() { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - free), CancellationToken = Ending.Token };
    /// <summary>Für lange Schleifen auf einem Kern.</summary>
    public static void StopIfEnding() => Ending.Token.ThrowIfCancellationRequested();

    static bool _watching;
    public static Task<T> Run<T>(Func<T> work)
    {
        if (!_watching) { _watching = true; ((SceneTree)Engine.GetMainLoop()).Root.TreeExiting += End; }
        Running.RemoveAll(t => t.IsCompleted);
        var task = Task.Run(work, Ending.Token);
        Running.Add(task);
        return task;
    }

    static void End()
    {
        Ending.Cancel();
        try { Task.WaitAll(Running.ToArray(), 5000); } catch (AggregateException) { } // so meldet sich ein Abbruch
    }
}
