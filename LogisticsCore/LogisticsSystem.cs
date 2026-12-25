using System.Text.Json.Nodes;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Player;
using Meitou.Simulation.Trading;
using Logistics.Core.Policy;

namespace Logistics.Core;

/// <summary>
/// Logistics Core's tick system, after the population (docs/logistics-core.md "Tick"): each slow-world step moves the network's clock to the
/// world's whole game hour (ending penalties), runs the trade policy and delivers the queued events to the dependents' handlers. Hashed and saved.
/// It applies the debug tools' commands, also while paused, publishes their <see cref="DebugView"/>, and puts what the player sells to a town's
/// traders into its stock.
/// </summary>
public sealed class LogisticsSystem(LogisticsNetwork network, Subscriptions.Delivery delivery, Action<string> log, DebugSetup? debug = null,
    Func<bool, TradeRun>? policy = null, ShopSales? shop = null) : IWorldReady, IStateHashed, IModSaveData, IPausedCommandHandler, ITradeObserver
{
    /// <summary>
    /// What the debug tools need from the world's data.
    /// </summary>
    readonly DebugSetup _debug = debug ?? DebugSetup.None;

    /// <summary>
    /// The last published view.
    /// </summary>
    DebugView? _view;

    /// <summary>
    /// Saved nodes this world lacks, written again with the next save.
    /// </summary>
    List<JsonObject> _kept = [];

    /// <summary>
    /// The world's network.
    /// </summary>
    public LogisticsNetwork Network { get; } = network;

    /// <summary>
    /// The whole game hour of <paramref name="world"/>.
    /// </summary>
    public static long HourOf(World world) => (long)Math.Floor(world.GameHours);

    /// <summary>
    /// Sets the clock to the world's hour before the first tick, so a capture in the first tick counts its penalty from the world's time.
    /// </summary>
    public void Ready(World world, bool fromSave) => Start(HourOf(world));

    /// <summary>
    /// Sets the clock to <paramref name="hour"/> (plus what the debug tools ran ahead), starts the trade policy and publishes the first view.
    /// </summary>
    public void Start(long hour)
    {
        Network.AdvanceTo(hour + Network.Ahead);
        StartPolicy();
        Publish();
    }

    /// <inheritdoc />
    public void SlowWorld(World world) => Step(HourOf(world));

    /// <summary>
    /// One step at the world's <paramref name="hour"/> (plus what the debug tools ran ahead): the clock moves, then the queued events are
    /// delivered; a new hour publishes a new view.
    /// </summary>
    public void Step(long hour)
    {
        long before = Network.Hour;
        Network.AdvanceTo(hour + Network.Ahead);
        bool stepped = Policy?.Busy(Network.Economy.LastDay) == true;
        Policy?.Tick(Network.Economy.LastDay);
        Deliver();
        if (Network.Hour != before || stepped || _view is null) Publish();
    }

    #region Policy

    /// <summary>
    /// The trade policy's driver, once the world is ready; null when the setting is off or no world data built one.
    /// </summary>
    public PolicyDriver? Policy { get; private set; }

    /// <summary>
    /// The policy's saved state, read before the world is ready.
    /// </summary>
    JsonObject? _savedPolicy;

    /// <summary>
    /// Starts the policy: from the save when it holds one, else fresh with the starting stores (a new game, or a save made without it).
    /// </summary>
    void StartPolicy()
    {
        if (policy is null || Policy is not null) return;

        var run = policy(_savedPolicy is null);
        Policy = new PolicyDriver(run, Network.Economy.LastDay);
        if (_savedPolicy is not null) Policy.Read(_savedPolicy);
        _savedPolicy = null;
    }

    #endregion

    /// <summary>
    /// A deal in a trade window: what any played clan sells a town's trader goes into the town's stock (<see cref="ShopSales"/>).
    /// </summary>
    public void Traded(World world, in TradeSale sale)
    {
        if (shop is null) return;

        var (sign, trader) = shop.Effect(world, sale);
        if (sign == 0 || !world.Characters.TryResolveNext(trader, out int slot)) return;
        if (shop.NodeAt(world.Characters.Next[slot].Position) is not { } node) return;

        ShopSales.Apply(Network, node, sale.Record, sale.Units, sign);
    }

    /// <summary>
    /// Delivers the queued events.
    /// </summary>
    void Deliver()
    {
        var events = Network.TakeEvents();
        if (events.Count > 0) delivery.Deliver(events);
    }

    #region Debug tools

    /// <summary>
    /// The debug tools' copy of the network, made after the last step that changed it; null before the first.
    /// </summary>
    public DebugView? View => Volatile.Read(ref _view);

    /// <summary>
    /// Applies the debug tools' commands (<see cref="LogisticsAdvance"/>, <see cref="LogisticsTrade"/>, <see cref="LogisticsContract"/>), telling the player how each went.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        bool changed = false;
        foreach (var command in commands)
        {
            switch (command)
            {
                case LogisticsAdvance advance:
                    world.Post(Advance(advance.Days));
                    changed = true;
                    break;
                case LogisticsTrade trade:
                    world.Post(Trade(world, trade).Message);
                    changed = true;
                    break;
                case LogisticsContract contract:
                    world.Post(Contract(contract));
                    changed = true;
                    break;
            }
        }

        if (changed) Publish();
    }

    /// <summary>
    /// Runs whole days of the economy at once and delivers what they raised.
    /// </summary>
    public string Advance(int days)
    {
        days = Math.Clamp(days, 1, LogisticsDebug.MaxDays);
        Policy?.CatchUp(Network.Economy.LastDay);
        for (int d = 0; d < days; d++)
        {
            Network.AdvanceDays(1);
            Policy?.CatchUp(Network.Economy.LastDay);
        }

        Deliver();
        Publish();
        return $"Logistics: ran {days} day{(days == 1 ? "" : "s")}; the economy is now {Network.Ahead / 24} days ahead of the world.";
    }

    /// <summary>
    /// Buys the debug tools' contract from the trade policy.
    /// </summary>
    public string Contract(LogisticsContract contract) => "Logistics: " + (Policy is null
        ? "the trade and war simulation is off."
        : Policy.Run.Contract(contract.Kind, contract.Node));

    /// <summary>
    /// One quartermaster deal with the character's inventory and the money of the clan that gave the command (its seat's faction): in a multiplayer
    /// game each clan pays and is paid for its own deals, and a seat deals only with a character it may order.
    /// </summary>
    Deal Trade(World world, LogisticsTrade trade)
    {
        var table = world.Characters;
        if (world.Players.SeatOf(trade) is not { } seat || world.Ordered(trade, [trade.Character]).Count == 0
            || !table.TryResolveNext(trade.Character, out int slot) || table.Cold(slot)?.Inventory is not { } inventory)
            return new Deal(false, "Logistics: the selected character is gone.");
        if (Network.Economy.Catalog.Good(trade.Good) is not { } good) return new Deal(false, $"Logistics: no good {trade.Good}.");

        var deal = trade.Buy ? Buy(world, slot, inventory, trade, good, seat.Faction) : Sell(inventory, trade, good, seat.Faction);
        return deal with { Message = "Logistics: " + deal.Message };
    }

    /// <summary>
    /// Buys out of the node's stock into the inventory (what does not fit drops at the character's feet).
    /// </summary>
    Deal Buy(World world, int slot, Inventory inventory, LogisticsTrade trade, GoodType good, PlayerFaction clan)
    {
        if (!_debug.Items.TryGetValue(good.Id, out var item) || _debug.Make is null) return new Deal(false, $"No item stands for {good.Name}.");

        var deal = Quartermaster.Buy(Network, trade.Node, good, trade.Units, item, clan.Money);
        if (!deal.Done) return deal;

        clan.Money -= deal.Cats;
        foreach (var made in Made(item, deal.Items))
        {
            if (!inventory.Add(made)) world.GroundItems.Drop(made, world.Characters.Next[slot].Position, 0);
        }

        return deal;
    }

    /// <summary>
    /// The items of a purchase: one stack, or one item each for a kind that never stacks.
    /// </summary>
    IEnumerable<ItemInstance> Made(QuartermasterItem item, int count)
    {
        if (_debug.Make!(item.Record, 1) is not { } first) yield break;
        if (!InventoryCommands.NeverStacks(first.Type))
        {
            if (_debug.Make(item.Record, count) is { } stack) yield return stack;
            yield break;
        }

        yield return first;
        for (int i = 1; i < count; i++)
        {
            if (_debug.Make(item.Record, 1) is { } next) yield return next;
        }
    }

    /// <summary>
    /// Sells carried items (in the grids, never worn ones) that count as the good into the node's stock, about the units asked.
    /// </summary>
    Deal Sell(Inventory inventory, LogisticsTrade trade, GoodType good, PlayerFaction clan)
    {
        double wanted = trade.Units, units = 0;
        int sold = 0;
        var carried = inventory.All()
            .Where(i => InventoryCommands.IsGridSection(i.Section))
            .Select(i => (Item: i, Good: Network.Economy.Setup.ItemGoodOf(i.Record)))
            .Where(e => e.Good?.Good == good.Id)
            .ToList();
        foreach (var (item, mapped) in carried)
        {
            int take = Quartermaster.Take(item.Quantity, mapped!.PerItem, wanted - units);
            for (int i = 0; i < take; i++) inventory.RemoveOne(item);
            units += take * mapped.PerItem;
            sold += take;
        }

        var deal = Quartermaster.Sell(Network, trade.Node, good, sold, units);
        if (deal.Done) clan.Money += deal.Cats;
        return deal;
    }

    /// <summary>
    /// Makes and publishes a new view.
    /// </summary>
    void Publish() => Volatile.Write(ref _view, DebugView.Of(Network, _debug.Names, _debug.Positions, Policy?.Run.View()));

    #endregion

    /// <inheritdoc />
    public void Hash(ref StateHasher hasher)
    {
        Network.Hash(ref hasher);
        if (Policy is not null) hasher.Add(Rng.StableHash(Policy.Write().ToJsonString()));
    }

    /// <inheritdoc />
    public void Write(Stream stream) => NetworkSave.Write(Network, _kept, stream, Policy?.Write() ?? _savedPolicy);

    /// <inheritdoc />
    public void Read(Stream stream) => _kept = NetworkSave.Read(Network, stream, log, out _savedPolicy);
}
