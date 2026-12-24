using System.Text.Json;
using System.Text.Json.Nodes;

namespace Logistics.Core;

/// <summary>
/// The network's save sidecar (docs/logistics-core.md "Save"): JSON with a schema version, the clock (and how far the debug tools ran it ahead),
/// each node's holder, state, penalty, stocked people, goods, whether it is cut off from its parent and facilities, the next person and facility ids, the economy's last day, and the
/// queued events. A saved node the world lacks (its mod is gone) is kept verbatim, people and facilities included, and written again; a node the save
/// lacks (its mod is new) gets its seeded garrison and facilities; a saved holder that is no longer allowed (the
/// dependent that allowed it is gone) reverts to the node's seeded holder, logged. A schema 1 save (before squad stock)
/// keeps the stock as seeded; a schema 1 or 2 save (before the economy) keeps the economy as seeded.
/// </summary>
public static class NetworkSave
{
    /// <summary>
    /// The schema this build writes; a newer one is refused (the network starts as seeded, logged).
    /// </summary>
    public const int Schema = 3;

    /// <summary>
    /// How events are written.
    /// </summary>
    static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    /// <summary>
    /// Writes <paramref name="network"/> (and the nodes kept from the save it was loaded from) to <paramref name="stream"/>.
    /// </summary>
    public static void Write(LogisticsNetwork network, IReadOnlyList<JsonObject> kept, Stream stream) => Write(network, kept, stream, null);

    /// <summary>
    /// Writes <paramref name="network"/> as above, with the trade policy's state (<see cref="Policy.PolicyDriver.Write"/>) when it runs.
    /// </summary>
    public static void Write(LogisticsNetwork network, IReadOnlyList<JsonObject> kept, Stream stream, JsonObject? policy)
    {
        var people = network.Squads.All.ToLookup(p => p.Node, StringComparer.Ordinal);
        var nodes = new JsonArray();
        var facilities = network.Economy.All.ToLookup(f => f.Node, StringComparer.Ordinal);
        foreach (var node in network.All) nodes.Add(NodeJson(network.Economy, node, people[node.Seed.Id], facilities[node.Seed.Id]));
        foreach (var k in kept) nodes.Add(k.DeepClone());

        var root = new JsonObject
        {
            ["schema"] = Schema,
            ["hour"] = network.Hour,
            ["ahead"] = network.Ahead,
            ["nextPerson"] = network.Squads.NextId,
            ["nextFacility"] = network.Economy.NextFacilityId,
            ["lastDay"] = network.Economy.LastDay,
            ["nodes"] = nodes,
            ["events"] = JsonSerializer.SerializeToNode(network.Pending.ToArray(), Options),
        };
        if (policy is not null) root["policy"] = policy.DeepClone();
        using var writer = new Utf8JsonWriter(stream);
        root.WriteTo(writer);
    }

    /// <summary>
    /// One node's saved state.
    /// </summary>
    static JsonObject NodeJson(Economy economy, LogisticsNetwork.NodeRecord node, IEnumerable<SquadStock.Person> people,
        IEnumerable<Economy.Facility> facilities) => new()
    {
        ["id"] = node.Seed.Id,
        ["owner"] = node.Owner,
        ["state"] = node.State.ToString(),
        ["penaltyUntil"] = node.PenaltyUntil,
        ["people"] = new JsonArray([.. people.Select(PersonJson)]),
        ["goods"] = new JsonObject(economy.OwnGoods(node.Seed.Id).Select(g => KeyValuePair.Create(g.Key, (JsonNode?)g.Value))),
        ["cutOff"] = economy.IsCutOff(node.Seed.Id),
        ["facilities"] = new JsonArray([.. facilities.Select(FacilityJson)]),
    };

    /// <summary>
    /// One facility's saved state.
    /// </summary>
    static JsonNode FacilityJson(Economy.Facility f) => new JsonObject
    {
        ["id"] = f.Id,
        ["type"] = f.Type,
        ["state"] = f.State.ToString(),
        ["readyAt"] = f.ReadyAt,
        ["convertingTo"] = f.ConvertingTo,
        ["neglected"] = f.Neglected,
        ["madeToday"] = f.MadeToday,
        ["workers"] = new JsonArray([.. f.Workers.Select(w => (JsonNode)new JsonObject { ["outUntil"] = w.OutUntil, ["dead"] = w.Dead })]),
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
    public static List<JsonObject> Read(LogisticsNetwork network, Stream stream, Action<string> log) => Read(network, stream, log, out _);

    /// <summary>
    /// Reads as above, handing back the trade policy's saved state (null when the save has none).
    /// </summary>
    public static List<JsonObject> Read(LogisticsNetwork network, Stream stream, Action<string> log, out JsonObject? policy)
    {
        policy = null;
        var root = JsonNode.Parse(stream)?.AsObject() ?? throw new InvalidDataException("Empty logistics save.");
        int schema = root["schema"]?.GetValue<int>() ?? 0;
        if (schema is < 1 or > Schema)
        {
            log($"save schema {schema} is not one this build reads (1 to {Schema}): the network starts as seeded");
            return [];
        }

        network.SetHour(root["hour"]?.GetValue<long>() ?? network.Hour);
        network.Ahead = root["ahead"]?.GetValue<long>() ?? 0;
        bool hasStock = schema >= 2, hasEconomy = schema >= 3;
        if (hasStock) network.Squads.Clear(root["nextPerson"]?.GetValue<long>() ?? 1);
        if (hasEconomy) network.Economy.Clear(root["nextFacility"]?.GetValue<long>() ?? 1, root["lastDay"]?.GetValue<long>() ?? network.Hour / 24);
        var kept = ReadNodes(network, root["nodes"]?.AsArray() ?? [], hasStock, hasEconomy, log);
        policy = root["policy"]?.DeepClone().AsObject();
        if (root["events"] is { } events) network.Requeue(events.Deserialize<LogisticsEvent[]>(Options) ?? []);
        return kept;
    }

    /// <summary>
    /// Restores each saved node the network has; returns the others.
    /// </summary>
    static List<JsonObject> ReadNodes(LogisticsNetwork network, JsonArray nodes, bool hasStock, bool hasEconomy, Action<string> log)
    {
        var kept = new List<JsonObject>();
        var saved = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in nodes.OfType<JsonObject>())
        {
            string? id = entry["id"]?.GetValue<string>();
            if (id is null) continue;

            if (!network.TryGet(id, out var node))
            {
                kept.Add((JsonObject)entry.DeepClone());
                continue;
            }

            saved.Add(id);

            Restore(node, entry, log);
            if (hasStock) RestorePeople(network.Squads, id, entry["people"]?.AsArray() ?? [], log);
            if (!hasEconomy) continue;

            network.Economy.CutOff(id, entry["cutOff"]?.GetValue<bool>() ?? false);
            RestoreGoods(network.Economy, id, entry["goods"] as JsonObject ?? [], log);
            RestoreFacilities(network.Economy, id, entry["facilities"]?.AsArray() ?? [], log);
        }

        Reseed(network, saved, hasStock, hasEconomy);
        network.Economy.Rehome();
        return kept;
    }

    /// <summary>
    /// Seeds the nodes the save lacks (their mod is new) as a new game would: their garrisons and facilities, with ids after the saved ones.
    /// </summary>
    static void Reseed(LogisticsNetwork network, HashSet<string> saved, bool hasStock, bool hasEconomy)
    {
        foreach (var node in network.All.Where(n => !saved.Contains(n.Seed.Id)))
        {
            string id = node.Seed.Id;
            if (hasStock) network.Squads.Seed(network.Garrisons.Where(g => g.NodeId == id));
            if (hasEconomy) network.Economy.Reseed(id);
        }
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

    /// <summary>
    /// Puts one node's saved goods back. A good the world lacks is dropped, logged.
    /// </summary>
    static void RestoreGoods(Economy economy, string nodeId, JsonObject goods, Action<string> log)
    {
        foreach (var (good, amount) in goods)
        {
            if (economy.Catalog.Good(good) is null) log($"{nodeId}: stocked {good} dropped: this world has no such good");
            else economy.RestoreGoods(nodeId, good, amount?.GetValue<double>() ?? 0);
        }
    }

    /// <summary>
    /// Puts one node's saved facilities back. One of a type the world lacks, or with a bad or repeated id, is dropped, logged.
    /// </summary>
    static void RestoreFacilities(Economy economy, string nodeId, JsonArray facilities, Action<string> log)
    {
        foreach (var f in facilities.OfType<JsonObject>())
        {
            long id = f["id"]?.GetValue<long>() ?? 0;
            string type = f["type"]?.GetValue<string>() ?? "";
            if (economy.Catalog.Facility(type) is null)
            {
                log($"{nodeId}: facility {id} of {type} dropped: this world has no such facility type");
                continue;
            }

            var state = Enum.TryParse<FacilityState>(f["state"]?.GetValue<string>(), out var s) ? s : FacilityState.Working;
            if (economy.RestoreFacility(id, nodeId, type, state) is not { } facility)
            {
                log($"{nodeId}: facility {id} dropped: bad or repeated id");
                continue;
            }

            RestoreFacility(facility, f, economy, log);
        }
    }

    /// <summary>
    /// Puts a restored facility's job, upkeep, output and workers back. A conversion to a type the world lacks finishes as the old type.
    /// </summary>
    static void RestoreFacility(Economy.Facility facility, JsonObject f, Economy economy, Action<string> log)
    {
        facility.ReadyAt = f["readyAt"]?.GetValue<long>();
        facility.ConvertingTo = f["convertingTo"]?.GetValue<string>();
        if (facility.ConvertingTo is { } to && economy.Catalog.Facility(to) is null)
        {
            log($"{facility.Node}: facility {facility.Id}'s conversion to {to} dropped: this world has no such facility type");
            facility.ConvertingTo = null;
        }

        facility.Neglected = f["neglected"]?.GetValue<bool>() ?? false;
        facility.MadeToday = f["madeToday"]?.GetValue<double>() ?? 0;
        var workers = f["workers"]?.AsArray().OfType<JsonObject>().ToArray() ?? [];
        for (int i = 0; i < Math.Min(workers.Length, facility.Workers.Length); i++)
        {
            facility.Workers[i].OutUntil = workers[i]["outUntil"]?.GetValue<long>();
            facility.Workers[i].Dead = workers[i]["dead"]?.GetValue<bool>() ?? false;
        }
    }
}
