using Meitou.Data;

namespace Logistics.Core;

/// <summary>
/// The item the debug quartermaster hands out for one good: its record, name, and how many units of the good one item counts as.
/// </summary>
public sealed record QuartermasterItem(string Record, string Name, double PerItem);

/// <summary>
/// What a quartermaster deal came to: done or not, the line shown, and the items, units and cats that changed hands.
/// </summary>
public sealed record Deal(bool Done, string Message, int Items = 0, double Units = 0, long Cats = 0);

/// <summary>
/// The debug quartermaster (docs/logistics-core.md "Debug tools"): the player buys goods out of a node's stock, or sells items into it, at the good's
/// catalogue price, so a test can fill or drain a town by hand. The rules on the network live here; <see cref="LogisticsSystem"/> moves the items
/// and the cats.
/// </summary>
public static class Quartermaster
{
    /// <summary>
    /// Below this an amount counts as none.
    /// </summary>
    const double Epsilon = 1e-9;

    /// <summary>
    /// The items handed out for the goods that <see cref="VanillaEconomy.ItemsByRecord"/> leaves to whole kinds: Bread for food, the Katana for
    /// weapons, Mercenary Leather Armour for armour.
    /// </summary>
    public static IReadOnlyList<(string Record, string Good)> Picks { get; } =
    [
        ("1946-gamedata.base", "food"), // Bread
        ("476-gamedata.base", "weapons"), // Katana
        ("2283-gamedata.base", "armour"), // Mercenary Leather Armour
    ];

    /// <summary>
    /// The item handed out for each good of <paramref name="items"/> (item to good, <see cref="VanillaEconomy.Items"/> with the dependents'
    /// mappings): the first of <see cref="Picks"/> and <see cref="VanillaEconomy.ItemsByRecord"/> the game has, else the mapped item with the
    /// lowest base value above 0 (ties by record id).
    /// </summary>
    public static IReadOnlyDictionary<string, QuartermasterItem> Items(GameDatabase db, IReadOnlyDictionary<string, ItemGood> items)
    {
        var chosen = new Dictionary<string, QuartermasterItem>(StringComparer.Ordinal);
        foreach (var (record, name) in Picks.Concat(VanillaEconomy.ItemsByRecord.Select(e => (e.Key, e.Value))))
        {
            string good = EconomyCatalog.Id(name);
            if (chosen.ContainsKey(good) || db.Find(record) is not { } r || items.GetValueOrDefault(record) is not { } mapped || mapped.Good != good)
                continue;

            chosen[good] = new QuartermasterItem(record, r.Name, mapped.PerItem);
        }

        var rest = items
            .Where(e => !chosen.ContainsKey(e.Value.Good))
            .Select(e => (Item: e, Record: db.Find(e.Key)))
            .Where(e => e.Record is not null && e.Record.GetInt("value") > 0)
            .GroupBy(e => e.Item.Value.Good, StringComparer.Ordinal);
        foreach (var g in rest)
        {
            var cheapest = g.OrderBy(e => e.Record!.GetInt("value")).ThenBy(e => e.Item.Key, StringComparer.Ordinal).First();
            chosen[g.Key] = new QuartermasterItem(cheapest.Item.Key, cheapest.Record!.Name, cheapest.Item.Value.PerItem);
        }

        return chosen;
    }

    /// <summary>
    /// Buys about <paramref name="units"/> of <paramref name="good"/> from the node's stock as whole items of <paramref name="item"/> (at least one),
    /// paying the catalogue price rounded up out of <paramref name="money"/>: the stock loses the units, the deal says what to hand over.
    /// Refused, with nothing changed, when the node holds too little or the money is short.
    /// </summary>
    public static Deal Buy(LogisticsNetwork network, string nodeId, GoodType good, double units, QuartermasterItem item, long money)
    {
        int count = Math.Max(1, (int)Math.Round(units / item.PerItem));
        double taken = count * item.PerItem;
        long cats = (long)Math.Ceiling(taken * good.Cats - Epsilon);
        string name = NodeName(network, nodeId);
        double held = network.Economy.Amount(nodeId, good.Id);
        if (held + Epsilon < taken) return new Deal(false, $"{name} holds only {held:0.#} {good.Name}, short of the {taken:0.#} asked.");
        if (money < cats) return new Deal(false, $"{count} x {item.Name} cost {cats:N0} cats; you have {money:N0}.");

        var result = network.Economy.TakeGoods(nodeId, good.Id, taken);
        if (result != EconomyResult.Done) return new Deal(false, $"{name} refused: {result}.");

        return new Deal(true, $"Bought {count} x {item.Name} ({taken:0.#} {good.Name}) from {name} for {cats:N0} cats.", count, taken, cats);
    }

    /// <summary>
    /// Sells <paramref name="units"/> of <paramref name="good"/> (the items already taken from the seller) into the node's stock at the catalogue
    /// price rounded down.
    /// </summary>
    public static Deal Sell(LogisticsNetwork network, string nodeId, GoodType good, int items, double units)
    {
        string name = NodeName(network, nodeId);
        if (units < Epsilon) return new Deal(false, $"Nothing the selected character carries counts as {good.Name}.");

        var result = network.Economy.AddGoods(nodeId, good.Id, units);
        if (result != EconomyResult.Done) return new Deal(false, $"{name} refused: {result}.");

        long cats = (long)Math.Floor(units * good.Cats + Epsilon);
        return new Deal(true, $"Sold {items} items ({units:0.#} {good.Name}) to {name} for {cats:N0} cats.", items, units, cats);
    }

    /// <summary>
    /// How many of a stack of <paramref name="quantity"/> items worth <paramref name="perItem"/> units each go toward <paramref name="wanted"/> units.
    /// </summary>
    public static int Take(int quantity, double perItem, double wanted) =>
        perItem <= 0 || wanted < Epsilon ? 0 : Math.Min(quantity, (int)Math.Ceiling(wanted / perItem - Epsilon));

    /// <summary>
    /// The node's name, or its id when it has none.
    /// </summary>
    static string NodeName(LogisticsNetwork network, string nodeId) => network.Node(nodeId)?.Name ?? nodeId;
}
