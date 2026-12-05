using System.Globalization;
using System.Text;
using Logistics.Core;

namespace Logistics.Runner;

/// <summary>
/// Each major's goods over a whole run (<c>--balance</c>): what its deposits dug, what its facilities made, what it bought and sold to other
/// factions (barter payments included), and what it used or lost (the rest: inputs, food, upkeep, building, gear, raids, the road).
/// </summary>
sealed class GoodsLedger
{
    /// <summary>
    /// Units by faction and good, for each column.
    /// </summary>
    readonly Dictionary<(string Faction, string Good), double> _dug = [], _made = [], _in = [], _out = [], _start = [];

    /// <summary>
    /// Adds units to a column.
    /// </summary>
    static void Add(Dictionary<(string, string), double> column, string faction, string good, double units) =>
        column[(faction, good)] = column.GetValueOrDefault((faction, good)) + units;

    /// <summary>
    /// A deposit's day.
    /// </summary>
    public void Dug(string faction, string good, double units) => Add(_dug, faction, good, units);

    /// <summary>
    /// A facility's day.
    /// </summary>
    public void Made(string faction, string good, double units) => Add(_made, faction, good, units);

    /// <summary>
    /// Goods that left <paramref name="seller"/> and reached <paramref name="buyer"/> (after the carriers' cut).
    /// </summary>
    public void Traded(string seller, string buyer, string good, double sent, double arrived)
    {
        Add(_out, seller, good, sent);
        Add(_in, buyer, good, arrived);
    }

    /// <summary>
    /// Notes what a faction holds and awaits at the start.
    /// </summary>
    public void Start(string faction, string good, double units) => Add(_start, faction, good, units);

    /// <summary>
    /// The balance section: per faction, each good's dug + made, used, bought and sold a day, and its share made at home; exports and imports
    /// summed in catalogue cats.
    /// </summary>
    public void Report(StringBuilder text, IEnumerable<string> majors, Func<string, string> name, Func<string, string, double> held, int days,
        EconomyCatalog catalog)
    {
        text.AppendLine($"## Goods balance (days 1 to {days})").AppendLine();
        text.AppendLine("A day: made (dug + by facilities) / used or lost / bought / sold / piled up in stock, and the share of use made at home. Cats at catalogue prices.")
            .AppendLine();
        text.AppendLine("| Faction | Exports (sold > bought) | Imports (bought > sold) | Piling up (over 2 a day) | Sold / bought (cats a day) |");
        text.AppendLine("| --- | --- | --- | --- | --- |");
        foreach (string f in majors) Summary(text, f, name, held, days, catalog);
        text.AppendLine();
        foreach (string f in majors) Detail(text, f, name, held, days, catalog);
    }

    /// <summary>
    /// One faction's exports and imports.
    /// </summary>
    void Summary(StringBuilder text, string faction, Func<string, string> name, Func<string, string, double> held, int days, EconomyCatalog catalog)
    {
        var goods = Goods(faction).Select(g => (Good: g, Net: (_out.GetValueOrDefault((faction, g)) - _in.GetValueOrDefault((faction, g))) / days))
            .Where(g => Math.Abs(g.Net) >= 0.1).ToList();
        string exports = string.Join(", ", goods.Where(g => g.Net > 0).OrderByDescending(g => g.Net).Select(g => $"{Short(g.Good)} {N(g.Net)}"));
        string imports = string.Join(", ", goods.Where(g => g.Net < 0).OrderBy(g => g.Net).Select(g => $"{Short(g.Good)} {N(-g.Net)}"));
        double sold = Goods(faction).Sum(g => _out.GetValueOrDefault((faction, g)) * Cats(catalog, g)) / days;
        double bought = Goods(faction).Sum(g => _in.GetValueOrDefault((faction, g)) * Cats(catalog, g)) / days;
        string piling = string.Join(", ", Goods(faction)
            .Select(g => (Good: g, Piled: Piled(faction, g, held, days)))
            .Where(g => g.Piled > 2)
            .OrderByDescending(g => g.Piled)
            .Select(g => $"{Short(g.Good)} {N(g.Piled)}"));
        text.AppendLine($"| {name(faction)} | {exports} | {imports} | {piling} | {N(sold)} / {N(bought)} |");
    }

    /// <summary>
    /// One faction's table of goods.
    /// </summary>
    void Detail(StringBuilder text, string faction, Func<string, string> name, Func<string, string, double> held, int days, EconomyCatalog catalog)
    {
        text.AppendLine($"### {name(faction)}").AppendLine();
        text.AppendLine("| Good | Made | Used or lost | Bought | Sold | Piled up | Made at home |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
        foreach (string g in Goods(faction).OrderBy(g => catalog.Good(g)?.Tier).ThenBy(g => g, StringComparer.Ordinal))
        {
            double made = _dug.GetValueOrDefault((faction, g)) + _made.GetValueOrDefault((faction, g));
            double bought = _in.GetValueOrDefault((faction, g)), sold = _out.GetValueOrDefault((faction, g));
            double used = _start.GetValueOrDefault((faction, g)) + made + bought - sold - held(faction, g);
            if (Math.Max(made, used) / days < 0.1) continue;

            string home = used > 0 ? $"{Math.Round(100 * Math.Min(made, used) / used)}%" : "-";
            text.AppendLine($"| {Short(g)} | {N(made / days)} | {N(used / days)} | {N(bought / days)} | {N(sold / days)} | {N(Piled(faction, g, held, days))} | {home} |");
        }

        text.AppendLine();
    }

    /// <summary>
    /// Units a day by which a faction's stock of a good grew over the run.
    /// </summary>
    double Piled(string faction, string good, Func<string, string, double> held, int days) =>
        (held(faction, good) - _start.GetValueOrDefault((faction, good))) / days;

    /// <summary>
    /// The goods a faction touched.
    /// </summary>
    IEnumerable<string> Goods(string faction) => new[] { _dug, _made, _in, _out, _start }
        .SelectMany(c => c.Keys.Where(k => k.Faction == faction).Select(k => k.Good))
        .Distinct()
        .Order(StringComparer.Ordinal);

    /// <summary>
    /// A good's catalogue price.
    /// </summary>
    static double Cats(EconomyCatalog catalog, string good) => catalog.Good(good)?.Cats ?? 0;

    /// <summary>
    /// A Draft 18 id without its prefix.
    /// </summary>
    static string Short(string id) => id.StartsWith("vanilla:", StringComparison.Ordinal) ? id["vanilla:".Length..] : id;

    /// <summary>
    /// A number for the report.
    /// </summary>
    static string N(double v) => v.ToString(v >= 100 ? "N0" : "0.#", CultureInfo.InvariantCulture);
}
