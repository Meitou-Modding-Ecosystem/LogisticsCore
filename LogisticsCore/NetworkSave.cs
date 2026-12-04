using System.Text.Json;
using System.Text.Json.Nodes;

namespace Logistics.Core;

/// <summary>
/// The network's save sidecar (docs/logistics-core.md "Save"): JSON with a schema version, the clock, each node's holder, state, penalty and
/// stocked people, the next person id, and the queued events. A saved node the world lacks (its mod is gone) is kept verbatim, people included, and
/// written again; a saved holder that is no longer allowed (the dependent that allowed it is gone) reverts to the node's seeded holder, logged.
/// A schema 1 save (before squad stock) keeps the stock as seeded.
/// </summary>
public static class NetworkSave
{
    /// <summary>
    /// The schema this build writes; a newer one is refused (the network starts as seeded, logged).
    /// </summary>
    public const int Schema = 2;

    /// <summary>
    /// How events are written.
    /// </summary>
    static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    /// <summary>
    /// Writes <paramref name="network"/> (and the nodes kept from the save it was loaded from) to <paramref name="stream"/>.
    /// </summary>
    public static void Write(LogisticsNetwork network, IReadOnlyList<JsonObject> kept, Stream stream)
    {
        var people = network.Squads.All.ToLookup(p => p.Node, StringComparer.Ordinal);
        var nodes = new JsonArray();
        foreach (var node in network.All) nodes.Add(NodeJson(node, people[node.Seed.Id]));
        foreach (var k in kept) nodes.Add(k.DeepClone());

        var root = new JsonObject
        {
            ["schema"] = Schema,
            ["hour"] = network.Hour,
            ["nextPerson"] = network.Squads.NextId,
            ["nodes"] = nodes,
            ["events"] = JsonSerializer.SerializeToNode(network.Pending.ToArray(), Options),
        };
        using var writer = new Utf8JsonWriter(stream);
        root.WriteTo(writer);
    }

    /// <summary>
    /// One node's saved state.
    /// </summary>
    static JsonObject NodeJson(LogisticsNetwork.NodeRecord node, IEnumerable<SquadStock.Person> people) => new()
    {
        ["id"] = node.Seed.Id,
        ["owner"] = node.Owner,
        ["state"] = node.State.ToString(),
        ["penaltyUntil"] = node.PenaltyUntil,
        ["people"] = new JsonArray([.. people.Select(PersonJson)]),
    };

    /// <summary>
    /// One stocked person's saved state.
    /// </summary>
    static JsonNode PersonJson(SquadStock.Person p) => new JsonObject
    {
        ["id"] = p.Id,
        ["type"] = p.Type,
        ["faction"] = p.Faction,
        ["tier"] = p.Tier.ToString(),
        ["recoversAt"] = p.RecoversAt,
    };

    /// <summary>
    /// Reads a save into <paramref name="network"/>; returns the saved nodes the network lacks, to keep. Bad entries are logged and skipped.
    /// </summary>
    public static List<JsonObject> Read(LogisticsNetwork network, Stream stream, Action<string> log)
    {
        var root = JsonNode.Parse(stream)?.AsObject() ?? throw new InvalidDataException("Empty logistics save.");
        int schema = root["schema"]?.GetValue<int>() ?? 0;
        if (schema is < 1 or > Schema)
        {
            log($"save schema {schema} is not one this build reads (1 to {Schema}): the network starts as seeded");
            return [];
        }

        network.SetHour(root["hour"]?.GetValue<long>() ?? network.Hour);
        bool hasStock = schema >= 2;
        if (hasStock) network.Squads.Clear(root["nextPerson"]?.GetValue<long>() ?? 1);
        var kept = ReadNodes(network, root["nodes"]?.AsArray() ?? [], hasStock, log);
        if (root["events"] is { } events) network.Requeue(events.Deserialize<LogisticsEvent[]>(Options) ?? []);
        return kept;
    }

    /// <summary>
    /// Restores each saved node the network has; returns the others.
    /// </summary>
    static List<JsonObject> ReadNodes(LogisticsNetwork network, JsonArray nodes, bool hasStock, Action<string> log)
    {
        var kept = new List<JsonObject>();
        foreach (var entry in nodes.OfType<JsonObject>())
        {
            string? id = entry["id"]?.GetValue<string>();
            if (id is null) continue;

            if (!network.TryGet(id, out var node))
            {
                kept.Add((JsonObject)entry.DeepClone());
                continue;
            }

            Restore(node, entry, log);
            if (hasStock) RestorePeople(network.Squads, id, entry["people"]?.AsArray() ?? [], log);
        }

        return kept;
    }

    /// <summary>
    /// Puts one saved node's holder, state and penalty back.
    /// </summary>
    static void Restore(LogisticsNetwork.NodeRecord node, JsonObject entry, Action<string> log)
    {
        string? owner = entry["owner"]?.GetValue<string>();
        if (owner is not null && !node.Allowed.Contains(owner, StringComparer.Ordinal))
        {
            log($"{node.Seed.Id}: saved holder {owner} is no longer allowed, back to {node.Seed.Owner ?? "no one"}");
            owner = node.Seed.Owner;
        }

        node.Owner = owner;
        node.State = Enum.TryParse<NodeState>(entry["state"]?.GetValue<string>(), out var state) ? state : NodeState.Standing;
        node.PenaltyUntil = entry["penaltyUntil"]?.GetValue<long>();
    }

    /// <summary>
    /// Puts one node's saved people back. One of a squad type the world lacks, or with a bad or repeated id, is dropped, logged.
    /// </summary>
    static void RestorePeople(SquadStock stock, string nodeId, JsonArray people, Action<string> log)
    {
        foreach (var p in people.OfType<JsonObject>())
        {
            long id = p["id"]?.GetValue<long>() ?? 0;
            string type = p["type"]?.GetValue<string>() ?? "";
            if (stock.Catalog.Find(type) is null)
            {
                log($"{nodeId}: stocked person {id} of {type} dropped: this world has no such squad type");
                continue;
            }

            var tier = Enum.TryParse<Tier>(p["tier"]?.GetValue<string>(), out var t) ? t : Tier.Recruit;
            if (!stock.Restore(id, nodeId, type, p["faction"]?.GetValue<string>(), tier, p["recoversAt"]?.GetValue<long>()))
                log($"{nodeId}: stocked person {id} dropped: bad or repeated id");
        }
    }
}
