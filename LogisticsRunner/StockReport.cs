using Logistics.Core.Policy;
using System.Globalization;
using System.Text;
using Logistics.Core;
using Logistics.Seed;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.World;
using Meitou.Simulation.Population;

namespace Logistics.Runner;

/// <summary>
/// The <c>stock</c> command (docs/balance-runner.md "Squad stock on the real map"): seeds the real map from a game install, base game or the
/// install's mod list, and reports the squad types, the measured patrols beside their estimates, and each faction's starting stock in points
/// and cats, as Markdown.
/// </summary>
public static class StockReport
{
    /// <summary>
    /// How many of a faction's squad types the report lists, largest worth first.
    /// </summary>
    const int TopTypes = 5;

    /// <summary>
    /// The real map's network, the vanilla squad types it was built from, and its population data (towns, roads, factions).
    /// </summary>
    public sealed record RealMap(LogisticsNetwork Network, IReadOnlyList<VanillaSquadType> Vanilla, GameDatabase Db, bool Mods, PopulationData Data)
    {
        /// <summary>
        /// The map as the trade policy takes it.
        /// </summary>
        public static implicit operator PolicyMap(RealMap map) => new(map.Network, map.Db, map.Data);
    }

    /// <summary>
    /// The install's map under the base game (<paramref name="mods"/> false) or its mod list, with <paramref name="squadRules"/> (none when null).
    /// </summary>
    public static RealMap Load(GameInstall install, bool mods, Action<string> log, SquadRules? squadRules = null)
    {
        var order = mods ? LoadOrder.FromInstall(install) : LoadOrder.BaseGame(install);
        var db = GameDatabase.Load(order);
        var levels = mods ? WorldLevelData.Load(install, order) : WorldLevelData.LoadBaseGame(install);
        var data = PopulationData.Create(db, levels.Towns().ToList(), roads: levels.Roads());
        var network = LogisticsCoreEntry.VanillaNetwork(data, new OwnerRules(), squadRules ?? new SquadRules(), new EconomyRules(),
            BalanceRunner.StartHour, log);
        return new RealMap(network, VanillaSquads.Types(db), db, mods, data);
    }

    /// <summary>
    /// The report of <paramref name="map"/>, factions by their names.
    /// </summary>
    public static string Write(RealMap map)
    {
        string FactionName(string id) => map.Db.Find(id)?.Name is { Length: > 0 } name ? name : id;
        var text = new StringBuilder();
        text.AppendLine(map.Mods ? "# Squad stock (the install's mod list)" : "# Vanilla squad stock").AppendLine();
        text.AppendLine($"The {(map.Mods ? "install's mod list's" : "base game's")} squad types and starting stock as Logistics Core seeds them "
            + "([squad-stock.md](squad-stock.md)). Written by `dotnet run --project LogisticsRunner -- stock"
            + $"{(map.Mods ? " --mods" : "")} --out <file>`.").AppendLine();
        Types(text, map.Network.Squads.Catalog);
        Measured(text, map.Network.Squads.Catalog, map.Vanilla);
        Factions(text, map.Network, FactionName);
        return text.ToString();
    }

    /// <summary>
    /// How many squad types there are, by where their value comes from.
    /// </summary>
    static void Types(StringBuilder text, SquadCatalog catalog)
    {
        var all = catalog.All;
        text.AppendLine("## Squad types").AppendLine();
        text.AppendLine($"{all.Count} squad types: {Count(all, ValueSource.Measured)} measured, {Count(all, ValueSource.Estimated)} estimated, "
            + $"{Count(all, ValueSource.Mod)} set by mods; {all.Count(t => t.Heads <= 0)} have no members (shop or building templates).");
        text.AppendLine();
    }

    /// <summary>
    /// The measured patrols beside the estimate from their members' combat stats.
    /// </summary>
    static void Measured(StringBuilder text, SquadCatalog catalog, IReadOnlyList<VanillaSquadType> vanilla)
    {
        text.AppendLine("## Measured templates against the stats estimate").AppendLine();
        text.AppendLine($"Calibration: the stats estimate x {VanillaSquads.Calibration(vanilla).ToString("0.00", CultureInfo.InvariantCulture)} "
            + "(geometric mean of measured / stats over the uncapped measured templates; stats include the race factor).").AppendLine();
        foreach (var (template, why) in VanillaSquads.Excluded.OrderBy(e => e.Key, StringComparer.Ordinal))
            text.AppendLine($"Left out: {catalog.Find(VanillaSquads.TypeId(template))?.Name ?? template} ({why}); it is estimated.").AppendLine();
        text.AppendLine("| Squad | Heads | Measured per head | Stats estimate | Calibrated estimate | Calibrated / measured | Base tier | Cats per head |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
        var estimates = vanilla.ToDictionary(v => v.Template, v => v, StringComparer.Ordinal);
        foreach (var m in VanillaSquads.Measured.Values.OrderByDescending(m => m.PointsPerHead))
        {
            var type = catalog.Find(VanillaSquads.TypeId(m.Template));
            if (type is null || !estimates.TryGetValue(m.Template, out var v)) continue;

            string measured = type.Source == ValueSource.Measured ? (m.Capped ? "> " : "") + N(m.PointsPerHead) : "(size changed: not used)";
            string stats = v.StatsPointsPerHead is { } x ? N(x) : "";
            string calibrated = v.EstimatedPointsPerHead is { } e ? N(e) : "";
            string ratio = v.EstimatedPointsPerHead is { } c ? (c / m.PointsPerHead).ToString("0.00", CultureInfo.InvariantCulture) : "";
            text.AppendLine($"| {m.Name} | {N(type.Heads, "0.#")} | {measured} | {stats} | {calibrated} | {ratio} | {type.BaseTier} | "
                + $"{N(type.Cats(type.BaseTier))} |");
        }

        text.AppendLine();
    }

    /// <summary>
    /// Each faction's starting stock: nodes held, people, worth in points and cats, weekly maintenance, and its largest squad types.
    /// </summary>
    static void Factions(StringBuilder text, LogisticsNetwork network, Func<string, string> factionName)
    {
        var rows = network.Nodes()
            .Where(n => n.Kind == NodeKind.Ownable && n.Owner is not null)
            .GroupBy(n => n.Owner!, StringComparer.Ordinal)
            .Select(g => (Faction: g.Key, Nodes: g.Count(), Stock: g.Select(n => network.Squads.Summary(n.Id)!).ToList()))
            .Where(r => r.Stock.Sum(s => s.Ready) > 0)
            .OrderByDescending(r => r.Stock.Sum(s => s.Points))
            .ToList();

        text.AppendLine("## Starting stock by faction").AppendLine();
        text.AppendLine("| Faction | Nodes | People | Points | Cats | Maintenance (cats/week) | Largest squad types (people) |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
        foreach (var r in rows)
        {
            text.AppendLine($"| {factionName(r.Faction)} | {r.Nodes} | {r.Stock.Sum(s => s.Ready)} | {N(r.Stock.Sum(s => s.Points))} | "
                + $"{N(r.Stock.Sum(s => s.Cats))} | {N(r.Stock.Sum(s => s.MaintenanceCatsPerWeek))} | {Largest(network, r.Stock)} |");
        }

        text.AppendLine();
    }

    /// <summary>
    /// A faction's largest squad types by worth, with their people.
    /// </summary>
    static string Largest(LogisticsNetwork network, List<StockSummary> stock)
    {
        var catalog = network.Squads.Catalog;
        var byType = stock
            .SelectMany(s => s.Counts)
            .GroupBy(c => c.SquadType, StringComparer.Ordinal)
            .Select(g => (Type: catalog.Find(g.Key)!, People: g.Sum(c => c.Ready + c.KnockedOut), Points: g.Sum(c => catalog.Find(g.Key)!.Worth(c.Tier) * (c.Ready + c.KnockedOut))))
            .OrderByDescending(t => t.Points)
            .Take(TopTypes);
        return string.Join(", ", byType.Select(t => $"{t.Type.Name} ({t.People})"));
    }

    /// <summary>
    /// How many types take their value from <paramref name="source"/>.
    /// </summary>
    static int Count(IReadOnlyList<SquadType> types, ValueSource source) => types.Count(t => t.Source == source);

    /// <summary>
    /// A number for the report.
    /// </summary>
    static string N(double value, string format = "#,0") => value.ToString(format, CultureInfo.InvariantCulture);
}
