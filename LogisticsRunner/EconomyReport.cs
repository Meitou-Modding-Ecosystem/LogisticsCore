using Logistics.Core.Policy;
using System.Globalization;
using System.Text;
using Logistics.Core;

namespace Logistics.Runner;

/// <summary>
/// The <c>economy</c> command (docs/balance-runner.md "Economy on the real map"): seeds the real map's economy, runs it some days with nothing
/// moving goods between nodes and no raids, and reports each faction's deposits, facilities, what they made and which facilities sat idle, as
/// Markdown.
/// </summary>
public static class EconomyReport
{
    /// <summary>
    /// The report of <paramref name="map"/> after <paramref name="days"/> days.
    /// </summary>
    public static string Write(StockReport.RealMap map, int days)
    {
        string FactionName(string id) => map.Db.Find(id)?.Name is { Length: > 0 } name ? name : id;
        var network = map.Network;
        var text = new StringBuilder();
        text.AppendLine(map.Mods ? "# Economy (the install's mod list)" : "# Vanilla economy").AppendLine();
        text.AppendLine($"The {(map.Mods ? "install's mod list's" : "base game's")} economy as Logistics Core seeds it ([economy.md](economy.md)), "
            + $"then {days} days with no goods moved between nodes and no raids. Written by `dotnet run --project LogisticsRunner -- economy"
            + $"{(map.Mods ? " --mods" : "")} --days {days} --out <file>`.").AppendLine();

        Table(text, network);
        Seeding(text, network, FactionName);
        var made = Run(network, days);
        Output(text, network, made, days, FactionName);
        return text.ToString();
    }

    /// <summary>
    /// Which TOWN records of the deposit table matched placed towns, and which matched none.
    /// </summary>
    static void Table(StringBuilder text, LogisticsNetwork network)
    {
        var records = network.Seeds.Select(n => n.Record).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var missing = VanillaEconomy.DepositsByTown.Keys.Where(k => !records.Contains(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        int nodes = network.Nodes().Count(n => network.Economy.Deposits(n.Id).Count > 0);
        text.AppendLine("## Deposit table").AppendLine();
        text.AppendLine($"{VanillaEconomy.DepositsByTown.Count} town records, {nodes} nodes with deposits. "
            + (missing.Count == 0 ? "Every record matched a placed town." : $"No town is placed from {string.Join(", ", missing)}.")).AppendLine();
    }

    /// <summary>
    /// Each faction's nodes, slots, deposits and facilities at the start.
    /// </summary>
    static void Seeding(StringBuilder text, LogisticsNetwork network, Func<string, string> factionName)
    {
        text.AppendLine("## Seeded by faction").AppendLine();
        text.AppendLine("| Faction | Nodes | Slots | Deposits (units/day) | Facilities |");
        text.AppendLine("| --- | --- | --- | --- | --- |");
        foreach (var (faction, nodes) in Factions(network))
        {
            var deposits = nodes.SelectMany(n => network.Economy.Deposits(n)).GroupBy(d => d.Good).Select(g => (Good(g.Key), g.Sum(d => d.PerDay)));
            var facilities = nodes.SelectMany(n => network.Economy.Facilities(n)).GroupBy(f => f.Type).Select(g => (Good(g.Key), (double)g.Count()));
            text.AppendLine($"| {factionName(faction)} | {nodes.Count} | {nodes.Sum(network.Economy.Slots)} | {List(deposits)} | {List(facilities)} |");
        }

        text.AppendLine();
    }

    /// <summary>
    /// Runs <paramref name="days"/> days; returns what each facility made in all.
    /// </summary>
    static Dictionary<long, double> Run(LogisticsNetwork network, int days)
    {
        var made = new Dictionary<long, double>();
        long start = network.Hour;
        for (int day = 1; day <= days; day++)
        {
            network.AdvanceTo(start + day * 24L);
            network.TakeEvents();
            foreach (var f in network.Economy.All) made[f.Id] = made.GetValueOrDefault(f.Id) + f.MadeToday;
        }

        return made;
    }

    /// <summary>
    /// Each faction's output over the run, its stock's worth at the end, and its facilities that made nothing.
    /// </summary>
    static void Output(StringBuilder text, LogisticsNetwork network, Dictionary<long, double> made, int days, Func<string, string> factionName)
    {
        var catalog = network.Economy.Catalog;
        text.AppendLine($"## After {days} days").AppendLine();
        text.AppendLine("| Faction | Made (units/day) | Stock worth (cats) | Idle the whole run |");
        text.AppendLine("| --- | --- | --- | --- |");
        foreach (var (faction, nodes) in Factions(network))
        {
            var facilities = nodes.SelectMany(n => network.Economy.All.Where(f => f.Node == n)).ToList();
            var output = facilities.GroupBy(f => catalog.Facility(f.Type)!.Output).Select(g => (Good(g.Key), g.Sum(f => made[f.Id]) / days));
            var idle = facilities.Where(f => made[f.Id] == 0).GroupBy(f => f.Type).Select(g => (Good(g.Key), (double)g.Count()));
            double worth = nodes.Where(n => network.Economy.Home(n) == n).SelectMany(n => network.Economy.Goods(n)).Sum(g => g.Value * catalog.Good(g.Key)!.Cats);
            text.AppendLine($"| {factionName(faction)} | {List(output.Where(o => o.Item2 > 0))} | {N(worth)} | {List(idle)} |");
        }

        text.AppendLine();
    }

    /// <summary>
    /// The factions holding nodes with slots or deposits, with those nodes, largest first.
    /// </summary>
    static IEnumerable<(string Faction, List<string> Nodes)> Factions(LogisticsNetwork network) => network.Nodes()
        .Where(n => n.Kind == NodeKind.Ownable && n.Owner is not null)
        .Where(n => network.Economy.Slots(n.Id) > 0 || network.Economy.Deposits(n.Id).Count > 0)
        .GroupBy(n => n.Owner!, StringComparer.Ordinal)
        .Select(g => (g.Key, g.Select(n => n.Id).ToList()))
        .Where(f => f.Item2.Any(n => network.Economy.Facilities(n).Count > 0 || network.Economy.Deposits(n).Count > 0))
        .OrderByDescending(f => f.Item2.Count)
        .ThenBy(f => f.Key, StringComparer.Ordinal);

    /// <summary>
    /// A good's or type's short name.
    /// </summary>
    static string Good(string id) => id.StartsWith("vanilla:", StringComparison.Ordinal) ? id["vanilla:".Length..] : id;

    /// <summary>
    /// "name amount, ..." sorted by name.
    /// </summary>
    static string List(IEnumerable<(string Name, double Amount)> items) =>
        string.Join(", ", items.OrderBy(i => i.Name, StringComparer.Ordinal).Select(i => $"{i.Name} {N(i.Amount, "0.#")}"));

    /// <summary>
    /// A number for the report.
    /// </summary>
    static string N(double value, string format = "#,0") => value.ToString(format, CultureInfo.InvariantCulture);
}
