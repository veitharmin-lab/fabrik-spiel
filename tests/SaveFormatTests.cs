using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Fabrik.Sim;

/// <summary>
/// Das Format des Spielstands: Gelesen und geschrieben wird nur das neueste. Was älter oder neuer ist, wird abgelehnt, und es steht da, warum.
/// Was mit den Dateien geschieht, prüft --playtest=team in game/DevTools.Save.cs. Aufruf: tests spielstand
/// </summary>
static class SaveFormatTests
{
    /// <summary>Alles, was Format 4 schreibt: je Zeile ein Datensatz, dahinter seine Felder mit ihrer Art. Was in einer Liste an welcher Stelle steht, sieht man hier nicht.</summary>
    const string Known = """
        SaveGame.Data: Version Int32, Width Int32, Height Int32, Seed Int32, Tick Int64, Money Int64, Earned Int64, CoalMined Int64, CoalBurned Int64, EnergySold Int64, Levels Int32[], Coal String, Belts SaveGame.BeltData[], Miners SaveGame.MinerData[], Plants SaveGame.PlantData[], Cables Int32[][], Player SaveGame.PlayerData, HelperLevel Int32, Helpers Double[][], Post Double[], Orders SaveGame.OrderData[], Income Int64[], Poles Int32[][], Mills SaveGame.MillData[], SecondStageSeen Boolean, CoalMilled Int64, Bar EntityKind[], Land SaveGame.LandData, Cities SaveGame.CityData[], Revenue Int64, DustBurned Int64, ShortSeconds Int64, ContractRevenue Int64, ContractBonus Int64, Fines Int64, History SaveGame.HistoryData, BlueprintsFree Boolean, Blueprints Int32[][][], Placed Int32, SurplusRevenue Int64, LevelBonus Int64, Research SaveGame.ResearchData, Parts SaveGame.PartsData, Realm Realm.Data, Regions Regions.Data, Rivals Rivals.Data, Energies World.EnergiesData, Freight World.FreightData, Junctions World.JunctionData, Wet Boolean, Sight World.SightData
        SaveGame.PlayerData: X Double, Y Double, Pocket Int32, CoalByHand Int64
        SaveGame.LandData: Biome String, Cells String, StartX Int32, StartY Int32, Cities Int32[][], MapVersion Int32, CityVersion Int32, Difficulty Difficulty, Ore Int32
        SaveGame.HistoryData: Since Int64, Seconds Int64, Steps Int32[], Sizes Int32[], Ids String[], Values String, From Int64[], Away Int64[]
        SaveGame.ResearchData: Free Boolean, Mode LabMode, Studied Int64, Spent Int64, Probes Int64[], Known String[], Labs Int32[][], Rate Int64[], Perks Int32[]
        SaveGame.PartsData: Works SaveGame.WorksData[], Turbines Int32[][], Batteries SaveGame.BatteryData[], Spare Int32[], Built Int64[], Made Int64[], Used Int64[]
        Realm.Data: RegionDone Boolean, FactoryMw Int32, Boards Realm.BoardData[], Balance Int64, Research RealmResearch.Data, Owed Int64, EndingSeen Boolean
        Regions.Data: Active Int32, Idle Regions.IdleData[], Export World.ExportData, Now Int64[], Home Regions.HomeData, Earned Int64, DayMinutes Int64[][], CoalGone Int64
        Rivals.Data: Standing Standing.Data, Firms Rivals.RivalData[], Price Int32[][], Habit Int32[][], Bridge Int32[][], Trades Boolean, News Int64[][], FirmIncome Int64, Live Board.Live[], Since Int32[][], Was Int32[][]
        World.EnergiesData: Modules Int32[][], Inverters Int32[][], Sand World.StoreData[], Mirrors Int32[][], Towers Int32[][], Coal Int32, Oil World.OilData
        World.FreightData: Yards World.YardData[], Depot Depot.Data
        World.JunctionData: Splitters World.SplitterData[], Crossings World.CrossingData[]
        World.SightData: Ran Int32[][], Rule SightRule
        SaveGame.BeltData: X Int32, Y Int32, Dir Dir, Items SaveGame.ItemData[], Rate Int64[]
        SaveGame.MinerData: X Int32, Y Int32, Dir Dir, Progress Int32, Output Int32, Rate Int64[], OwnPower Boolean, Ore ItemType, Cells Int32
        SaveGame.PlantData: X Int32, Y Int32, Dir Dir, Coal Int32, Fire Int32, Press Int32, Cold Int32, Hungry Boolean, Eased Boolean, Pushed Boolean, LoadKw Int32, Saving Boolean, FactoryKw Int32, Kind EntityKind, Dust Int32, Fuel ItemType, Selling Boolean, FeedsLabs Boolean, FirmKw Int32, Holding Boolean, Dry Boolean, WaterKw Int32, Thirst Int32, Lately Int32, Before Int32
        SaveGame.OrderData: Type OrderType, Kind EntityKind, X Int32, Y Int32, Dir Dir, Site Int32, Unpaid Boolean
        SaveGame.MillData: X Int32, Y Int32, Dir Dir, Input Int32, Output Int32, Progress Int32, Rate Int64[]
        SaveGame.CityData: Type String, StartKw Int32, GoalKw Int32, Minutes Int32, Price Int32, Floors Int32[], Sites Int32[][], Coal Int32, Burnt Int64, Rate Int64[], Layout SaveGame.LayoutData, Revenue Int64, CoalGot Int64, Deal SaveGame.DealData, PaidLevel Int32
        RealmResearch.Data: Known String[], Layers RealmResearch.LayerData[]
        World.ExportData: Station Int32[], Towers Int32[][], WantKw Int32, Done Boolean, Finale Int64[], Offered Int64[]
        Regions.HomeData: Seed Int32, Biome String, GoalMw Int32, Difficulty Difficulty
        Standing.Data: Known Boolean, Mind Int64[], Level Int32[], Heat Int32[], Shut Int64[], Open Boolean[], Loyal Boolean[], Owed Int64, Missing Int64, Spent Int64, Mix Int32[][], Extra Int64[]
        World.OilData: Pipes Int32[][], Tanks Int32[][], Pumps Int32[][], Burners Int32[][], Refiners Int32[][], Injectors Int32[][], Nets Int64[][], Fields Int64[], Rest Int64[], Water World.WaterData
        World.WaterData: Pumps Int32[][], Boosters Int32[][]
        Depot.Data: Have Int32[], Came Int64[], Used Int64[], Back Int64[], Inside Int32[][], Supply Depot.SupplyData[]
        SaveGame.LayoutData: X Int32, Y Int32, Width Int32, Height Int32, Ground String, Kinds String[], Lots Int32[][], Sockets Int32[][], Decor Int32[][]
        SaveGame.DealData: Trust Int32, Days Int32, NoOfferUntil Int64, Contract Int64[], Money Int64[]
        SaveGame.WorksData: Kind EntityKind, X Int32, Y Int32, Dir Dir, Stock Int32[], Output Int32, Yard Int32[], Making Int32, Done Int32, Progress Int32, Rate Int64[]
        SaveGame.BatteryData: X Int32, Y Int32, Stored Int64, Ready Boolean, Room Boolean, Planned Int64, Half Boolean, Keep Int64, Holding Boolean
        Realm.BoardData: Map String[], Lon Double, Lat Double, Fields Realm.FieldData[], Places Realm.PlaceData[], Stations Int64[][], Lines Int32[][], Learned Climate[], Earned Int64, Study Int64, ShortSeconds Int64, OilStock Int64, Satellites Int32, LaunchDone Int64, Exam Int64[], Version Int32, Last Int64[], MwOf Int32[], Outages Int64[][]
        Regions.IdleData: Place Int32, Biome String, Cities Int32, Built Int32, Done Boolean, DayMoney Int64, DayStudy Int64, Probes Int32[], RestMoney Int64, RestStudy Int64, Packed String, DaySurplus Int64, Coal Int64, DaySent Int64, DayRoom Int64
        Rivals.RivalData: Id String, State RivalState, Shares Int32[][], Home Int32[], Purse Int64, Mood Int32, Trade Int32, NextMove Int64, Target Int32, EnterAt Int64, Fights Int32
        Board.Live: Sum Int64[], Mw Int32[], Places Int64[][]
        World.StoreData: X Int32, Y Int32, Stored Int64, Ready Boolean, Room Boolean, Over Boolean, Planned Int64, Half Boolean, Keep Int64, Holding Boolean
        World.YardData: X Int32, Y Int32, Dir Dir, Trough Int32[], Wagon Int32[], State Int32[]
        World.SplitterData: X Int32, Y Int32, Dir Dir, Turns Int32[], In SaveGame.ItemData[], Out SaveGame.ItemData[][], Rates Int64[][]
        World.CrossingData: X Int32, Y Int32, Dir Dir, Over SaveGame.ItemData[], Under SaveGame.ItemData[], Rates Int64[][]
        SaveGame.ItemData: Type ItemType, From Dir, Pos Int32, Moved Int32
        RealmResearch.LayerData: Studied Int64, Spent Int64, Probes Int64[], Mode LabMode
        Depot.SupplyData: Place Int32, Day Int32[][], Now Int32[], Full Boolean[], Rest Int64[], Second Int32
        Realm.FieldData: Kind Deposit, Cells Int32[], Max Int64, Left Int64
        Realm.PlaceData: X Int32, Y Int32, Name String, Type String, Climate Climate, StartMw Int32, GoalMw Int32, Price Int32, Law Law, Size Int32, Copy Int32, PaidLevel Int32, Earned Int64, Clean Int32, Own Boolean, OfferMw Int32, TakenMw Int32, Last Int32[]
        """;

    public static void Run(Checker Check)
    {
        Check("Geschrieben wird Format 4", SaveGame.Version == 4 && NumberOf(SaveGame.Write(new World(64, 40, 7))) == 4, $"{SaveGame.Version}");
        Check("Format 4 hat neun Upgrades, mit jedem weiteren steigt die Nummer", World.UpgradeCount == 9, $"{World.UpgradeCount}");
        // Vor dem Laden, denn an einem fehlenden Feld stürzt das schon ab
        string[] fields = [.. Written()], known = [.. Known.Split('\n', StringSplitOptions.TrimEntries).SelectMany(l => l[(l.IndexOf(": ") + 2)..].Split(", ").Select(f => $"{l[..l.IndexOf(": ")]}.{f}"))];
        string[] added = [.. fields.Except(known)], gone = [.. known.Except(fields)];
        Check("Die Felder im Spielstand sind die von Format 4", added.Length == 0 && gone.Length == 0, added.Length + gone.Length == 0 ? $"{fields.Length} Felder"
            : $"neu: {string.Join(", ", added)}; fehlt: {string.Join(", ", gone)}. Kostet es Fortschritt, wenn eine ältere Version das übergeht und den Stand ohne es zurückschreibt, oder liest sie es falsch? Dann SaveGame.Version erhöhen und die Liste Known hier anpassen. Sonst genügt die Liste.");

        string good = SaveGame.Write(new World(64, 40, 7));
        // Ein neueres Format darf auch anders gebaut sein, die Meldung muss trotzdem stimmen
        int next = SaveGame.Version + 1;
        foreach (var (what, text) in new[] { ($"Format {next}", With(good, next)), ($"Format {next} mit anders gebauten Feldern", With(good, next).Replace("\"Belts\":[]", "\"Belts\":{\"neu\":1}")), ("Format 999", With(good, 999)) })
            Check($"{what} wird abgelehnt, und es steht da, warum", Refused(text) is InvalidDataException e && e.Message.Contains("neueren Version"), Refused(text)?.Message ?? "geladen");
        string old = With(good.Replace("\"Wet\":", "\"Nass\":").Replace("\"Regions\":", "\"Orte\":"), 2); // so fehlen dort Felder
        foreach (var (what, text) in new[] { ("Format 1", With(good, 1)), ("Format 2", With(good, 2)), ("Format 2 ohne die neuen Felder", old) })
            Check($"{what} wird abgelehnt, und es steht da, warum", Refused(text) is InvalidDataException e && e.Message.Contains($"Format {NumberOf(text)}, gelesen wird erst ab {SaveGame.Version}"), Refused(text)?.Message ?? "geladen");
        foreach (int count in new[] { 0, 4, World.UpgradeCount - 1, World.UpgradeCount + 1 })
            Check($"{count} statt {World.UpgradeCount} Upgrades werden abgelehnt, und es steht da, warum", Refused(Change(good, "Levels", new JsonArray([.. Enumerable.Repeat(0, count).Select(n => (JsonNode)n)]))) is InvalidDataException e && e.Message.Contains("Zahl der Upgrades"), Refused(Change(good, "Levels", new JsonArray([.. Enumerable.Repeat(0, count).Select(n => (JsonNode)n)])))?.Message ?? "geladen");
        foreach (string part in new[] { "Poles", "Cities", "Research", "Parts", "Regions", "Sight" })
            Check($"Fehlt {part}, wird der Stand abgelehnt", Refused(good.Replace($"\"{part}\":", "\"Weg\":")) is InvalidDataException e && e.Message.Contains("fehlt"), Refused(good.Replace($"\"{part}\":", "\"Weg\":"))?.Message ?? "geladen");
        foreach (var (what, text) in new[] { ("Format 0", With(good, 0)), ("Format -1", With(good, -1)), ("Ohne Nummer", With(good, null)), ("Eine Nummer als Wort", With(good, "zwei")), ("Leerer Text", ""), ("null", "null"), ("Halber Stand", good[..(good.Length / 2)]), ("Etwas anderes", "[1,2,3]") })
            Check($"{what} wird abgelehnt", Refused(text) is { } e && !e.Message.Contains("neueren Version"), Refused(text)?.Message ?? "geladen");
    }

    /// <summary>Jedes Feld aller Datensätze, die von Data aus zu erreichen sind, als „Datensatz.Feld Art“. Gefragt wird der Schreiber selbst, was er auslässt, fehlt also auch hier.</summary>
    static IEnumerable<string> Written()
    {
        var seen = new HashSet<Type>(); var open = new Queue<Type>([typeof(SaveGame.Data)]);
        while (open.TryDequeue(out var type))
        {
            if (!seen.Add(type)) continue;
            if (type.GetElementType() is { } part) open.Enqueue(part);
            foreach (var one in type.GenericTypeArguments) open.Enqueue(one); // Listen, Wörterbücher und Nullable
            if (JsonSerializerOptions.Default.GetTypeInfo(type) is not { Kind: JsonTypeInfoKind.Object } record) continue;
            foreach (var f in record.Properties.Where(f => f.Get != null)) { open.Enqueue(f.PropertyType); yield return $"{NameOf(type)}.{f.Name} {NameOf(f.PropertyType)}"; }
        }
    }
    static string NameOf(Type t) => t.GetElementType() is { } part ? NameOf(part) + "[]" : Nullable.GetUnderlyingType(t) is { } plain ? NameOf(plain) + "?"
        : t.IsGenericType ? $"{t.Name.Split('`')[0]}<{string.Join(",", t.GenericTypeArguments.Select(NameOf))}>" : t.DeclaringType is { } outer ? $"{NameOf(outer)}.{t.Name}" : t.Name;

    static int NumberOf(string text) => (int)JsonNode.Parse(text)!["Version"]!;
    static string With(string text, JsonNode? number) => Change(text, "Version", number);
    /// <param name="value">null: Das Feld fehlt ganz</param>
    static string Change(string text, string field, JsonNode? value) { var n = JsonNode.Parse(text)!; if (value == null) n.AsObject().Remove(field); else n[field] = value; return n.ToJsonString(); }
    static Exception? Refused(string text) { try { SaveGame.Read(text); return null; } catch (Exception e) when (e is InvalidDataException or JsonException) { return e; } }
}
