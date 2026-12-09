using System.Numerics;
using System.Text;
using Logistics.Core.Policy;

namespace Logistics.Core;

/// <summary>
/// The text of the trade policy's debug commands (<c>lc trade</c>, <c>lc raids</c>, <c>lc minors</c>, <c>lc squads</c>, <c>lc crime</c>), read from
/// <see cref="DebugView.Policy"/>.
/// </summary>
static class PolicyText
{
    /// <summary>
    /// What the commands say when the policy does not run.
    /// </summary>
    const string Off = "The trade and war simulation is off (setting \"Simulate trade and war\"), or has not started yet.";

    /// <summary>
    /// The most lines a list prints.
    /// </summary>
    const int MaxLines = 60;

    /// <summary>
    /// <c>lc trade [node]</c>: caravans on the road, those leaving or dropping at the node when one is named.
    /// </summary>
    public static string Caravans(DebugView view, string? text, Vector3 target)
    {
        if (view.Policy is not { } policy) return Off;

        var node = text is null ? null : view.Node(text, target);
        if (text is not null && node is null) return $"No single node matches \"{text}\".";

        var caravans = policy.Caravans
            .Where(c => node is null || c.From == node.Info.Id || c.Drops.Any(d => d.Node == node.Info.Id))
            .OrderBy(c => c.Drops.Min(d => d.Day))
            .ThenBy(c => c.Trip)
            .ToList();
        var lines = new StringBuilder($"Policy day {policy.Day}: {caravans.Count} caravans on the road")
            .AppendLine(node is null ? "." : $" to or from {node.Info.Name}.");
        foreach (var c in caravans.Take(MaxLines))
        {
            string from = c.From.Length == 0 ? "payment" : view.NodeName(c.From);
            var drops = c.Drops.Select(d => $"{LogisticsDebug.GoodName(view, d.Good)} {d.Amount:0.#} to {view.NodeName(d.Node)} day {d.Day}");
            lines.AppendLine($"  #{c.Trip} from {from}: {string.Join("; ", drops)}");
        }

        if (caravans.Count > MaxLines) lines.AppendLine($"  ... and {caravans.Count - MaxLines} more.");
        return lines.ToString().TrimEnd();
    }

    /// <summary>
    /// <c>lc raids [node]</c>: the raids of the last weeks and the parties on the road, those on the node when one is named.
    /// </summary>
    public static string Raids(DebugView view, string? text, Vector3 target)
    {
        if (view.Policy is not { } policy) return Off;

        var node = text is null ? null : view.Node(text, target);
        if (text is not null && node is null) return $"No single node matches \"{text}\".";

        string? id = node?.Info.Id;
        var raids = policy.Raids
            .Where(r => id is null || r.Node == id)
            .OrderByDescending(r => r.Day)
            .ToList();
        var parties = policy.Parties
            .Where(p => id is null || p.Target == id || p.Home == id)
            .OrderBy(p => p.Kind)
            .ThenBy(p => p.Id)
            .ToList();

        var lines = new StringBuilder($"Policy day {policy.Day}: {raids.Count} raids remembered, {parties.Count} parties on the road.").AppendLine();
        foreach (var r in raids.Take(MaxLines))
            lines.AppendLine($"  day {r.Day}: {view.NodeName(r.Node)} raided by {r.Points:N0} points{(r.Lost ? ", lost" : "")}");
        foreach (var p in parties.Take(MaxLines))
        {
            string headed = p.Target is null ? "on the road" : $"for {view.NodeName(p.Target)}";
            lines.AppendLine($"  #{p.Id} {p.Kind} of {Side(view, p.Side)} from {view.NodeName(p.Home)} {headed}, {p.Strength:N0} points");
        }

        return lines.ToString().TrimEnd();
    }

    /// <summary>
    /// <c>lc minors</c>.
    /// </summary>
    public static string Minors(DebugView view)
    {
        if (view.Policy is not { } policy) return Off;
        if (policy.Minors.Count == 0) return "No minor faction holds a node.";

        var lines = new StringBuilder($"Policy day {policy.Day}.").AppendLine();
        lines.AppendLine($"{"Minor",-24} {"Capital",-22} {"Food",7} {"Treasury",9} {"Weak",5} {"Guard",5} {"Bought",6}");
        foreach (var m in policy.Minors.OrderBy(m => m.Name, StringComparer.Ordinal))
        {
            lines.AppendLine($"{LogisticsDebug.Cut(m.Name, 24),-24} {LogisticsDebug.Cut(view.NodeName(m.Capital), 22),-22} {m.Food,7:0} "
                + $"{m.Treasury,9:N0} {m.Weak,5} {m.Guard,5} {m.Strong,6}");
        }

        return lines.ToString().TrimEnd();
    }

    /// <summary>
    /// <c>lc squads [faction]</c>: majors' levy and defence squads, of one faction when named.
    /// </summary>
    public static string Squads(DebugView view, string? faction)
    {
        if (view.Policy is not { } policy) return Off;

        var squads = policy.Squads
            .Where(s => faction is null || s.Faction.Equals(faction, StringComparison.OrdinalIgnoreCase)
                || view.FactionName(s.Faction).StartsWith(faction, StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => view.FactionName(s.Faction), StringComparer.Ordinal)
            .ThenBy(s => view.NodeName(s.Node), StringComparer.Ordinal)
            .ToList();
        if (squads.Count == 0) return faction is null ? "No major has a levy or defence squad." : $"No squad belongs to \"{faction}\".";

        var lines = new StringBuilder($"Policy day {policy.Day}: {squads.Count} squads, {squads.Sum(s => s.People)} people.").AppendLine();
        foreach (var s in squads.Take(MaxLines))
        {
            string kind = s.Role ?? "levy";
            string pay = (s.Free ? "free" : "paid") + (s.Shoddy ? ", shoddy gear" : "");
            lines.AppendLine($"  {view.FactionName(s.Faction)} at {view.NodeName(s.Node)}: {kind}, {pay}, {s.People} people");
        }

        if (squads.Count > MaxLines) lines.AppendLine($"  ... and {squads.Count - MaxLines} more.");
        return lines.ToString().TrimEnd();
    }

    /// <summary>
    /// <c>lc crime [node]</c>: the crime each node feels (bases and the towns a road from one), its defence, and the chance a passing weak caravan
    /// is taken at the town's next encounter; one node when named.
    /// </summary>
    public static string Crime(DebugView view, string? text, Vector3 target)
    {
        if (view.Policy is not { } policy) return Off;

        var node = text is null ? null : view.Node(text, target);
        if (text is not null && node is null) return $"No single node matches \"{text}\".";

        var rows = policy.Crime
            .Where(c => node is null || c.Node == node.Info.Id)
            .OrderByDescending(c => c.Pressure)
            .ToList();
        if (rows.Count == 0) return node is null ? "No node feels crime (no minor raider holds a base, or off-screen raids are off)." : $"{node.Info.Name} feels no crime.";

        var lines = new StringBuilder($"Policy day {policy.Day}.").AppendLine();
        lines.AppendLine($"{"Node",-24} {"Base",5} {"Stock",7} {"Crime",7} {"Defence",8} {"Taken",6}");
        foreach (var c in rows.Take(MaxLines))
        {
            double chance = c.Pressure / (c.Pressure + c.Defence);
            lines.AppendLine($"{LogisticsDebug.Cut(view.NodeName(c.Node), 24),-24} {(c.Base ? "yes" : ""),5} {c.Stock,7:N0} {c.Pressure,7:N0} "
                + $"{c.Defence,8:N0} {chance * 100,5:0}%");
        }

        return lines.ToString().TrimEnd();
    }

    /// <summary>
    /// A party's side: the faction's name, or the player.
    /// </summary>
    static string Side(DebugView view, string side) => side == TradeRun.PlayerSide ? "the player" : view.FactionName(side);
}
