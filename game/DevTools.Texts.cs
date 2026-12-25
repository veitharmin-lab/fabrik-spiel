using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// --texte[=ORDNER]: öffnet in der geladenen Welt jedes Fenster und jede Detailansicht einmal, schreibt alle Texte auf und meldet, was abgeschnitten ist.
// Zusammen mit --sprache=en, zum Beispiel --laden=stand.json. Mit Ordner entsteht von jedem Fenster auch ein Bild.
public partial class DevTools
{
    async Task ReadTexts(string? folder)
    {
        GetWindow().MousePassthrough = true;
        var seen = new HashSet<string>();
        await Frames(5);
        if (Main.Region != null) await RegionReady();
        var all = (from y in Enumerable.Range(0, Sim.Height) from x in Enumerable.Range(0, Sim.Width) from e in new Entity?[] { Sim.At(x, y), Sim.CableAt(x, y), Sim.PipeAt(x, y) } where e != null select e!).Distinct().ToList();

        async Task Say(string what)
        {
            await Frames(3);
            var texts = new List<string>();
            foreach (var c in GetTree().Root.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c.IsVisibleInTree()))
            {
                string text = c switch { Button b => b.Text, Label l => l.Text, LineEdit e => e.Text == "" ? e.PlaceholderText : e.Text, _ => "" };
                if (text == "") continue;
                if (seen.Add(text)) texts.Add(text.Replace("\n", " / "));
                bool cut = c is Label { AutowrapMode: TextServer.AutowrapMode.Off } l2 && l2.Size.X + 2 < Wide(l2, text) || c is Button b2 && b2.Size.X + 2 < Wide(b2, text) + (b2.Alignment == HorizontalAlignment.Center ? 4 : 0);
                var r = c.GetGlobalRect();
                if (cut) Check($"{what}: passt nicht hinein: {text}", false);
                else if (r.Position.X < -1 || r.End.X > GetViewport().GetVisibleRect().Size.X + 1) Check($"{what}: ragt hinaus: {text}", false);
            }
            GD.Print($"# {what}: {string.Join(" | ", texts)}");
            if (folder == null) return;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng($"{folder}/{what.Replace(' ', '-').ToLower()}.png");
        }
        static float Wide(Control c, string text) => text.Split('\n').Max(s => c.GetThemeFont("font").GetStringSize(s, HorizontalAlignment.Left, -1, c.GetThemeFontSize("font_size")).X);

        await Say("Anfang");
        foreach (var kind in all.Select(e => e.Kind).Distinct().Order())
            foreach (var e in all.Where(e => e.Kind == kind).DistinctBy(e => (Main.Hud.TipFor(e).Problem, e is City c ? c.Type.Id : e is Works or Miner ? Main.Hud.TipFor(e).First.Split(' ')[^1] : "")).Take(12).ToList())
            {
                var tip = Main.Hud.TipFor(e);
                string pairs = tip.Pairs == null ? "" : string.Join(", ", tip.Pairs.Select(p => $"{p.word} {p.value}"));
                if (seen.Add($"{tip}")) GD.Print($"~ {kind}: {tip.First} | {tip.Rest} | {tip.Problem} | {tip.Right} | {pairs}");
                if (e is Belt) continue;
                Main.Hud.ShowDetail(e);
                await Say($"Klick {kind}");
            }
        Main.Hud.ShowDetail(null);
        foreach (var item in Catalog.Items) GD.Print($"~ Leiste {item.Kind}: {Main.Hud.SlotTip(item.Kind).Replace("\n", " / ")}");
        Main.ToggleCatalog(); await Frames(3);
        foreach (var g in Enumerable.Range(0, Catalog.Groups.Count))
            if (GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text == Catalog.Groups[g]) is { } tab) { await Click(tab.GetGlobalRect().GetCenter()); await Say($"Katalog {g}"); }
        Main.ToggleCatalog();
        await Press(Key.U); await Say("Upgrades"); await Press(Key.U);
        foreach (var page in Enum.GetValues<Overview.Page>()) { Main.OpenOverview(page); await Say($"Übersicht {page}"); }
        Main.ToggleContracts(); await Say("Verträge");
        Main.ToggleContracts();
        if (Sim.LabsFree) { Main.ToggleResearch(); await Say("Forschung"); Main.ToggleResearch(); }
        if (Main.Region != null) { Main.Hud.OpenRegions(); await Say("Regionen"); await Press(Key.Escape); }
        Main.Hud.OpenMenu(); await Say("Menü"); await Press(Key.Escape);
        if (Main.Region != null) { Main.JumpTo(0); await Frames(20); await Say("Region"); }
    }
}
