using Logistics.Core;
using Meitou.Simulation;

namespace Logistics.Core.Policy;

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

    /// <summary>
    /// A town's edge patrol holding its busiest road: it fights hostile parties that walk it and lets caravans pass.
    /// </summary>
    Patrol,
}

/// <summary>
/// The roads day by day: caravans and parties travel edge by edge, and a hostile party that meets a caravan fights it. A caravan can't be attacked
/// by its source or destination faction (still safe from both when they are hostile to each other). A caravan taken never arrives;
/// a caravan that wins goes on and the party is beaten. Moving parties meet what comes the other way on the same road the same day; a party that
/// holds a road meets everything on it. A town the player raids in person (it is loaded) takes in no caravan and lets none through that day.
/// </summary>
public sealed class Roads
{
    #region Strengths

    /// <summary>
    /// Points of the player's own squad in the sim: 20,000 (well-built characters reach about 4,000 each; a player only assaults a town they expect to beat).
    /// </summary>
    public const double PlayerStrength = 20_000;

    /// <summary>
    /// How much an assassination squad's points count against a leader and retinue: it strikes a starving, beaten town, so it wins about 60%.
    /// </summary>
    public const double AssassinEdge = 4.5;

    /// <summary>
    /// The chance a weak caravan runs from a party that catches it.
    /// </summary>
    public const double EscapeChance = 0.26;

    /// <summary>
    /// The odds power SquadArena's refit measured for points from its stats formula (4,269 fights on Meitou 0.47): a fight is won with
    /// A^5.4 / (A^5.4 + D^5.4) of both sides' points.
    /// </summary>
    public const double MeasuredOddsPower = 5.4;

    /// <summary>
    /// The power on both sides' points in <see cref="WinChance(double, double)"/>, <see cref="MeasuredOddsPower"/> by default; only the runner
    /// changes it (1 is the plain share, A / (A + D)), to compare a balance under another curve.
    /// </summary>
    public static double OddsPower { get; set; } = MeasuredOddsPower;

    /// <summary>
    /// The chance the stronger side wins: its share of both sides' points, each raised to <see cref="OddsPower"/>.
    /// </summary>
    public static double WinChance(double attacker, double defender) => WinChance(attacker, defender, OddsPower);

    /// <summary>
    /// The chance the attacker wins: A^k / (A^k + D^k) with k = <paramref name="power"/>, an even chance when neither side has points.
    /// </summary>
    public static double WinChance(double attacker, double defender, double power)
    {
        if (attacker + defender <= 0) return 0.5;
        if (power == 1) return attacker / (attacker + defender);

        double a = Math.Pow(Math.Max(attacker, 0), power);
        double d = Math.Pow(Math.Max(defender, 0), power);
        return a / (a + d);
    }

    /// <summary>
    /// What one squad of a faction's role is worth (docs/squad-stock.md "Roles"): its type in the catalog (a dependent may have changed it), else
    /// the role's own points (the player's side has no types).
    /// </summary>
    internal double RolePoints(string faction, SquadRole role) =>
        _run.Network.Squads.Catalog.Find(SquadRoles.TypeId(faction, role)) is { } t ? SquadStock.HeadsOf(t) * t.PointsPerHead : SquadRoles.Spec(role).Points;

    /// <summary>
    /// The points a war band of <paramref name="faction"/> fights with: a full levy squad (<see cref="TradeRun.SquadSize"/>) is its city
    /// raiders, and each levy adds its share of them by its tier factor (recruit 1, veteran 2.5, elite 5), so a band short of people or
    /// massed from several squads fights by the levies it has (squad size is near linear in SquadArena's refit). No levies: one squad.
    /// </summary>
    internal double BandStrength(string faction, IReadOnlyList<Tier> tiers) =>
        RolePoints(faction, SquadRole.CityRaiders) * (tiers.Count == 0 ? 1 : tiers.Sum(SquadPrices.Factor) / TradeRun.SquadSize);

    /// <summary>
    /// The levies out on the road with a party now.
    /// </summary>
    internal HashSet<long> Away() => [.. Parties.SelectMany(p => p.Levies)];

    /// <summary>
    /// The points a paid party of a minor faction fights with: warlords for a blockade or sabotage, the assassination squad (with
    /// <see cref="AssassinEdge"/>) for a killing, bandit raiders otherwise.
    /// </summary>
    internal double HiredStrength(string faction, PartyKind kind) => kind switch
    {
        PartyKind.Blockader or PartyKind.Saboteur => RolePoints(faction, SquadRole.Warlords),
        PartyKind.Assassin => SquadRoles.Spec(SquadRole.Assassins).Points * AssassinEdge,
        _ => RolePoints(faction, SquadRole.BanditRaiders),
    };

    /// <summary>
    /// The points of a town's leader and retinue, who respawn for free each day: its holder's retinue role.
    /// </summary>
    internal double LeaderStrength(string node) => RolePoints(_run.Owner(node) ?? TradeRun.PlayerSide, SquadRole.LeaderRetinue);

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
        /// Road length it walks a day (<see cref="Movement"/>).
        /// </summary>
        public double PerDay;

        /// <summary>
        /// Whether it is still on the road.
        /// </summary>
        public bool Alive = true;

        /// <summary>
        /// The dependent fielding it in the world (<see cref="ILogisticsMod.Field"/>); null while the simulation fights it.
        /// </summary>
        public string? Fielded;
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

        /// <summary>
        /// Road length it walks a day: a weak caravan's, or a guarded one's (<see cref="Movement"/>).
        /// </summary>
        public double PerDay = TradeRun.UnitsPerDay;

        /// <summary>
        /// Whether it travels guarded.
        /// </summary>
        public bool Guarded;

        /// <summary>
        /// Each stop's walk: the route and the day it sets out.
        /// </summary>
        public List<(List<string> Path, int Start)> Walks = [];

        /// <summary>
        /// The dependent fielding it in the world (<see cref="ILogisticsMod.Field"/>); null while the simulation fights it.
        /// </summary>
        public string? Fielded;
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
    /// The parties on the road now, for the debug tools.
    /// </summary>
    internal IReadOnlyList<DebugParty> View() =>
        [.. _parties.Where(p => p.Alive).Select(p => new DebugParty(p.Id, p.Kind, p.Side, p.Target, p.Strength, p.Home))];

    /// <summary>
    /// The caravans on the road on <paramref name="day"/>, by trip: trip, sender, stops, guarded, guard points and the road walked that day.
    /// </summary>
    internal IEnumerable<(long Trip, string Source, IReadOnlyList<string> Stops, bool Guarded, double Guard, (string, string)? Road, double Along,
        string? Toward, string? Fielded)> Caravans(int day) =>
        _caravans.Values
            .OrderBy(c => c.Trip)
            .Select(c => (c.Trip, c.Source, (IReadOnlyList<string>)[.. c.Walks.Select(w => w.Path[^1])], c.Guarded, c.Strength, RoadOn(c.Legs, day),
                AlongOn(c.Legs, day), TowardOn(c.Legs, day), c.Fielded));

    /// <summary>
    /// The parties on the road on <paramref name="day"/> for dependents (<see cref="ILogisticsApi.Parties"/>).
    /// </summary>
    internal IReadOnlyList<RoadParty> RoadParties(int day) => [.. _parties
        .Where(p => p.Alive)
        .Select(p => (Party: p, Road: RoadOn(p.Legs, day)))
        .Select(e => new RoadParty(e.Party.Id, KindName(e.Party.Kind), e.Party.Side, e.Party.Home, e.Party.Target, e.Party.Strength, e.Road?.Item1,
            e.Road?.Item2, AlongOn(e.Party.Legs, day), TowardOn(e.Party.Legs, day), e.Party.Fielded))];

    /// <summary>
    /// A party kind as dependents read it.
    /// </summary>
    internal static string KindName(PartyKind kind) => kind.ToString().ToLowerInvariant();

    /// <summary>
    /// The road walked on <paramref name="day"/>; null before setting out.
    /// </summary>
    static (string, string)? RoadOn(List<(int Day, (string, string) Road, int Way)> legs, int day) =>
        legs.Where(l => l.Day <= day).Select(l => ((string, string)?)l.Road).LastOrDefault();

    /// <summary>
    /// The end of the road walked on <paramref name="day"/> that the walker faces; null holding a road or before setting out.
    /// </summary>
    static string? TowardOn(List<(int Day, (string, string) Road, int Way)> legs, int day) =>
        legs.LastOrDefault(l => l.Day <= day) is { Road.Item1: not null } leg ? leg.Way switch { > 0 => leg.Road.Item2, < 0 => leg.Road.Item1, _ => null }
            : null;

    /// <summary>
    /// How far along the road walked on <paramref name="day"/> (<see cref="RoadOn"/>) from its first end a walker is at the end of that day: the
    /// share of its days on that road walked so far, from the end it set out from; 0.5 holding a road, 0 before setting out.
    /// </summary>
    static double AlongOn(List<(int Day, (string, string) Road, int Way)> legs, int day)
    {
        if (legs.Where(l => l.Day <= day).Select(l => ((int Day, (string, string) Road, int Way)?)l).LastOrDefault() is not { } leg) return 0;
        if (leg.Way == 0) return 0.5;

        int first = leg.Day, last = leg.Day;
        while (legs.Contains((first - 1, leg.Road, leg.Way))) first--;
        while (legs.Contains((last + 1, leg.Road, leg.Way))) last++;
        double walked = (Math.Min(day, last) - first + 1.0) / (last - first + 1);
        return leg.Way > 0 ? walked : 1 - walked;
    }

    /// <summary>
    /// Tells dependents a party set out.
    /// </summary>
    void Sent(Party party) =>
        _run.Network.Raise(new PartySent(_run.Network.Hour, party.Home, party.Id, KindName(party.Kind), party.Side, party.Target, party.Strength));

    /// <summary>
    /// Tells dependents a caravan was taken on <paramref name="road"/> by <paramref name="by"/>.
    /// </summary>
    void Lost(Caravan caravan, (string, string) road, string by, double units) =>
        _run.Network.Raise(new CaravanTaken(_run.Network.Hour, road.Item2, caravan.Trip, caravan.Source, by, units));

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
        var party = new Party
        {
            Id = ++_lastParty, Kind = kind, Side = side, Strength = strength, Target = target, Home = from, Against = against, PerDay = PerDay(kind),
        };
        party.Until = Walk(party.Legs, path, day + 1, party.PerDay);
        _parties.Add(party);
        Sent(party);
        return party;
    }

    /// <summary>
    /// Sends a war band after a caravan carrying goods for or from <paramref name="against"/>: from tomorrow it waits on each road of the
    /// caravan's walk that touches a node within <paramref name="range"/> road days of <paramref name="from"/>, on the day the caravan is there;
    /// null when the caravan passes none of them.
    /// </summary>
    internal Party? Hunt(string side, double strength, string from, long trip, string against, double range, int day)
    {
        if (!_caravans.TryGetValue(trip, out var caravan)) return null;

        var legs = caravan.Legs
            .Where(l => l.Day > day && (_run.RoadDays(from, l.Road.Item1) <= range || _run.RoadDays(from, l.Road.Item2) <= range))
            .Select(l => (l.Day, l.Road, Way: 0))
            .ToList();
        if (legs.Count == 0) return null;

        var party = new Party
        {
            Id = ++_lastParty, Kind = PartyKind.Band, Side = side, Strength = strength, Against = against, Home = from, PerDay = PerDay(PartyKind.Band),
        };
        party.Legs.AddRange(legs);
        party.Until = legs.Max(l => l.Day);
        _parties.Add(party);
        Sent(party);
        return party;
    }

    /// <summary>
    /// Whether a caravan is on the road.
    /// </summary>
    internal bool Carries(long trip) => _caravans.ContainsKey(trip);

    /// <summary>
    /// A caravan's points (0 when it is not on the road).
    /// </summary>
    internal double CaravanStrength(long trip) => _caravans.TryGetValue(trip, out var c) ? c.Strength : 0;

    /// <summary>
    /// Posts a party on a road from tomorrow for <paramref name="days"/> days, against <paramref name="against"/>.
    /// </summary>
    internal Party Hold(PartyKind kind, string side, double strength, (string, string) road, int day, int days, string against)
    {
        var party = new Party
        {
            Id = ++_lastParty, Kind = kind, Side = side, Strength = strength, Against = against, Home = road.Item1, PerDay = PerDay(kind),
        };
        for (int d = day + 1; d <= day + days; d++) party.Legs.Add((d, road, 0));
        party.Until = day + days;
        _parties.Add(party);
        Sent(party);
        return party;
    }

    /// <summary>
    /// Puts a caravan on the road for a trip from <paramref name="from"/> to <paramref name="to"/>, or adds a stop to it; it starts weak and
    /// walks a weak caravan's pace times <paramref name="pace"/>.
    /// </summary>
    internal void Dispatch(long trip, string from, string to, int day, int offset, double pace = 1)
    {
        string source = _run.Owner(from)!;
        if (!_caravans.TryGetValue(trip, out var caravan))
        {
            _caravans[trip] = caravan = new Caravan
            {
                Trip = trip, Source = source, Strength = RolePoints(source, SquadRole.WeakCaravan), PerDay = TradeRun.UnitsPerDay * pace,
            };
            caravan.Protected.Add(source);
        }

        string buyer = _run.Owner(to)!;
        caravan.Protected.Add(buyer);
        caravan.Buyers.Add(buyer);
        caravan.Walks.Add((_run.Path(from, to), day + 1 + offset));
        Lay(caravan);
    }

    /// <summary>
    /// Lays a caravan's legs from its stops' walks at its pace.
    /// </summary>
    void Lay(Caravan caravan)
    {
        caravan.Legs.Clear();
        foreach (var (path, start) in caravan.Walks)
        {
            var legs = new List<(int Day, (string, string) Road, int Way)>();
            Walk(legs, path, start, caravan.PerDay);
            caravan.Legs.AddRange(legs.Where(l => !caravan.Legs.Contains(l)));
        }
    }

    /// <summary>
    /// Road length a party of a kind walks a day, by its role's stats unladen (<see cref="Movement"/>): a band its faction's city raiders,
    /// saboteurs and blockaders warlords, an assassination squad its role, a patrol the edge patrol, raiders and contractors bandit raiders;
    /// the player at a weak caravan's pace.
    /// </summary>
    static double PerDay(PartyKind kind) => kind switch
    {
        PartyKind.Band => Movement.RolePerDay(SquadRole.CityRaiders),
        PartyKind.Saboteur or PartyKind.Blockader => Movement.RolePerDay(SquadRole.Warlords),
        PartyKind.Assassin => Movement.RolePerDay(SquadRole.Assassins),
        PartyKind.Patrol => Movement.RolePerDay(SquadRole.EdgePatrol),
        PartyKind.Ambusher => TradeRun.UnitsPerDay,
        _ => Movement.RolePerDay(SquadRole.BanditRaiders),
    };

    /// <summary>
    /// Sends a caravan guarded: it fights with its sender's guarded caravan squad and walks <paramref name="perDay"/> a day.
    /// </summary>
    internal void Guard(long trip, double perDay)
    {
        if (!_caravans.TryGetValue(trip, out var caravan)) return;

        caravan.Strength = RolePoints(caravan.Source, SquadRole.GuardedCaravan);
        caravan.Guarded = true;
        caravan.PerDay = perDay;
        Lay(caravan);
    }

    /// <summary>
    /// Lays a walk along <paramref name="path"/> setting out on <paramref name="start"/> into <paramref name="legs"/>; returns the day it ends.
    /// </summary>
    int Walk(List<(int Day, (string, string) Road, int Way)> legs, List<string> path, int start, double perDay)
    {
        double at = 0;
        for (int i = 0; i + 1 < path.Count; i++)
        {
            double length = Math.Max(1, _run.Cost(path[i], path[i + 1]));
            int first = (int)(at / perDay), last = (int)((at + length - 1) / perDay);
            int way = string.CompareOrdinal(path[i], path[i + 1]) < 0 ? 1 : -1;
            for (int d = first; d <= last; d++) legs.Add((start + d, Road(path[i], path[i + 1]), way));
            at += length;
        }

        return start + Math.Max(0, (int)Math.Ceiling(at / perDay) - 1);
    }

    /// <summary>
    /// A road as its two ends in order.
    /// </summary>
    static (string, string) Road(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? (a, b) : (b, a);

    #endregion

    #region Day

    /// <summary>
    /// The day on the road, before goods arrive: edge patrols take their posts and fight hostile parties on their roads, parties arrive and raid,
    /// then every party meets the caravans on its roads.
    /// </summary>
    internal void Move(int day)
    {
        Patrol(day);
        foreach (var patrol in _parties.Where(p => p.Alive && p.Fielded is null && p.Kind == PartyKind.Patrol && p.Legs.Any(l => l.Day == day)).ToList())
            Challenge(patrol, day);
        foreach (var party in _parties.Where(p => p.Alive && p.Fielded is null && p.Target is not null && p.Until <= day).ToList()) Arrive(party, day);
        foreach (var party in _parties.Where(p => p.Alive && p.Fielded is null && p.Kind != PartyKind.Patrol && p.Legs.Any(l => l.Day == day))
                     .OrderBy(p => p.Id)
                     .ToList())
            Meet(party, day);
        _raids.Crime?.Mine();
        _raids.Crime?.Encounters(day);
        StopAtRaids(day);
        LeaveRoads(day);

        foreach (var p in _parties.Where(p => p.Alive && p.Until <= day && (p.Fielded is null || p.Target is null))) p.Alive = false;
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
        foreach (var caravan in _caravans.Values.Where(c => c.Fielded is null).OrderBy(c => c.Trip).ToList())
        {
            if (!party.Alive) return;
            if (!Hostile(party, caravan)) continue;
            if (caravan.Legs.FirstOrDefault(c => c.Day == day && roads.Any(r => Meets(r, c))) is not { Road.Item1: not null } leg) continue;

            Fight(party, caravan, leg.Road, day);
            if (party.Kind is not (PartyKind.Blockader or PartyKind.Ambusher)) return;
        }
    }

    /// <summary>
    /// The caravans on a road into or out of <paramref name="node"/> today, by trip, with their guard points.
    /// </summary>
    internal List<(long Trip, double Guard)> Passing(string node, int day) => [.. _caravans.Values
        .Where(c => c.Fielded is null && c.Legs.Any(l => l.Day == day && (l.Road.Item1 == node || l.Road.Item2 == node)))
        .OrderBy(c => c.Trip)
        .Select(c => (c.Trip, c.Strength))];

    /// <summary>
    /// Crime takes a caravan on a road by <paramref name="day"/>: it never arrives and its goods are gone. Returns its sending faction; null when it
    /// is no longer on the road.
    /// </summary>
    internal string? TakeByCrime(long trip, int day)
    {
        if (!_caravans.TryGetValue(trip, out var caravan)) return null;

        var road = caravan.Legs.First(l => l.Day == day).Road;
        _run.Signatures?.Taken(trip, "", day);
        double units = _run.DropTrip(trip);
        _caravans.Remove(trip);
        _run.Risk.Taken(road, day);
        _raids.CaravanTakenByCrime(caravan.Source, caravan.Buyers, units);
        Lost(caravan, road, "crime", units);
        return caravan.Source;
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
    void Fight(Party party, Caravan caravan, (string, string) road, int day)
    {
        if (Evades(caravan, party, day))
        {
            _raids.CaravanEvaded(party, caravan.Buyers);
            return;
        }

        bool won = Rng.Float(_raids.Roll($"{party.Id}:{caravan.Trip}", day, 18)) < WinChance(party.Strength, caravan.Strength);
        if (won)
        {
            _run.Signatures?.Taken(caravan.Trip, party.Side, day);
            double units = _run.DropTrip(caravan.Trip);
            _caravans.Remove(caravan.Trip);
            _run.Risk.Taken(road, day);
            _raids.CaravanTaken(party, caravan.Source, caravan.Buyers, units);
            Lost(caravan, road, party.Side, units);
            return;
        }

        _raids.CaravanHeld(party, caravan.Source, caravan.Buyers);
        if (party.Kind == PartyKind.Ambusher) return;

        party.Alive = false;
        foreach (long levy in party.Levies) _run.LoseLevy(levy);
    }

    /// <summary>
    /// Whether a weak caravan gets away from a party: one time in <see cref="EscapeChance"/> (a guarded caravan stands and fights).
    /// </summary>
    bool Evades(Caravan caravan, Party party, int day) =>
        !caravan.Guarded && Rng.Float(_raids.Roll($"{party.Id}:{caravan.Trip}", day, 22)) < EscapeChance;

    /// <summary>
    /// Each caravan still on the road whose walk on a road ends today has passed it (<see cref="TradeRun.Risk"/>).
    /// </summary>
    void LeaveRoads(int day)
    {
        foreach (var caravan in _caravans.Values)
            foreach (var leg in caravan.Legs.Where(l => l.Day == day && !caravan.Legs.Any(n => n.Day == day + 1 && n.Road == l.Road)))
                _run.Risk.Passed(leg.Road, day);
    }

    /// <summary>
    /// Caravans on a road into or out of a node being raided today are stopped there and lost.
    /// </summary>
    void StopAtRaids(int day)
    {
        var raided = _raided.Where(r => r.Value == day).Select(r => r.Key).ToHashSet(StringComparer.Ordinal);
        if (raided.Count == 0) return;

        foreach (var caravan in _caravans.Values.Where(c => c.Fielded is null).OrderBy(c => c.Trip).ToList())
        {
            var at = caravan.Legs.Where(l => l.Day == day).SelectMany(l => new[] { l.Road.Item1, l.Road.Item2 }).FirstOrDefault(raided.Contains);
            if (at is null) continue;

            double units = _run.DropTrip(caravan.Trip);
            _caravans.Remove(caravan.Trip);
            _raids.CaravanStopped(at, caravan.Buyers, units);
        }
    }

    #endregion

    #region Fielded

    /// <summary>
    /// Fields a caravan or party for <paramref name="modId"/>, or hands it back (<see cref="ILogisticsMod.Field"/>).
    /// </summary>
    internal RoadResult Field(RoadUnit unit, long id, string modId, bool fielded)
    {
        if (!TryFielded(unit, id, out string? by)) return RoadResult.NotOnRoad;
        if (by is not null && by != modId) return RoadResult.FieldedElsewhere;
        if ((by is not null) == fielded) return RoadResult.NoChange;

        SetFielded(unit, id, fielded ? modId : null);
        return RoadResult.Done;
    }

    /// <summary>
    /// Settles a fielded party's fights for <paramref name="modId"/> (<see cref="ILogisticsMod.SettleParty"/>).
    /// </summary>
    internal RoadResult SettleParty(long id, string modId, double share)
    {
        if (_parties.FirstOrDefault(p => p.Alive && p.Id == id) is not { } party) return RoadResult.NotOnRoad;
        if (party.Fielded != modId) return RoadResult.NotFielded;

        party.Strength *= Math.Clamp(share, 0, 1);
        if (share > 0) return RoadResult.Done;

        party.Alive = false;
        foreach (long levy in party.Levies) _run.LoseLevy(levy);
        _parties.Remove(party);
        return RoadResult.Done;
    }

    /// <summary>
    /// Settles a fielded party's raid on its target for <paramref name="modId"/> on <paramref name="day"/> (<see cref="ILogisticsMod.SettleRaid"/>):
    /// its arrival is judged now, every roll coming out as <paramref name="won"/>, and it leaves the road.
    /// </summary>
    internal RoadResult SettleRaid(long id, string modId, bool won, int day)
    {
        if (_parties.FirstOrDefault(p => p.Alive && p.Id == id) is not { } party) return RoadResult.NotOnRoad;
        if (party.Fielded != modId) return RoadResult.NotFielded;
        if (party.Target is null) return RoadResult.NoChange;

        _raids.Arrived(party, day, won);
        party.Alive = false;
        _parties.Remove(party);
        return RoadResult.Done;
    }

    /// <summary>
    /// Settles a fielded caravan's fights for <paramref name="modId"/> on <paramref name="day"/> (<see cref="ILogisticsMod.SettleCaravan"/>).
    /// </summary>
    internal RoadResult SettleCaravan(long trip, string modId, double guardShare, IReadOnlyDictionary<string, double> goodsLeft, string? takenBy,
        int day)
    {
        if (!_caravans.TryGetValue(trip, out var caravan)) return RoadResult.NotOnRoad;
        if (caravan.Fielded != modId) return RoadResult.NotFielded;

        _run.ShrinkTrip(trip, goodsLeft);
        caravan.Strength *= Math.Clamp(guardShare, 0, 1);
        if (guardShare > 0) return RoadResult.Done;

        var road = RoadOn(caravan.Legs, day) ?? (caravan.Source, caravan.Source);
        string by = takenBy ?? TradeRun.PlayerSide;
        _run.Signatures?.Taken(trip, by, day);
        double units = _run.DropTrip(trip);
        _caravans.Remove(trip);
        _run.Risk.Taken(road, day);
        _raids.CaravanTakenByCrime(caravan.Source, caravan.Buyers, units);
        Lost(caravan, road, by, units);
        return RoadResult.Done;
    }

    /// <summary>
    /// Whether a party on the road would attack a caravan on the road (<see cref="Hostile"/>); false when either is gone.
    /// </summary>
    internal bool Attacks(long partyId, long trip) =>
        _parties.FirstOrDefault(p => p.Alive && p.Id == partyId) is { } party && _caravans.TryGetValue(trip, out var caravan) && Hostile(party, caravan);

    /// <summary>
    /// Whether a dependent fields the caravan carrying <paramref name="trip"/>.
    /// </summary>
    internal bool IsFielded(long trip) => _caravans.TryGetValue(trip, out var c) && c.Fielded is not null;

    /// <summary>
    /// Whether the caravan or party is on the road, with the dependent fielding it.
    /// </summary>
    bool TryFielded(RoadUnit unit, long id, out string? by)
    {
        by = null;
        if (unit == RoadUnit.Caravan)
        {
            if (!_caravans.TryGetValue(id, out var caravan)) return false;

            by = caravan.Fielded;
            return true;
        }

        if (_parties.FirstOrDefault(p => p.Alive && p.Id == id) is not { } party) return false;

        by = party.Fielded;
        return true;
    }

    /// <summary>
    /// Sets who fields a caravan or party on the road.
    /// </summary>
    void SetFielded(RoadUnit unit, long id, string? modId)
    {
        if (unit == RoadUnit.Caravan) _caravans[id].Fielded = modId;
        else _parties.First(p => p.Alive && p.Id == id).Fielded = modId;
    }

    #endregion

    #region Patrols

    /// <summary>
    /// Days an edge patrol holds one road before it picks its road again.
    /// </summary>
    public const int PatrolDays = 7;

    /// <summary>
    /// The day each town's beaten patrol is back, by node.
    /// </summary>
    readonly Dictionary<string, int> _patrolBack = new(StringComparer.Ordinal);

    /// <summary>
    /// Every producing faction's town without a patrol out posts one on the road where caravans were taken most lately, else where the most
    /// value travels (<see cref="TradeRun.PatrolRoad"/>), unless its last one was beaten within the respawn time.
    /// </summary>
    void Patrol(int day)
    {
        var posted = _parties.Where(p => p.Alive && p.Kind == PartyKind.Patrol && p.Until >= day).Select(p => p.Home).ToHashSet(StringComparer.Ordinal);
        foreach (string node in _run.MajorNodes())
        {
            if (posted.Contains(node) || day < _patrolBack.GetValueOrDefault(node) || _run.Owner(node) is not { } owner) continue;
            if (_run.PatrolRoad(node, day) is not { } road) continue;

            var patrol = Hold(PartyKind.Patrol, owner, RolePoints(owner, SquadRole.EdgePatrol), road, day - 1, PatrolDays, owner);
            patrol.Against = null;
            patrol.Home = node;
        }
    }

    /// <summary>
    /// A patrol fights every hostile party it meets on its road today, until it is beaten.
    /// </summary>
    void Challenge(Party patrol, int day)
    {
        var roads = patrol.Legs.Where(l => l.Day == day).ToList();
        foreach (var party in _parties.Where(p => p.Alive && p.Fielded is null && p.Kind != PartyKind.Patrol).OrderBy(p => p.Id).ToList())
        {
            if (!patrol.Alive) return;
            if (!HostileTo(party, patrol.Side) || !party.Legs.Any(l => l.Day == day && roads.Any(r => Meets(r, l)))) continue;

            bool held = Rng.Float(_raids.Roll($"{patrol.Id}:{party.Id}", day, 21)) < WinChance(patrol.Strength, party.Strength);
            var loser = held ? party : patrol;
            loser.Alive = false;
            if (!held) _patrolBack[patrol.Home] = day + RaidRun.RespawnDays;
            foreach (long levy in loser.Levies) _run.LoseLevy(levy);
            _raids.PatrolFought(patrol.Side, held);
        }
    }

    /// <summary>
    /// Whether a party is out against <paramref name="faction"/>: paid against it, marching on its town, a band at war with it, or a minor
    /// raider that preys on it.
    /// </summary>
    bool HostileTo(Party party, string faction)
    {
        if (party.Side == faction) return false;
        if (party.Against == faction || party.Target is { } t && _run.Owner(t) == faction) return true;
        return party.Kind == PartyKind.Band ? _run.AtWar(party.Side, faction) : party.Kind == PartyKind.Raider && _raids.Preys(party.Side, faction);
    }

    #endregion
}
