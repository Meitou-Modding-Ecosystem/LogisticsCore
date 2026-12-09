using System.Globalization;
using System.Numerics;
using System.Text;
using Meitou.Modding;
using Meitou.Simulation;

namespace Logistics.Core;

/// <summary>
/// The debug tools (docs/logistics-core.md "Debug tools"): the dev console's <c>lc</c> command and the F10 menu's Logistics rows. They read the
/// running system's <see cref="DebugView"/> on the host's thread and queue <see cref="LogisticsAdvance"/> and <see cref="LogisticsTrade"/> for
/// the world to apply.
/// </summary>
public static class LogisticsDebug
{
    #region Registration

    /// <summary>
    /// The console command's name.
    /// </summary>
    public const string Command = "lc";

    /// <summary>
    /// The most days one advance runs.
    /// </summary>
    public const int MaxDays = 30;

    /// <summary>
    /// What <c>lc help</c> prints.
    /// </summary>
    public const string Help = """
        lc nodes [faction]          every node: holder, food, weapons, armour, facilities working, people ready
        lc node [name]              one node in full (no name: the node nearest the camera)
        lc faction <name>           a faction's nodes, stock and factor
        lc goods                    the goods and their prices
        lc day [days]               run 1 (or up to 30) days of the economy at once
        lc buy <good> <units> [node]   the selected character buys from the node's stock at the good's price
        lc sell <good> <units> [node]  the selected character sells carried items into the node's stock
        lc trade [node]             caravans on the road (to or from the node): where they left, each drop, its day
        lc raids [node]             raids of the last weeks, parties on the road (bands, raiders, patrols)
        lc minors                   minor factions: capital, food, treasury, squads
        lc squads [faction]         majors' levy and defence squads
        lc crime [node]             crime each node feels, its defence, the chance a passing weak caravan is taken
        lc contract <raid|sabotage|blockade|assassinate> [node]   hire the nearest minor raider against the node's holder
        """;

    /// <summary>
    /// Adds the console command and the F10 rows; <paramref name="view"/> is the running world's view (null before a world runs).
    /// </summary>
    public static void Register(ModContext context, Func<DebugView?> view)
    {
        context.AddConsoleCommand(Command, "lc <nodes|node|faction|goods|day|buy|sell|trade|raids|minors|squads|crime|contract> ...", "Logistics Core: economy status, advance days, quartermaster",
            c => Run(view(), c.Arguments, c.Selected, c.Target, c.Tick, c.Enqueue));
        context.AddDebugCommand("Logistics: node status (name; empty = nearest)", c => Status(view(), c.Field, c.Target), hasField: true);
        context.AddDebugCommand("Logistics: advance days (number; empty = 1)",
            c => Run(view(), ["day", .. Words(c.Field)], c.Selected, c.Target, c.Tick, c.Enqueue), hasField: true);
        context.AddDebugCommand("Logistics: buy (good units [node])",
            c => Run(view(), ["buy", .. Words(c.Field)], c.Selected, c.Target, c.Tick, c.Enqueue), hasField: true);
        context.AddDebugCommand("Logistics: sell (good units [node])",
            c => Run(view(), ["sell", .. Words(c.Field)], c.Selected, c.Target, c.Tick, c.Enqueue), hasField: true);
    }

    /// <summary>
    /// The words of an F10 field.
    /// </summary>
    static string[] Words(string? field) => (field ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    #endregion

    #region Commands

    /// <summary>
    /// One <c>lc</c> command: its text, or what it queued.
    /// </summary>
    public static string Run(DebugView? view, IReadOnlyList<string> args, IReadOnlyList<CharacterId> selected, Vector3 target, long tick,
        Action<SimCommand> enqueue)
    {
        if (view is null) return "Logistics Core has no running world yet.";
        if (args.Count == 0) return Help;

        var rest = args.Skip(1).ToList();
        return args[0].ToLowerInvariant() switch
        {
            "nodes" => Nodes(view, rest.Count == 0 ? null : string.Join(' ', rest)),
            "node" => Node(view, string.Join(' ', rest), target),
            "faction" => rest.Count == 0 ? "Name a faction: lc faction <name>." : Faction(view, string.Join(' ', rest)),
            "goods" => Goods(view),
            "day" or "days" => Advance(rest, tick, enqueue),
            "buy" => Trade(view, rest, buy: true, selected, target, tick, enqueue),
            "sell" => Trade(view, rest, buy: false, selected, target, tick, enqueue),
            "trade" or "caravans" => PolicyText.Caravans(view, Joined(rest), target),
            "raids" => PolicyText.Raids(view, Joined(rest), target),
            "minors" => PolicyText.Minors(view),
            "squads" => PolicyText.Squads(view, Joined(rest)),
            "crime" => PolicyText.Crime(view, Joined(rest), target),
            "contract" => Contract(view, rest, target, tick, enqueue),
            _ => Help,
        };
    }

    /// <summary>
    /// The words after the command as one text; null when none.
    /// </summary>
    static string? Joined(IReadOnlyList<string> rest) => rest.Count == 0 ? null : string.Join(' ', rest);

    /// <summary>
    /// The F10 status line of one node.
    /// </summary>
    public static string Status(DebugView? view, string? text, Vector3 target)
    {
        if (view is null) return "Logistics Core has no running world yet.";
        if (view.Node(text, target) is not { } node) return $"No single node matches \"{text}\".";

        var working = node.Facilities.Count(f => f.State == FacilityState.Working);
        return $"{node.Info.Name} ({node.OwnerName}): {Stock(view, node.Goods, 4)}; facilities {working}/{node.Facilities.Count} working; "
            + $"{node.Ready} people ready";
    }

    /// <summary>
    /// <c>lc day [days]</c>: queues the advance.
    /// </summary>
    static string Advance(IReadOnlyList<string> rest, long tick, Action<SimCommand> enqueue)
    {
        int days = 1;
        if (rest.Count > 0 && (!int.TryParse(rest[0], CultureInfo.InvariantCulture, out days) || days is < 1 or > MaxDays))
            return $"Days must be a whole number from 1 to {MaxDays}.";

        enqueue(new LogisticsAdvance(days) { Tick = tick });
        return $"Running {days} day{(days == 1 ? "" : "s")} of the economy now; lc nodes shows the result.";
    }

    /// <summary>
    /// <c>lc buy|sell &lt;good&gt; &lt;units&gt; [node]</c>: queues the deal for the first selected character.
    /// </summary>
    static string Trade(DebugView view, IReadOnlyList<string> rest, bool buy, IReadOnlyList<CharacterId> selected, Vector3 target, long tick,
        Action<SimCommand> enqueue)
    {
        string verb = buy ? "buy" : "sell";
        if (rest.Count < 2) return $"lc {verb} <good> <units> [node]";
        if (view.Good(rest[0]) is not { } good) return $"No single good matches \"{rest[0]}\". Goods: {string.Join(", ", view.Goods.Select(g => g.Name))}.";
        if (!double.TryParse(rest[1], CultureInfo.InvariantCulture, out double units) || units <= 0) return "Units must be a number above 0.";
        if (view.Node(string.Join(' ', rest.Skip(2)), target) is not { } node) return $"No single node matches \"{string.Join(' ', rest.Skip(2))}\".";
        if (selected.Count == 0) return $"Select the character who should {verb} the goods.";

        enqueue(new LogisticsTrade(node.Info.Id, good.Id, units, buy, selected[0]) { Tick = tick });
        return $"{(buy ? "Buying" : "Selling")} {units:0.#} {good.Name} {(buy ? "from" : "to")} {node.Info.Name} at {good.Cats:0.#} cats each.";
    }

    /// <summary>
    /// The party each <c>lc contract</c> word hires.
    /// </summary>
    static readonly Dictionary<string, Policy.PartyKind> Contracts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["raid"] = Policy.PartyKind.Contractor,
        ["sabotage"] = Policy.PartyKind.Saboteur,
        ["blockade"] = Policy.PartyKind.Blockader,
        ["assassinate"] = Policy.PartyKind.Assassin,
    };

    /// <summary>
    /// <c>lc contract &lt;kind&gt; [node]</c>: queues the contract against the node named or nearest.
    /// </summary>
    static string Contract(DebugView view, IReadOnlyList<string> rest, Vector3 target, long tick, Action<SimCommand> enqueue)
    {
        if (view.Policy is null) return "The trade and war simulation is off (setting \"Simulate trade and war\"), or has not started yet.";
        if (rest.Count == 0 || !Contracts.TryGetValue(rest[0], out var kind)) return "lc contract <raid|sabotage|blockade|assassinate> [node]";

        string text = string.Join(' ', rest.Skip(1));
        if (view.Node(text, target) is not { } node) return $"No single node matches \"{text}\".";

        enqueue(new LogisticsContract(kind, node.Info.Id) { Tick = tick });
        return $"Hiring a {rest[0].ToLowerInvariant()} against {node.Info.Name} ({node.OwnerName}); lc raids shows the party.";
    }

    #endregion

    #region Text

    /// <summary>
    /// The goods every node table shows.
    /// </summary>
    static readonly string[] Shown = [EconomyCatalog.Food, EconomyCatalog.Id("weapons"), EconomyCatalog.Id("armour")];

    /// <summary>
    /// <c>lc nodes [faction]</c>.
    /// </summary>
    static string Nodes(DebugView view, string? faction)
    {
        var nodes = faction is null ? view.Nodes : view.HeldBy(faction);
        if (nodes.Count == 0) return $"No node is held by \"{faction}\".";

        var text = new StringBuilder(Clock(view)).AppendLine();
        text.AppendLine($"{"Node",-24} {"Holder",-22} {"State",-9} {"Food",7} {"Weapons",7} {"Armour",7} {"Working",8} {"People",7}");
        foreach (var n in nodes.OrderBy(n => n.OwnerName, StringComparer.Ordinal).ThenBy(n => n.Info.Name, StringComparer.Ordinal))
        {
            var amounts = Shown.Select(g => n.Home == n.Info.Id ? $"{n.Goods.GetValueOrDefault(g),7:0}" : $"{"estate",7}");
            var working = $"{n.Facilities.Count(f => f.State == FacilityState.Working)}/{n.Facilities.Count}";
            text.AppendLine($"{Cut(n.Info.Name, 24),-24} {Cut(n.OwnerName, 22),-22} {State(n),-9} {string.Join(' ', amounts)} {working,8} {n.Ready,7}");
        }

        return text.ToString().TrimEnd();
    }

    /// <summary>
    /// <c>lc node [name]</c>.
    /// </summary>
    static string Node(DebugView view, string text, Vector3 target)
    {
        if (view.Node(text, target) is not { } n) return $"No single node matches \"{text}\".";

        var lines = new List<string>
        {
            Clock(view),
            $"{n.Info.Name} ({n.Info.Id}): {n.Info.Kind}, {State(n)}, held by {n.OwnerName} (factor {n.OwnerFactor:0.00}). "
                + $"Slots {n.Facilities.Count}/{n.Slots}.",
        };
        if (n.Home != n.Info.Id) lines.Add($"Estate of {NameOf(view, n.Home)}: its goods are that node's stock.");
        else if (n.Parent is not null) lines.Add($"Estate of {NameOf(view, n.Parent)}, cut off: keeps its own stock.");

        lines.Add($"Stock: {Stock(view, n.Goods, int.MaxValue)} (worth {Worth(view, n.Goods):N0} cats).");
        lines.Add(n.Deposits.Count == 0 ? "Deposits: none." : $"Deposits: {string.Join(", ", n.Deposits.Select(d => $"{GoodName(view, d.Good)} {d.PerDay:0.#}/day"))}.");
        lines.Add(n.Facilities.Count == 0 ? "Facilities: none." : "Facilities:");
        lines.AddRange(n.Facilities.Select(Facility));
        lines.Add($"People: {n.Ready} ready, {n.KnockedOut} knocked out, {n.Points:N0} points.");
        return string.Join('\n', lines);
    }

    /// <summary>
    /// <c>lc faction &lt;name&gt;</c>: its nodes, the stock of the nodes that keep their own, people and factor.
    /// </summary>
    static string Faction(DebugView view, string faction)
    {
        var nodes = view.HeldBy(faction);
        if (nodes.Count == 0) return $"No node is held by \"{faction}\".";

        var stock = nodes
            .Where(n => n.Home == n.Info.Id)
            .SelectMany(n => n.Goods)
            .GroupBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Sum(e => e.Value), StringComparer.Ordinal);
        var first = nodes[0];
        return string.Join('\n',
            Clock(view),
            $"{first.OwnerName}: {nodes.Count} nodes, factor {first.OwnerFactor:0.00}.",
            $"Nodes: {string.Join(", ", nodes.Select(n => n.Info.Name).Order(StringComparer.Ordinal))}.",
            $"Stock: {Stock(view, stock, int.MaxValue)} (worth {Worth(view, stock):N0} cats).",
            $"Facilities: {nodes.Sum(n => n.Facilities.Count(f => f.State == FacilityState.Working))} working of {nodes.Sum(n => n.Facilities.Count)}.",
            $"People: {nodes.Sum(n => n.Ready)} ready, {nodes.Sum(n => n.KnockedOut)} knocked out, {nodes.Sum(n => n.Points):N0} points.");
    }

    /// <summary>
    /// <c>lc goods</c>.
    /// </summary>
    static string Goods(DebugView view) =>
        string.Join('\n', view.Goods.Select(g => $"{g.Name,-12} {g.Tier,-9} {g.Cats,6:0.#} cats   {g.Id}"));

    /// <summary>
    /// One facility's line.
    /// </summary>
    static string Facility(FacilityInfo f)
    {
        string state = f.Neglected ? $"{f.State}, neglected" : f.State.ToString();
        string type = f.Type.StartsWith("vanilla:", StringComparison.Ordinal) ? f.Type["vanilla:".Length..] : f.Type;
        return $"  #{f.Id} {type}: {state}, workers {f.WorkersReady}/{f.Workers}, made {f.MadeToday:0.#} today";
    }

    /// <summary>
    /// The day and hour, and how far the debug advance ran ahead of the world.
    /// </summary>
    internal static string Clock(DebugView view) =>
        $"Day {view.Hour / 24}, hour {view.Hour % 24}" + (view.Ahead > 0 ? $" (economy {view.Ahead / 24} days ahead of the world)." : ".");

    /// <summary>
    /// The node's state, penalized marked.
    /// </summary>
    static string State(DebugNode n) => n.Penalized ? $"{n.Info.State}*" : n.Info.State.ToString();

    /// <summary>
    /// The largest <paramref name="count"/> amounts of a stock, by name.
    /// </summary>
    static string Stock(DebugView view, IReadOnlyDictionary<string, double> goods, int count)
    {
        var held = goods.Where(g => g.Value >= 0.05).OrderByDescending(g => g.Value).Take(count).ToList();
        return held.Count == 0 ? "no goods" : string.Join(", ", held.Select(g => $"{GoodName(view, g.Key)} {g.Value:0.#}"));
    }

    /// <summary>
    /// A stock's worth at catalogue prices.
    /// </summary>
    static double Worth(DebugView view, IReadOnlyDictionary<string, double> goods) =>
        goods.Sum(g => g.Value * (view.Goods.FirstOrDefault(t => t.Id == g.Key)?.Cats ?? 0));

    /// <summary>
    /// A good's name.
    /// </summary>
    internal static string GoodName(DebugView view, string id) => view.Goods.FirstOrDefault(g => g.Id == id)?.Name ?? id;

    /// <summary>
    /// A node's name.
    /// </summary>
    static string NameOf(DebugView view, string id) => view.Nodes.FirstOrDefault(n => n.Info.Id == id)?.Info.Name ?? id;

    /// <summary>
    /// <paramref name="text"/> cut to <paramref name="width"/> characters.
    /// </summary>
    internal static string Cut(string text, int width) => text.Length <= width ? text : text[..(width - 1)] + "~";

    #endregion
}
