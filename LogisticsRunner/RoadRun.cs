using Logistics.Core;
using Meitou.Simulation;

namespace Logistics.Runner;

/// <summary>
/// What a party on the road is out to do.
/// </summary>
public enum PartyKind
{
    /// <summary>
    /// A major's war band marching on an enemy node.
    /// </summary>
    Band,

    /// <summary>
    /// A minor raider faction's raid.
    /// </summary>
    Raider,

    /// <summary>
    /// A minor faction the player paid to raid a node's stores and workers.
    /// </summary>
    Contractor,

    /// <summary>
    /// A minor faction the player paid to wreck one facility; it keeps what it salvages, the stores are untouched.
    /// </summary>
    Saboteur,

    /// <summary>
    /// A minor faction the player paid to walk one road for days: every caravan of the target faction on it has to fight to pass.
    /// </summary>
    Blockader,

    /// <summary>
    /// The player's own squad holding a road.
    /// </summary>
    Ambusher,

    /// <summary>
    /// A minor faction's squad the player paid to kill a starving town's leader and retinue, which flips the town.
    /// </summary>
    Assassin,
}

/// <summary>
/// The roads day by day: caravans and parties travel edge by edge, and a hostile party that meets a caravan fights it. A caravan can't be attacked
/// by its source or destination faction (between two hostile factions it is smuggling, and still safe from both). A caravan taken never arrives;
/// a caravan that wins goes on and the party is beaten. Moving parties meet what comes the other way on the same road the same day; a party that
/// holds a road meets everything on it. A town the player raids in person (it is loaded) takes in no caravan and lets none through that day.
/// </summary>
public sealed class Roads
{
    #region Strengths

    /// <summary>
    /// The guard squad of each major's caravans, by faction name: a base-game squad template (record id); others use the Traders Guild caravan.
    /// </summary>
    static readonly Dictionary<string, string> CaravanTemplates = new(StringComparer.Ordinal)
    {
        ["Western Hive"] = "vanilla:47188-Dialogue.mod",
        ["Slave Traders"] = "vanilla:3387-gamedata.base",
        ["The Holy Nation"] = "vanilla:43970-rebirth.mod",
    };

    /// <summary>
    /// The Traders Guild caravan (base game), the guard of every other caravan.
    /// </summary>
    const string TradersCaravan = "vanilla:1161-gamedata.base";

    /// <summary>
    /// The squad each minor faction raids with, by faction name (base-game templates); others raid with <see cref="RaidFallback"/> points.
    /// </summary>
    static readonly Dictionary<string, string> RaidTemplates = new(StringComparer.Ordinal)
    {
        ["Reavers"] = "vanilla:reaver patrol",
        ["Skin Bandits"] = "vanilla:skin bandit patrol",
        ["Skeleton Bandits"] = "vanilla:Skeleton bandits patrol",
        ["Rebel Farmers"] = "vanilla:UC farmer raider nest",
        ["Berserkers"] = "vanilla:Berserker squad",
        ["Flotsam Ninjas"] = "vanilla:flotsam patrol",
        ["Anti-Slavers"] = "vanilla:Anti slaver patrol",
        ["Southern Hive"] = "vanilla:south hive patrol",
        ["Cannibal Hunters"] = "vanilla:cannibal hunter patrol",
        ["United Heroes League"] = "vanilla:UC racists patrol",
    };

    /// <summary>
    /// Points of a raid squad of a faction with no template in <see cref="RaidTemplates"/>, and of a caravan whose template is missing.
    /// </summary>
    public const double RaidFallback = 4_000, CaravanFallback = 8_000;

    /// <summary>
    /// Points of the player's own squad: nine Traders Guild caravans' worth, so it takes one at about 90%.
    /// </summary>
    public const double PlayerStrength = 75_000;

    /// <summary>
    /// The chance the stronger side wins: its share of both sides' points.
    /// </summary>
    public static double WinChance(double attacker, double defender) => attacker + defender <= 0 ? 0.5 : attacker / (attacker + defender);

    /// <summary>
    /// Points of one squad of a type: heads times points per head at its base tier.
    /// </summary>
    static double SquadPoints(SquadType type) => SquadStock.HeadsOf(type) * type.Worth(type.BaseTier);

    /// <summary>
    /// A caravan's guard points, by the sending faction.
    /// </summary>
    double CaravanStrength(string faction)
    {
        string template = CaravanTemplates.GetValueOrDefault(_run.Name(faction), TradersCaravan);
        return _run.Network.Squads.Catalog.Find(template) is { } t ? SquadPoints(t) : CaravanFallback;
    }

    /// <summary>
    /// The points a minor faction raids with: its raid template, else the first type of the faction named like it, else
    /// <see cref="RaidFallback"/>.
    /// </summary>
    internal double RaidStrength(string faction)
    {
        var catalog = _run.Network.Squads.Catalog;
        if (RaidTemplates.TryGetValue(_run.Name(faction), out string? name)
            && catalog.All.FirstOrDefault(t => t.Faction == faction && "vanilla:" + t.Name == name) is { } type)
            return SquadPoints(type);
        return RaidFallback;
    }

    /// <summary>
    /// The points of a minor faction's strongest squad (what it sends to kill a town's leader).
    /// </summary>
    internal double BestSquad(string faction) =>
        _run.Network.Squads.Catalog.All.Where(t => t.Faction == faction).Select(SquadPoints).DefaultIfEmpty(RaidFallback).Max();

    /// <summary>
    /// The points of a town's leader and retinue: its strongest garrison squad, which respawns for free each day.
    /// </summary>
    internal double LeaderStrength(string node)
    {
        var catalog = _run.Network.Squads.Catalog;
        return _run.Network.Squads.People(node)
            .Select(p => p.SquadType)
            .Distinct()
            .Select(catalog.Find)
            .OfType<SquadType>()
            .Select(SquadPoints)
            .DefaultIfEmpty(RaidFallback)
            .Max();
    }

    #endregion

    #region Parties

    /// <summary>
    /// One party on the road.
    /// </summary>
    internal sealed class Party
    {
        /// <summary>
        /// Its id, in the order parties set out.
        /// </summary>
        public long Id;

        /// <summary>
        /// What it is out to do.
        /// </summary>
        public PartyKind Kind;

        /// <summary>
        /// The faction it fights for (a major, a minor, or the player).
        /// </summary>
        public string Side = "";

        /// <summary>
        /// Its points.
        /// </summary>
        public double Strength;

        /// <summary>
        /// The faction it is paid or sent against; null for a band or raider, which fights whoever it is hostile to.
        /// </summary>
        public string? Against;

        /// <summary>
        /// The node it marches on; null for a party holding a road.
        /// </summary>
        public string? Target;

        /// <summary>
        /// Where it set out from (a band's muster).
        /// </summary>
        public string Home = "";

        /// <summary>
        /// The roads it walks, by day, with the way it faces (+1 towards the road's second end, -1 back, 0 holding it).
        /// </summary>
        public List<(int Day, (string, string) Road, int Way)> Legs = [];

        /// <summary>
        /// The day it reaches <see cref="Target"/>, or the last day it holds its road.
        /// </summary>
        public int Until;

        /// <summary>
        /// A band's levies, lost with it.
        /// </summary>
        public List<long> Levies = [];

        /// <summary>
        /// Whether it is still on the road.
        /// </summary>
        public bool Alive = true;
    }

    /// <summary>
    /// One caravan on the road.
    /// </summary>
    sealed class Caravan
    {
        /// <summary>
        /// The trip it carries.
        /// </summary>
        public long Trip;

        /// <summary>
        /// The sending faction.
        /// </summary>
        public string Source = "";

        /// <summary>
        /// The factions that can't attack it: its source and every destination's holder.
        /// </summary>
        public HashSet<string> Protected = new(StringComparer.Ordinal);

        /// <summary>
        /// The factions it delivers to.
        /// </summary>
        public HashSet<string> Buyers = new(StringComparer.Ordinal);

        /// <summary>
        /// Its guard points.
        /// </summary>
        public double Strength;

        /// <summary>
        /// The roads it walks, by day, with the way it faces.
        /// </summary>
        public List<(int Day, (string, string) Road, int Way)> Legs = [];
    }

    /// <summary>
    /// The trade run whose roads these are.
    /// </summary>
    readonly TradeRun _run;

    /// <summary>
    /// The raid run that sends the parties and judges their arrivals.
    /// </summary>
    readonly RaidRun _raids;

    /// <summary>
    /// Parties on the road.
    /// </summary>
    readonly List<Party> _parties = [];

    /// <summary>
    /// Caravans on the road, by trip.
    /// </summary>
    readonly Dictionary<long, Caravan> _caravans = [];

    /// <summary>
    /// Nodes being raided, with the day.
    /// </summary>
    readonly Dictionary<string, int> _raided = new(StringComparer.Ordinal);

    /// <summary>
    /// The last party id.
    /// </summary>
    long _lastParty;

    /// <summary>
    /// The roads of <paramref name="run"/>, raided by <paramref name="raids"/>.
    /// </summary>
    internal Roads(TradeRun run, RaidRun raids)
    {
        _run = run;
        _raids = raids;
    }

    /// <summary>
    /// The parties on the road now.
    /// </summary>
    internal IEnumerable<Party> Parties => _parties.Where(p => p.Alive);

    /// <summary>
    /// Sends a party from <paramref name="from"/> to <paramref name="target"/>, setting out the next day.
    /// </summary>
    internal Party March(PartyKind kind, string side, double strength, string from, string target, int day, string? against = null)
    {
        var path = _run.Path(from, target);
        var party = new Party { Id = ++_lastParty, Kind = kind, Side = side, Strength = strength, Target = target, Home = from, Against = against };
        party.Until = Walk(party.Legs, path, day + 1);
        _parties.Add(party);
        return party;
    }

    /// <summary>
    /// Posts a party on a road from tomorrow for <paramref name="days"/> days, against <paramref name="against"/>.
    /// </summary>
    internal Party Hold(PartyKind kind, string side, double strength, (string, string) road, int day, int days, string against)
    {
        var party = new Party { Id = ++_lastParty, Kind = kind, Side = side, Strength = strength, Against = against, Home = road.Item1 };
        for (int d = day + 1; d <= day + days; d++) party.Legs.Add((d, road, 0));
        party.Until = day + days;
        _parties.Add(party);
        return party;
    }

    /// <summary>
    /// Puts a caravan on the road for a trip from <paramref name="from"/> to <paramref name="to"/>, or adds a stop to it.
    /// </summary>
    internal void Dispatch(long trip, string from, string to, int relation, int day, int offset)
    {
        if (!_caravans.TryGetValue(trip, out var caravan))
        {
            string source = _run.Owner(from)!;
            _caravans[trip] = caravan = new Caravan { Trip = trip, Source = source, Strength = CaravanStrength(source) };
            caravan.Protected.Add(source);
        }

        string buyer = _run.Owner(to)!;
        caravan.Protected.Add(buyer);
        caravan.Buyers.Add(buyer);
        var path = relation == 3 && _run.HubFor(from, to) is { } hub ? [.. _run.Path(from, hub), .. _run.Path(hub, to).Skip(1)] : _run.Path(from, to);
        var legs = new List<(int Day, (string, string) Road, int Way)>();
        Walk(legs, path, day + 1 + offset);
        caravan.Legs.AddRange(legs.Where(l => !caravan.Legs.Contains(l)));
    }

    /// <summary>
    /// Lays a walk along <paramref name="path"/> setting out on <paramref name="start"/> into <paramref name="legs"/>; returns the day it ends.
    /// </summary>
    int Walk(List<(int Day, (string, string) Road, int Way)> legs, List<string> path, int start)
    {
        double at = 0;
        for (int i = 0; i + 1 < path.Count; i++)
        {
            double length = Math.Max(1, _run.Cost(path[i], path[i + 1]));
            int first = (int)(at / TradeRun.UnitsPerDay), last = (int)((at + length - 1) / TradeRun.UnitsPerDay);
            int way = string.CompareOrdinal(path[i], path[i + 1]) < 0 ? 1 : -1;
            for (int d = first; d <= last; d++) legs.Add((start + d, Road(path[i], path[i + 1]), way));
            at += length;
        }

        return start + Math.Max(0, (int)Math.Ceiling(at / TradeRun.UnitsPerDay) - 1);
    }

    /// <summary>
    /// A road as its two ends in order.
    /// </summary>
    static (string, string) Road(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? (a, b) : (b, a);

    #endregion

    #region Day

    /// <summary>
    /// The day on the road, before goods arrive: parties arrive and raid, then every party meets the caravans on its roads.
    /// </summary>
    internal void Move(int day)
    {
        foreach (var party in _parties.Where(p => p.Alive && p.Target is not null && p.Until == day).ToList()) Arrive(party, day);
        foreach (var party in _parties.Where(p => p.Alive && p.Legs.Any(l => l.Day == day)).OrderBy(p => p.Id).ToList()) Meet(party, day);
        StopAtRaids(day);

        foreach (var p in _parties.Where(p => p.Alive && p.Until <= day)) p.Alive = false;
        _parties.RemoveAll(p => !p.Alive);
        foreach (long trip in _caravans.Where(c => c.Value.Legs.All(l => l.Day <= day)).Select(c => c.Key).ToList()) _caravans.Remove(trip);
    }

    /// <summary>
    /// Whether a node is being raided today.
    /// </summary>
    internal bool Raided(string node, int day) => _raided.TryGetValue(node, out int at) && at == day;

    /// <summary>
    /// Marks a node as raided today: no caravan gets in or through.
    /// </summary>
    internal void MarkRaided(string node, int day) => _raided[node] = day;

    /// <summary>
    /// A party reaches its target and the raid run judges what it does there.
    /// </summary>
    void Arrive(Party party, int day)
    {
        _raids.Arrived(party, day);
        party.Alive = false;
    }

    /// <summary>
    /// A party meets the caravans on its roads today; a moving party fights the first one it is hostile to, a party holding a road fights all.
    /// </summary>
    void Meet(Party party, int day)
    {
        var roads = party.Legs.Where(l => l.Day == day).ToList();
        foreach (var caravan in _caravans.Values.OrderBy(c => c.Trip).ToList())
        {
            if (!party.Alive) return;
            if (!Hostile(party, caravan) || !caravan.Legs.Any(c => c.Day == day && roads.Any(r => Meets(r, c)))) continue;

            Fight(party, caravan, day);
            if (party.Kind is not (PartyKind.Blockader or PartyKind.Ambusher)) return;
        }
    }

    /// <summary>
    /// Whether two legs on the same day meet: the same road, and one holds it or they face each other.
    /// </summary>
    static bool Meets((int Day, (string, string) Road, int Way) party, (int Day, (string, string) Road, int Way) caravan) =>
        party.Road == caravan.Road && (party.Way == 0 || party.Way != caravan.Way);

    /// <summary>
    /// Whether a party attacks a caravan: never its source's or a destination's own; a paid party attacks the caravans of the faction it is paid
    /// against (sent by it or bound for it), a band those of an enemy at war, a minor raider those of a major it preys on.
    /// </summary>
    bool Hostile(Party party, Caravan caravan)
    {
        if (caravan.Protected.Contains(party.Side)) return false;
        if (party.Against is { } against) return caravan.Source == against || caravan.Buyers.Contains(against);
        return party.Kind == PartyKind.Band ? _run.AtWar(party.Side, caravan.Source) : _raids.Preys(party.Side, caravan.Source);
    }

    /// <summary>
    /// A fight on the road: points decide. A taken caravan never arrives; a beaten party is gone (a band's levies with it), except the player,
    /// who only lets the caravan pass.
    /// </summary>
    void Fight(Party party, Caravan caravan, int day)
    {
        bool won = Rng.Float(_raids.Roll($"{party.Id}:{caravan.Trip}", day, 18)) < WinChance(party.Strength, caravan.Strength);
        if (won)
        {
            double units = _run.DropTrip(caravan.Trip);
            _caravans.Remove(caravan.Trip);
            _raids.CaravanTaken(party, caravan.Source, caravan.Buyers, units);
            return;
        }

        _raids.CaravanHeld(party, caravan.Source, caravan.Buyers);
        if (party.Kind == PartyKind.Ambusher) return;

        party.Alive = false;
        foreach (long levy in party.Levies) _run.LoseLevy(levy);
    }

    /// <summary>
    /// Caravans on a road into or out of a node being raided today are stopped there and lost.
    /// </summary>
    void StopAtRaids(int day)
    {
        var raided = _raided.Where(r => r.Value == day).Select(r => r.Key).ToHashSet(StringComparer.Ordinal);
        if (raided.Count == 0) return;

        foreach (var caravan in _caravans.Values.OrderBy(c => c.Trip).ToList())
        {
            var at = caravan.Legs.Where(l => l.Day == day).SelectMany(l => new[] { l.Road.Item1, l.Road.Item2 }).FirstOrDefault(raided.Contains);
            if (at is null) continue;

            double units = _run.DropTrip(caravan.Trip);
            _caravans.Remove(caravan.Trip);
            _raids.CaravanStopped(at, caravan.Buyers, units);
        }
    }

    #endregion
}
