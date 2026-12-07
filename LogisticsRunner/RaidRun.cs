using System.Globalization;
using System.Text;
using Logistics.Core;
using Meitou.Simulation;

namespace Logistics.Runner;

/// <summary>
/// How the player presses on one faction: presets of <see cref="PlayerActions"/>.
/// </summary>
public enum Pressure
{
    /// <summary>
    /// No player.
    /// </summary>
    None,

    /// <summary>
    /// The player's own squad raids a facility every other day and ambushes a caravan bound for the faction on the days between.
    /// </summary>
    Person,

    /// <summary>
    /// The player pays minor factions to raid (proxy raids).
    /// </summary>
    Contract,

    /// <summary>
    /// Both at once.
    /// </summary>
    Both,

    /// <summary>
    /// The strategy the mod recommends, town by town from the faction's busiest: paid minors raid the town, the player's squad holds its
    /// busiest road, another paid minor holds the next, and once the town starves an assassination squad kills its leader and flips it.
    /// </summary>
    Campaign,
}

/// <summary>
/// What the player does while a plan runs; any can run together.
/// </summary>
[Flags]
public enum PlayerActions
{
    /// <summary>
    /// Nothing.
    /// </summary>
    None = 0,

    /// <summary>
    /// Its own squad raids a facility every <see cref="RaidRun.PersonEvery"/> days (the town takes in no caravan that day).
    /// </summary>
    Raid = 1,

    /// <summary>
    /// Its own squad ambushes the biggest caravan bound for the faction on the days it doesn't raid.
    /// </summary>
    Ambush = 2,

    /// <summary>
    /// It pays <see cref="PlayerPlan.ContractsPerDay"/> minor raids a day; each walks to its target and fights the caravans it meets.
    /// </summary>
    Contract = 4,

    /// <summary>
    /// It pays a minor to wreck the target's best facility every <see cref="RaidRun.SabotageEvery"/> days; the stores are untouched.
    /// </summary>
    Sabotage = 8,

    /// <summary>
    /// It pays a minor to walk the target town's second busiest road for <see cref="RaidRun.BlockadeDays"/> days at a time.
    /// </summary>
    Blockade = 16,

    /// <summary>
    /// Its own squad holds the target town's busiest road (every caravan of the faction on it has to fight).
    /// </summary>
    Hold = 32,

    /// <summary>
    /// Once the target town is starving and still recovering from a raid, it pays an assassination squad to kill the leader and flip it.
    /// </summary>
    Assassinate = 64,
}

/// <summary>
/// The player in a raid run: who it presses on, how, from which day and for how many days, how many contracted raids a day, and how many towns
/// a campaign goes after.
/// </summary>
public sealed record PlayerPlan(string Faction, Pressure Pressure, int From, int Days, int ContractsPerDay = 1, int Towns = 4,
    PlayerActions? Only = null)
{
    /// <summary>
    /// What the player does: <see cref="Only"/> when given, else the preset's actions.
    /// </summary>
    public PlayerActions Actions => Only ?? Pressure switch
    {
        Pressure.Person => PlayerActions.Raid | PlayerActions.Ambush,
        Pressure.Contract => PlayerActions.Contract,
        Pressure.Both => PlayerActions.Raid | PlayerActions.Ambush | PlayerActions.Contract,
        Pressure.Campaign => PlayerActions.Contract | PlayerActions.Hold | PlayerActions.Blockade | PlayerActions.Assassinate,
        _ => PlayerActions.None,
    };

    /// <summary>
    /// Whether the player does <paramref name="action"/>.
    /// </summary>
    public bool Does(PlayerActions action) => (Actions & action) != 0;
}

/// <summary>
/// What a node's second lost raid within <see cref="RaidRun.RepeatDays"/> does to the facility hit.
/// </summary>
public enum RepeatHit
{
    /// <summary>
    /// The facility is wrecked and must be rebuilt.
    /// </summary>
    Wreck,

    /// <summary>
    /// The facility is ransacked: its workers are out for <see cref="RaidRun.RansackHours"/>, nothing is destroyed.
    /// </summary>
    Ransack,
}

/// <summary>
/// Raids and shocks on top of a <see cref="TradeRun"/> (docs/balance-runner.md "Raids and shocks"): majors' war bands raid hostile majors, minor
/// raiders and wild bandits hit facilities near them, deposits fail for a few days and caravans get lost, and an optional player keeps raiding
/// one faction. A won raid takes spoils from the node's stores and knocks the facility's workers out; nobody is killed. Only a node that loses
/// again within <see cref="RepeatDays"/> has the facility wrecked, so scattered raids sting and a focused campaign breaks things. Every number
/// is a draft assumption for the comparison, not Logistics Core's rule.
/// </summary>
public sealed class RaidRun
{
    #region Assumptions

    /// <summary>
    /// Days between two war bands of a major at war, at least and at most (the plan's cadence default).
    /// </summary>
    public const int BandEveryMin = 5, BandEveryMax = 9;

    /// <summary>
    /// Road days a war band travels to a target at most.
    /// </summary>
    public const int BandRange = 5;

    /// <summary>
    /// The share fed over the last week under which war bands and minor raiders leave a faction alone: a starving enemy has nothing worth taking,
    /// so no faction is raided by the world while it is down.
    /// </summary>
    public const double BandSpares = 0.6;

    /// <summary>
    /// Daily chance a minor raider town sends a raid.
    /// </summary>
    public const double MinorChance = 0.03;

    /// <summary>
    /// Road days a minor raider reaches.
    /// </summary>
    public const int MinorRange = 3;

    /// <summary>
    /// Daily chance wild beasts or roaming bandits raid one of a major's working nodes.
    /// </summary>
    public const double WildChance = 0.01;

    /// <summary>
    /// Days between two of the player's own raids.
    /// </summary>
    public const int PersonEvery = 2;

    /// <summary>
    /// Days between two rounds of contracts the player buys (<see cref="PlayerPlan.ContractsPerDay"/> each), and the days a node is safe from
    /// another contract.
    /// </summary>
    public const int ContractEvery = 1, ContractCooldown = 0;

    /// <summary>
    /// Share of each good in the node's stores a won raid carries off, and the most of one good.
    /// </summary>
    public const double SpoilsShare = 0.25, SpoilsCap = 50;

    /// <summary>
    /// Share of each good a won raid carries off when it sacks the town (<see cref="Sack"/>), with no cap.
    /// </summary>
    public const double SackShare = 0.5;

    /// <summary>
    /// Whether a won raid sacks the town: every working facility there stops for <see cref="KnockOutHours"/> and <see cref="SackShare"/> of
    /// each stored good goes, instead of one facility and a capped quarter.
    /// </summary>
    public bool Sack { get; set; }

    /// <summary>
    /// Hours a won raid knocks the facility's workers out.
    /// </summary>
    public const long KnockOutHours = 72;

    /// <summary>
    /// A node that loses a raid again within these days has the facility wrecked.
    /// </summary>
    public const int RepeatDays = 7;

    /// <summary>
    /// Hours a ransacked facility's workers are out.
    /// </summary>
    public const long RansackHours = 168;

    /// <summary>
    /// Daily chance a deposit fails (drought, blight, beasts), and the days it stays down at least and at most.
    /// </summary>
    public const double DepositFailChance = 0.003;

    /// <summary>
    /// Days a failed deposit stays down, at least and at most.
    /// </summary>
    public const int DepositFailMin = 3, DepositFailMax = 7;

    /// <summary>
    /// A faction has starved when it ate less than this share of its food over <see cref="CollapseDays"/> days and raised no squad in
    /// <see cref="CollapseMusterDays"/> days.
    /// </summary>
    public const double CollapseFed = 0.5;

    /// <summary>
    /// The window starving is judged over.
    /// </summary>
    public const int CollapseDays = 7, CollapseMusterDays = 9;

    /// <summary>
    /// Days between two sabotage contracts, and the days a contracted blockade walks its road.
    /// </summary>
    public const int SabotageEvery = 3, BlockadeDays = 4;

    /// <summary>
    /// A town is starving under this share fed over <see cref="CollapseDays"/> days; starving and within <see cref="RespawnDays"/> of a lost raid
    /// (its people still recovering) it can be flipped by killing its leader.
    /// </summary>
    public const double StarvingFed = 0.5;

    /// <summary>
    /// Days a raided town's people take to come back (<see cref="KnockOutHours"/>).
    /// </summary>
    public const int RespawnDays = (int)(KnockOutHours / 24);

    /// <summary>
    /// Towns a faction loses before it has collapsed; it keeps fighting from what it holds.
    /// </summary>
    public const int CollapseTowns = 2;

    /// <summary>
    /// Minor raider factions by name and the majors they raid (their hostile relations in the base game).
    /// </summary>
    static readonly Dictionary<string, string[]> Raiders = new(StringComparer.Ordinal)
    {
        ["Reavers"] = ["United Cities"],
        ["Crab Raiders"] = ["United Cities"],
        ["Skin Bandits"] = ["United Cities"],
        ["Skeleton Bandits"] = ["United Cities"],
        ["Rebel Farmers"] = ["United Cities"],
        ["Berserkers"] = ["Shek Kingdom", "The Holy Nation", "United Cities", "Slave Traders"],
        ["Holy Nation Outlaws"] = ["The Holy Nation"],
        ["Flotsam Ninjas"] = ["The Holy Nation"],
        ["Anti-Slavers"] = ["Slave Traders", "United Cities", "The Holy Nation", "Cannibals"],
        ["Southern Hive"] = ["Western Hive"],
        ["Cannibal Hunters"] = ["Cannibals"],
        ["United Heroes League"] = ["Shek Kingdom", "Western Hive"],
    };

    #endregion

    #region Setup

    /// <summary>
    /// The trade run raided.
    /// </summary>
    readonly TradeRun _run;

    /// <summary>
    /// The player, if any.
    /// </summary>
    public PlayerPlan? Player { get; }

    /// <summary>
    /// What a repeat loss does.
    /// </summary>
    public RepeatHit Repeats { get; }

    /// <summary>
    /// The roads the raiders, contractors and caravans walk.
    /// </summary>
    public Roads Roads { get; }

    /// <summary>
    /// Each major's next war band day.
    /// </summary>
    readonly Dictionary<string, int> _nextBand = new(StringComparer.Ordinal);

    /// <summary>
    /// Working facilities each major held at the start (how much it has grown is judged against this).
    /// </summary>
    readonly Dictionary<string, int> _startFacilities = new(StringComparer.Ordinal);

    /// <summary>
    /// The last day each node lost a raid.
    /// </summary>
    readonly Dictionary<string, int> _lostAt = new(StringComparer.Ordinal);

    /// <summary>
    /// The last day each node was hit by a contract.
    /// </summary>
    readonly Dictionary<string, int> _contractAt = new(StringComparer.Ordinal);

    /// <summary>
    /// Failed deposits: node and good, until which day.
    /// </summary>
    readonly Dictionary<(string Node, string Good), int> _failed = [];

    /// <summary>
    /// The raider towns: node and the majors they raid.
    /// </summary>
    readonly List<(string Node, string[] Victims)> _raiderNodes;

    /// <summary>
    /// A raid run over <paramref name="run"/> (which must have been made with this run's raider towns) with <paramref name="player"/>.
    /// </summary>
    public RaidRun(TradeRun run, PlayerPlan? player, RepeatHit repeats, ulong seed = 0)
    {
        _run = run;
        _seed = seed;
        Player = player;
        Repeats = repeats;
        Roads = new Roads(run, this);
        _raiderNodes = [.. RaiderNodes(run).Select(n => (n, Raiders[run.Name(run.Network.Node(n)!.Owner!)]))];
        foreach (string f in run.Majors)
        {
            _nextBand[f] = BandEveryMin + Rng.Int(Roll(f, 0, 1), BandEveryMax - BandEveryMin + 1);
            _startFacilities[f] = Math.Max(1, Facilities(f).Count(x => x.State == FacilityState.Working));
        }
    }

    /// <summary>
    /// The ownable nodes of the minor raider factions in <paramref name="run"/>'s network.
    /// </summary>
    public static IEnumerable<string> RaiderNodes(TradeRun run) => run.Network.Nodes()
        .Where(n => n.Kind == NodeKind.Ownable && n.Owner is { } o && Raiders.ContainsKey(run.Name(o)))
        .Select(n => n.Id);

    #endregion

    #region Day

    /// <summary>
    /// The day's shocks, before goods arrive: failed deposits give nothing.
    /// </summary>
    public void Shocks(int day)
    {
        foreach (string node in _run.MajorNodes())
        {
            foreach (var d in _run.Network.Economy.Deposits(node))
            {
                if (!_failed.ContainsKey((node, d.Good)) && Rng.Float(Roll(node + d.Good, day, 2)) < DepositFailChance)
                {
                    _failed[(node, d.Good)] = day + DepositFailMin + Rng.Int(Roll(node + d.Good, day, 3), DepositFailMax - DepositFailMin + 1);
                    Of(_run.Owner(node)!).DepositsFailed++;
                }

                if (_failed.TryGetValue((node, d.Good), out int until) && until >= day)
                    _run.Network.Economy.TakeGoods(node, d.Good, Math.Min(d.PerDay, _run.Network.Economy.Amount(node, d.Good)));
            }
        }

        foreach (var key in _failed.Where(f => f.Value < day).Select(f => f.Key).ToList()) _failed.Remove(key);
    }

    /// <summary>
    /// The day on the road, before goods arrive: parties walk, meet caravans and reach their targets; the player's own raid today marks its town.
    /// </summary>
    public void Move(int day)
    {
        _personTarget = null;
        if (Player is { } plan && Running(plan, day) && plan.Does(PlayerActions.Raid) && (day - plan.From) % PersonEvery == 0)
        {
            _personTarget = PlayerTarget(plan.Faction, day, null);
            if (_personTarget is not null) Roads.MarkRaided(_personTarget, day);
        }

        Roads.Move(day);
    }

    /// <summary>
    /// The town the player raids in person today.
    /// </summary>
    string? _personTarget;

    /// <summary>
    /// Whether the plan runs on <paramref name="day"/>.
    /// </summary>
    static bool Running(PlayerPlan plan, int day) => day >= plan.From && day < plan.From + plan.Days;

    /// <summary>
    /// The day's raids, after musters: war bands, minor raiders, wild raids and the player.
    /// </summary>
    public void Raids(int day)
    {
        foreach (string f in _run.Majors) WarBand(f, day);
        foreach (var (node, victims) in _raiderNodes) MinorRaid(node, victims, day);
        foreach (string node in _run.MajorNodes()) WildRaid(node, day);
        PlayerRaids(day);
    }

    /// <summary>
    /// Records a faction's day of eating.
    /// </summary>
    public void Ate(string faction, int day, double need, double eaten)
    {
        var t = Of(faction);
        t.Need.TryAdd(day, 0);
        t.Eaten.TryAdd(day, 0);
        t.Need[day] += need;
        t.Eaten[day] += eaten;
    }

    /// <summary>
    /// What each node needed and ate, by day.
    /// </summary>
    readonly Dictionary<string, Dictionary<int, (double Need, double Eaten)>> _nodeFood = new(StringComparer.Ordinal);

    /// <summary>
    /// Records a node's day of eating.
    /// </summary>
    public void NodeAte(string node, int day, double need, double eaten)
    {
        if (!_nodeFood.TryGetValue(node, out var days)) _nodeFood[node] = days = [];
        days[day] = (need, eaten);
    }

    /// <summary>
    /// Share of its food a node ate over the <see cref="CollapseDays"/> days up to <paramref name="day"/> (all of it with no record).
    /// </summary>
    public double NodeFed(string node, int day)
    {
        if (!_nodeFood.TryGetValue(node, out var days)) return 1;

        var week = Enumerable.Range(day - CollapseDays + 1, CollapseDays).Select(d => days.GetValueOrDefault(d)).ToList();
        double need = week.Sum(w => w.Need);
        return need > 0 ? week.Sum(w => w.Eaten) / need : 1;
    }

    /// <summary>
    /// Records a muster.
    /// </summary>
    public void Mustered(string faction, int day) => Of(faction).LastMuster = day;

    /// <summary>
    /// Judges collapse at the end of the day.
    /// </summary>
    public void Judge(int day)
    {
        foreach (string f in _run.Majors)
        {
            var t = Of(f);
            double fed = Fed(t, day - CollapseDays + 1, day);
            if (day >= CollapseDays && fed < t.LowestFed)
            {
                t.LowestFed = fed;
                t.LowestDay = day;
            }

            if (t.StarvedAt is null && day >= CollapseDays && fed < CollapseFed && day - t.LastMuster >= CollapseMusterDays) t.StarvedAt = day;
        }
    }

    /// <summary>
    /// Share of its food a faction ate from day <paramref name="from"/> to <paramref name="to"/>.
    /// </summary>
    static double Fed(Tally t, int from, int to)
    {
        double need = 0, eaten = 0;
        for (int d = from; d <= to; d++)
        {
            need += t.Need.GetValueOrDefault(d);
            eaten += t.Eaten.GetValueOrDefault(d);
        }

        return need > 0 ? eaten / need : 1;
    }

    #endregion

    #region Raids

    /// <summary>
    /// A major at war sends its best five ready levies against a hostile major's node in range when its band day comes.
    /// </summary>
    void WarBand(string faction, int day)
    {
        if (day < _nextBand[faction]) return;

        _nextBand[faction] = day + BandEveryMin + Rng.Int(Roll(faction, day, 5), BandEveryMax - BandEveryMin + 1);
        if (_run.MusterOf(faction) is not { } muster) return;

        var band = _run.Network.Squads.People(muster)
            .Where(p => p.SquadType == TradeRun.Levy && p.State == PersonState.Ready)
            .OrderByDescending(p => p.Tier)
            .ThenBy(p => p.Id)
            .Take(TradeRun.SquadSize)
            .ToList();
        if (band.Count < TradeRun.SquadSize || BandTarget(faction, muster, day) is not { } target) return;

        _run.TakeCaravan(muster);
        double strength = Roads.BandStrength(faction, [.. band.Select(p => p.Tier)]);
        var party = Roads.March(PartyKind.Band, faction, strength, muster, target, day);
        party.Levies.AddRange(band.Select(p => p.Id));
        Of(_run.Owner(target)!).Bands++;
    }

    /// <summary>
    /// A war band reaches its target: it wins by its points against the town's guard and watch (<see cref="Beats"/>), carrying the spoils home;
    /// a lost band dies.
    /// </summary>
    void BandArrives(Roads.Party band, int day)
    {
        string? owner = _run.Owner(band.Target!);
        var levies = band.Levies.Select(_run.Network.Squads.Find).OfType<StockedPerson>().ToList();
        if (owner is null || !_run.Majors.Contains(owner) || levies.Count == 0) return;

        if (Beats(band.Strength, band.Target!, Roll(band.Target!, day, 6)))
        {
            Of(band.Side).SpoilsTaken += Win(band.Target!, day, Of(owner), band.Home);
            return;
        }

        foreach (var p in levies) _run.LoseLevy(p.Id);
        Of(band.Side).BandsLost++;
    }

    /// <summary>
    /// A node of a major <paramref name="faction"/> is at war with within <see cref="BandRange"/> days that has a working facility, weighted to the
    /// factions that have grown the most since the start; a faction fed under <see cref="BandSpares"/> over the last week is left alone.
    /// </summary>
    string? BandTarget(string faction, string muster, int day)
    {
        var options = _run.MajorNodes()
            .Where(n => _run.AtWar(faction, _run.Owner(n)!) && _run.Days(muster, n) <= BandRange && Working(n).Any())
            .Where(n => day < CollapseDays || FedAt(_run.Owner(n)!, day - 1) >= BandSpares)
            .Select(n => (Node: n, Weight: Grown(_run.Owner(n)!)))
            .OrderBy(o => o.Node, StringComparer.Ordinal)
            .ToList();
        return Pick(options, Roll(faction, day, 7));
    }

    /// <summary>
    /// A minor raider town may raid a working node of a major it preys on within <see cref="MinorRange"/> days, unless that major is fed under
    /// <see cref="BandSpares"/>.
    /// </summary>
    void MinorRaid(string raider, string[] victims, int day)
    {
        if (Rng.Float(Roll(raider, day, 8)) >= MinorChance) return;

        var options = _run.MajorNodes()
            .Where(n => victims.Contains(_run.Name(_run.Owner(n)!)) && _run.Days(raider, n) <= MinorRange && Working(n).Any())
            .Where(n => day < CollapseDays || FedAt(_run.Owner(n)!, day - 1) >= BandSpares)
            .Select(n => (Node: n, Weight: 1.0))
            .OrderBy(o => o.Node, StringComparer.Ordinal)
            .ToList();
        if (Pick(options, Roll(raider, day, 9)) is not { } target) return;

        string side = _run.Network.Node(raider)!.Owner!;
        Roads.March(PartyKind.Raider, side, Roads.HiredStrength(side, PartyKind.Raider), raider, target, day);
        Of(_run.Owner(target)!).Minors++;
    }

    /// <summary>
    /// Whether a minor faction preys on a major (it raids its towns and caravans).
    /// </summary>
    internal bool Preys(string minor, string major) =>
        Raiders.TryGetValue(_run.Name(minor), out var victims) && victims.Contains(_run.Name(major));

    /// <summary>
    /// Wild beasts or roaming bandits may raid a working node.
    /// </summary>
    void WildRaid(string node, int day)
    {
        if (!Working(node).Any() || Rng.Float(Roll(node, day, 11)) >= WildChance) return;

        var hit = Of(_run.Owner(node)!);
        hit.Wild++;
        if (Beats(SquadRoles.Spec(SquadRole.DesperateRaiders).Points, node, Roll(node, day, 12))) Win(node, day, hit, null);
    }

    /// <summary>
    /// The player's day while the plan runs: its own raid on the town it marked this morning (or an ambush on the other days), the minor raids,
    /// sabotage, road holds and assassinations it pays for.
    /// </summary>
    void PlayerRaids(int day)
    {
        if (Player is not { } plan || !Running(plan, day)) return;

        var hit = Of(plan.Faction);
        if (_personTarget is { } node)
        {
            hit.Player++;
            if (Beats(Roads.PlayerStrength, node, Roll(node, day, 13))) Win(node, day, hit, null, focus: true);
        }
        else if (plan.Does(PlayerActions.Ambush)) Ambush(plan.Faction, day, hit);

        string? town = plan.Pressure == Pressure.Campaign ? CampaignTown(plan) : null;
        if (plan.Pressure == Pressure.Campaign && town is null) return;

        if (plan.Does(PlayerActions.Hold)) HoldRoad(plan, town ?? Busiest(plan), day, 0, PartyKind.Ambusher);
        if (plan.Does(PlayerActions.Blockade)) HoldRoad(plan, town ?? Busiest(plan), day, 1, PartyKind.Blockader);
        if (plan.Does(PlayerActions.Contract)) Contracts(plan, town, day);
        if (plan.Does(PlayerActions.Sabotage) && (day - plan.From) % SabotageEvery == 0) Hire(plan, PartyKind.Saboteur, town, day);
        if (plan.Does(PlayerActions.Assassinate)) Assassinate(plan, town, day);
    }

    /// <summary>
    /// The town a campaign goes after: the one that imports the most food, kept until it flips, while fewer than <see cref="PlayerPlan.Towns"/> have.
    /// </summary>
    string? CampaignTown(PlayerPlan plan)
    {
        if (_campaignTown is { } town && _run.Owner(town) == plan.Faction) return town;
        if (Of(plan.Faction).TownsLost >= plan.Towns) return null;

        return _campaignTown = _run.HungriestNode(plan.Faction);
    }

    /// <summary>
    /// The town the campaign is on.
    /// </summary>
    string? _campaignTown;

    /// <summary>
    /// The faction's busiest town.
    /// </summary>
    string? Busiest(PlayerPlan plan) => _run.BusiestNode(plan.Faction);

    /// <summary>
    /// Keeps a party on one of the town's roads, busiest first (<paramref name="rank"/> 0 the busiest): the player's own squad, renewed daily, or a
    /// paid minor for <see cref="BlockadeDays"/> days, hired again once it is gone.
    /// </summary>
    void HoldRoad(PlayerPlan plan, string? town, int day, int rank, PartyKind kind)
    {
        if (town is null || Roads.Parties.Any(p => p.Kind == kind && p.Until > day)) return;

        var roads = _run.BusiestRoads(town);
        if (roads.Count <= rank) return;

        if (kind == PartyKind.Ambusher)
        {
            Roads.Hold(kind, TradeRun.PlayerSide, Roads.PlayerStrength, roads[rank], day, 1, plan.Faction);
            return;
        }

        if (HireNode(plan.Faction, town) is not { } camp) return;

        string side = _run.Network.Node(camp)!.Owner!;
        Roads.Hold(kind, side, Roads.HiredStrength(side, kind), roads[rank], day, BlockadeDays, plan.Faction);
        Of(plan.Faction).Contracts++;
    }

    /// <summary>
    /// Sends the day's paid minor raids: at the campaign's town, else each at the player's pick of the faction's towns.
    /// </summary>
    void Contracts(PlayerPlan plan, string? town, int day)
    {
        if ((day - plan.From) % ContractEvery != 0) return;

        for (int i = 0; i < plan.ContractsPerDay; i++) Hire(plan, PartyKind.Contractor, town, day);
    }

    /// <summary>
    /// Hires the minor raider nearest the target (one that preys on the faction first) and sends it walking there.
    /// </summary>
    void Hire(PlayerPlan plan, PartyKind kind, string? town, int day)
    {
        string? target = town ?? PlayerTarget(plan.Faction, day, null);
        if (target is null || HireNode(plan.Faction, target) is not { } camp) return;

        string side = _run.Network.Node(camp)!.Owner!;
        Roads.March(kind, side, Roads.HiredStrength(side, kind), camp, target, day, plan.Faction);
        if (kind == PartyKind.Assassin) Of(plan.Faction).Assassins++;
        else Of(plan.Faction).Contracts++;
    }

    /// <summary>
    /// The minor raider town nearest <paramref name="target"/>, preferring one that preys on <paramref name="faction"/>.
    /// </summary>
    string? HireNode(string faction, string target) => _raiderNodes
        .OrderBy(r => r.Victims.Contains(_run.Name(faction)) ? 0 : 1)
        .ThenBy(r => _run.Days(r.Node, target))
        .ThenBy(r => r.Node, StringComparer.Ordinal)
        .Select(r => r.Node)
        .FirstOrDefault();

    /// <summary>
    /// Hires an assassination squad once the target town can be flipped and none is on its way.
    /// </summary>
    void Assassinate(PlayerPlan plan, string? town, int day)
    {
        if (town is null || !Flippable(town, day) || Roads.Parties.Any(p => p.Kind == PartyKind.Assassin)) return;

        Hire(plan, PartyKind.Assassin, town, day);
    }

    /// <summary>
    /// Whether a town can be flipped: starving (under <see cref="StarvingFed"/> over <see cref="CollapseDays"/> days) and still recovering from a
    /// raid it lost within <see cref="RespawnDays"/> days (<paramref name="grace"/> more for a squad already on its way).
    /// </summary>
    bool Flippable(string town, int day, int grace = 0) =>
        NodeFed(town, day - 1) < StarvingFed && _lostAt.TryGetValue(town, out int at) && day - at <= RespawnDays + grace;

    /// <summary>
    /// A party reaches its target.
    /// </summary>
    internal void Arrived(Roads.Party party, int day)
    {
        if (_run.Owner(party.Target!) is not { } owner || !_run.Majors.Contains(owner)) return;

        switch (party.Kind)
        {
            case PartyKind.Band:
                BandArrives(party, day);
                break;
            case PartyKind.Raider:
                if (Beats(party.Strength, party.Target!, Roll(party.Side + party.Target, day, 10))) Win(party.Target!, day, Of(owner), null);
                break;
            case PartyKind.Contractor:
                if (Beats(party.Strength, party.Target!, Roll(party.Target!, day, 14 + (ulong)party.Id * 31)))
                    Win(party.Target!, day, Of(owner), null, focus: true);
                break;
            case PartyKind.Saboteur:
                Sabotage(party, owner, day);
                break;
            case PartyKind.Assassin:
                Assassin(party, owner, day);
                break;
        }
    }

    /// <summary>
    /// A paid saboteur wins by its points against the town's guard and watch (<see cref="Beats"/>) and wrecks the town's best facility (kitchens
    /// first); the stores are untouched and it
    /// keeps the facility's building goods as salvage.
    /// </summary>
    void Sabotage(Roads.Party party, string owner, int day)
    {
        var hit = Of(owner);
        if (!Beats(party.Strength, party.Target!, Roll(party.Target!, day, 19 + (ulong)party.Id * 31))) return;

        var facility = Working(party.Target!).OrderByDescending(f => Output(f) == EconomyCatalog.Food ? 2 : 1).ThenBy(f => f.Id).FirstOrDefault();
        hit.Won++;
        _lostAt[party.Target!] = day;
        if (facility is null) return;

        _run.Network.Economy.WreckFacility(facility.Id);
        hit.Wrecked++;
        var cost = _run.Network.Economy.Catalog.BuildFor(facility.Type);
        hit.Salvaged += cost.Bmat + cost.Plating + cost.Food + cost.Electronics + (cost.Others ?? []).Sum(g => g.Amount);
    }

    /// <summary>
    /// An assassination squad fights the town's leader and retinue (who always put up a fight) when the town can still be flipped; a win flips
    /// the town to the squad's side when it may hold it, else to an enemy that may.
    /// </summary>
    void Assassin(Roads.Party party, string owner, int day)
    {
        string town = party.Target!;
        if (!Flippable(town, day, grace: party.Until - party.Legs.FirstOrDefault().Day + 1)) return;

        var hit = Of(owner);
        hit.LeaderFights++;
        if (Rng.Float(Roll(town, day, 20)) >= Roads.WinChance(party.Strength, Roads.LeaderStrength(town))) return;

        if (_run.Flip(town, party.Side) is not { } taker) return;

        hit.Flipped.Add((day, _run.NodeName(town), taker));
        if (hit.TownsLost >= CollapseTowns && hit.CollapsedAt is null) hit.CollapsedAt = day;
    }

    /// <summary>
    /// A party on the road took a caravan: the buyers count it lost on the road, the sender counts the goods lost.
    /// </summary>
    internal void CaravanTaken(Roads.Party party, string source, IEnumerable<string> buyers, double units)
    {
        foreach (string b in buyers.Where(_run.Majors.Contains)) Of(b).RoadTaken++;
        if (_run.Majors.Contains(source)) Of(source).SpoilsLost += units;
        if (party.Kind == PartyKind.Ambusher) Of(Player!.Faction).Ambushed++;
    }

    /// <summary>
    /// A caravan beat off a party on the road and went on.
    /// </summary>
    internal void CaravanHeld(Roads.Party party, string source, IEnumerable<string> buyers)
    {
        foreach (string b in buyers.Where(_run.Majors.Contains)) Of(b).RoadHeld++;
    }

    /// <summary>
    /// The points a raid on a town has to beat: its ready city guard and watch (docs/squad-stock.md "Defences"); a raid that wins knocks the
    /// facility's workers out, not the defenders.
    /// </summary>
    internal double Defence(string node)
    {
        var catalog = _run.Network.Squads.Catalog;
        return _run.Network.Squads.People(node)
            .Where(p => p.State == PersonState.Ready && IsDefender(p.SquadType))
            .Sum(p => catalog.Find(p.SquadType)?.Worth(p.Tier) ?? 0);
    }

    /// <summary>
    /// Whether a squad type is a town's guard or watch.
    /// </summary>
    static bool IsDefender(string type) => type.StartsWith("role:", StringComparison.Ordinal)
        && (type.EndsWith(":" + SquadRole.CityGuard, StringComparison.Ordinal) || type.EndsWith(":" + SquadRole.CityWatch, StringComparison.Ordinal));

    /// <summary>
    /// Whether <paramref name="attack"/> points beat a town's defence on the dice <paramref name="roll"/>: by points, A / (A + D).
    /// </summary>
    bool Beats(double attack, string node, ulong roll) => Rng.Float(roll) < Roads.WinChance(attack, Defence(node));

    /// <summary>
    /// A faction's edge patrol fought a hostile party on its road: <paramref name="held"/> when it won.
    /// </summary>
    internal void PatrolFought(string faction, bool held)
    {
        if (!_run.Majors.Contains(faction)) return;

        if (held) Of(faction).PatrolWon++;
        else Of(faction).PatrolLost++;
    }

    /// <summary>
    /// A caravan reached a town being raided and was lost there.
    /// </summary>
    internal void CaravanStopped(string node, IEnumerable<string> buyers, double units)
    {
        foreach (string b in buyers.Where(_run.Majors.Contains)) Of(b).StoppedAtRaid++;
    }

    /// <summary>
    /// The player ambushes the biggest caravan on the road to the faction (food counts double) and keeps it.
    /// </summary>
    void Ambush(string faction, int day, Tally hit)
    {
        if (Rng.Float(Roll(faction, day, 16)) >= Roads.WinChance(Roads.PlayerStrength, Roads.RolePoints(faction, SquadRole.GuardedCaravan))) return;

        var taken = _run.Intercept(faction, (good, amount) => amount * (good == EconomyCatalog.Food ? 2 : 1));
        if (taken is not { } units) return;

        hit.Ambushed++;
        hit.SpoilsLost += units;
    }

    /// <summary>
    /// The player's pick: the node whose best facility carries the largest share of its faction's output of that good (kitchens count double,
    /// since food is what collapses a faction), with a bonus for a node that lost within <see cref="RepeatDays"/> (a win there wrecks).
    /// </summary>
    string? PlayerTarget(string faction, int day, Func<string, bool>? allowed)
    {
        var facilities = Facilities(faction).Where(f => f.State == FacilityState.Working).ToList();
        var made = facilities
            .GroupBy(Output)
            .ToDictionary(g => g.Key, g => (Total: g.Sum(f => f.MadeToday), Count: g.Count()), StringComparer.Ordinal);
        return facilities
            .Where(f => allowed is null || allowed(f.NodeId))
            .Select(f => (f.NodeId, Score: Share(f, made[Output(f)]) * (Output(f) == EconomyCatalog.Food ? 2 : 1) + (Repeat(f.NodeId, day) ? 1 : 0)))
            .OrderByDescending(s => s.Score)
            .ThenBy(s => s.NodeId, StringComparer.Ordinal)
            .Select(s => s.NodeId)
            .FirstOrDefault();
    }

    /// <summary>
    /// A facility's share of its faction's output of its good today (an even share when nothing was made).
    /// </summary>
    static double Share(FacilityInfo f, (double Total, int Count) made) => made.Total > 0 ? f.MadeToday / made.Total : 1.0 / made.Count;

    /// <summary>
    /// A won raid on <paramref name="node"/>: spoils from its stores (to <paramref name="home"/>'s stores when a major's band took them) and the
    /// workers of one working facility knocked out, or that facility wrecked when the node lost within <see cref="RepeatDays"/>, and its deposits
    /// dig nothing for <see cref="RespawnDays"/> days (the diggers are knocked out too). A focused raid hits the facility that carries the most;
    /// others pick one by chance. Returns the spoils.
    /// </summary>
    double Win(string node, int day, Tally hit, string? home, bool focus = false)
    {
        hit.Won++;
        double spoils = Spoils(node, day, home);
        hit.SpoilsLost += spoils;

        var working = Working(node).ToList();
        if (working.Count > 0)
        {
            var facility = focus ? working.OrderByDescending(f => Output(f) == EconomyCatalog.Food ? 2 : 1).ThenBy(f => f.Id).First()
                : working[Rng.Int(Roll(node, day, 15), working.Count)];
            if (Repeat(node, day) && Repeats == RepeatHit.Ransack)
            {
                _run.Network.Economy.HitWorkers(facility.Id, facility.Workers, RansackHours, 0);
                hit.Wrecked++;
            }
            else if (Repeat(node, day))
            {
                _run.Network.Economy.WreckFacility(facility.Id);
                hit.Wrecked++;
            }
            else
            {
                _run.Network.Economy.HitWorkers(facility.Id, facility.Workers, KnockOutHours, 0);
            }

            if (Sack) KnockOut(working.Where(f => f.Id != facility.Id));
        }

        foreach (var d in _run.Network.Economy.Deposits(node))
            _failed[(node, d.Good)] = Math.Max(_failed.GetValueOrDefault((node, d.Good)), day + RespawnDays);
        _lostAt[node] = day;
        return spoils;
    }

    /// <summary>
    /// Knocks out the workers of every facility given.
    /// </summary>
    void KnockOut(IEnumerable<FacilityInfo> facilities)
    {
        foreach (var f in facilities) _run.Network.Economy.HitWorkers(f.Id, f.Workers, KnockOutHours, 0);
    }

    /// <summary>
    /// Takes the spoils of a won raid from a node's stores; a major's band carries them home.
    /// </summary>
    double Spoils(string node, int day, string? home)
    {
        double total = 0;
        if (_run.Home(node) != node) return 0; // an estate keeps no stores of its own
        foreach (var (good, amount) in _run.Network.Economy.Goods(node).ToList())
        {
            double take = Sack ? amount * SackShare : Math.Min(amount * SpoilsShare, SpoilsCap);
            if (take <= 0.01 || _run.Network.Economy.TakeGoods(node, good, take) != EconomyResult.Done) continue;

            total += take;
            if (home is not null) _run.Deliver(day + _run.Days(node, home), home, good, take);
        }

        return total;
    }

    /// <summary>
    /// Whether a node lost a raid within <see cref="RepeatDays"/>.
    /// </summary>
    bool Repeat(string node, int day) => _lostAt.TryGetValue(node, out int at) && day - at <= RepeatDays;

    /// <summary>
    /// How much a faction has grown: working facilities now over at the start, at least a half.
    /// </summary>
    double Grown(string faction) => Math.Max(0.5, Facilities(faction).Count(f => f.State == FacilityState.Working) / (double)_startFacilities[faction]);

    /// <summary>
    /// A faction's facilities.
    /// </summary>
    IEnumerable<FacilityInfo> Facilities(string faction) => _run.FactionNodes(faction).SelectMany(_run.Network.Economy.Facilities);

    /// <summary>
    /// A node's working facilities with a ready worker.
    /// </summary>
    IEnumerable<FacilityInfo> Working(string node) =>
        _run.Network.Economy.Facilities(node).Where(f => f.State == FacilityState.Working && f.WorkersReady > 0);

    /// <summary>
    /// A facility's output good.
    /// </summary>
    string Output(FacilityInfo f) => _run.Network.Economy.Catalog.Facility(f.Type)!.Output;

    /// <summary>
    /// A weighted pick, or null when there is nothing to pick.
    /// </summary>
    static string? Pick(List<(string Node, double Weight)> options, ulong roll)
    {
        double sum = options.Sum(o => o.Weight);
        if (sum <= 0) return null;

        double at = Rng.Float(roll) * sum;
        foreach (var (node, weight) in options)
        {
            at -= weight;
            if (at < 0) return node;
        }

        return options[^1].Node;
    }

    /// <summary>
    /// A roll for an entity on a day for one purpose.
    /// </summary>
    internal ulong Roll(string entity, int day, ulong purpose) =>
        Rng.Hash(Rng.StableHash(entity), purpose, RngPurpose.Test, (ulong)day + _seed * SeedStride);

    /// <summary>
    /// The run's seed: 0 rolls the usual dice.
    /// </summary>
    readonly ulong _seed;

    /// <summary>
    /// How far apart two seeds' days are in the dice, far past any run's length.
    /// </summary>
    const ulong SeedStride = 1_000_003;

    #endregion

    #region Report

    /// <summary>
    /// Raid counts and the food curve of one faction.
    /// </summary>
    public sealed class Tally
    {
        /// <summary>
        /// Raids on it by majors' war bands, minor raiders, wild raiders, the player in person and the player's contracts.
        /// </summary>
        public int Bands, Minors, Wild, Player, Contracts;

        /// <summary>
        /// Raids on it won, facilities wrecked (or ransacked), deposit failures (not counting raided ones) and caravans lost.
        /// </summary>
        public int Won, Wrecked, DepositsFailed;

        /// <summary>
        /// Its own war bands lost, and caravans to it the player ambushed.
        /// </summary>
        public int BandsLost, Ambushed;

        /// <summary>
        /// Units of goods raiders took from it, units its bands took, and building goods saboteurs salvaged from its wrecks.
        /// </summary>
        public double SpoilsLost, SpoilsTaken, Salvaged;

        /// <summary>
        /// Caravans bound for it taken on the road, caravans bound for it that beat off an attack, and caravans lost at a town being raided.
        /// </summary>
        public int RoadTaken, RoadHeld, StoppedAtRaid;

        /// <summary>
        /// Assassination squads sent at it, and fights with a town's leader.
        /// </summary>
        public int Assassins, LeaderFights, PatrolWon, PatrolLost;

        /// <summary>
        /// Its towns flipped: the day, the town and who took it.
        /// </summary>
        public List<(int Day, string Town, string Taker)> Flipped { get; } = [];

        /// <summary>
        /// Towns it lost.
        /// </summary>
        public int TownsLost => Flipped.Count;

        /// <summary>
        /// The day it starved (the food rule), if it did.
        /// </summary>
        public int? StarvedAt;

        /// <summary>
        /// Food needed by day.
        /// </summary>
        public Dictionary<int, double> Need { get; } = [];

        /// <summary>
        /// Food eaten by day.
        /// </summary>
        public Dictionary<int, double> Eaten { get; } = [];

        /// <summary>
        /// The day of its last muster.
        /// </summary>
        public int LastMuster;

        /// <summary>
        /// Its lowest share of food over <see cref="CollapseDays"/> days, and the day.
        /// </summary>
        public double LowestFed = 1;

        /// <summary>
        /// The day of <see cref="LowestFed"/>.
        /// </summary>
        public int LowestDay;

        /// <summary>
        /// The day it lost its <see cref="CollapseTowns"/>th town, if it did.
        /// </summary>
        public int? CollapsedAt;
    }

    /// <summary>
    /// The tallies by faction.
    /// </summary>
    readonly Dictionary<string, Tally> _tally = new(StringComparer.Ordinal);

    /// <summary>
    /// A faction's tally.
    /// </summary>
    public Tally Of(string faction)
    {
        if (!_tally.TryGetValue(faction, out var t)) _tally[faction] = t = new Tally();
        return t;
    }

    /// <summary>
    /// Share of its food a faction ate over the last <see cref="CollapseDays"/> days up to <paramref name="day"/>.
    /// </summary>
    public double FedAt(string faction, int day) => Fed(Of(faction), day - CollapseDays + 1, day);

    /// <summary>
    /// The raid table for the whole run up to <paramref name="days"/>.
    /// </summary>
    public void Report(StringBuilder text, int days)
    {
        text.AppendLine("## Raids and shocks").AppendLine();
        if (Player is { } p)
            text.AppendLine($"The player presses on {_run.Name(p.Faction)} ({p.Pressure.ToString().ToLowerInvariant()}: {p.Actions.ToString().ToLowerInvariant()}) "
                + $"from day {p.From} for {p.Days} days.").AppendLine();
        text.AppendLine("| Faction | Raids on it (bands / minors / wild / player / contracts) | Won | Wrecked | Deposits failed "
            + "| Spoils lost / taken | Bands lost | Caravans ambushed | Lowest fed (7 days) | Fed at the end | Collapsed "
            + "| Caravans taken on the road / beat off / lost at a raid | Patrol fights won / lost | Leader fights | Towns lost | Starved |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        foreach (string f in _run.Majors)
        {
            var t = Of(f);
            text.AppendLine($"| {_run.Name(f)} | {t.Bands} / {t.Minors} / {t.Wild} / {t.Player} / {t.Contracts} | {t.Won} | {t.Wrecked} "
                + $"| {t.DepositsFailed} | {N(t.SpoilsLost)} / {N(t.SpoilsTaken)} | {t.BandsLost} | {t.Ambushed} "
                + $"| {Pct(t.LowestFed)} (day {t.LowestDay}) | {Pct(FedAt(f, days))} | {(t.CollapsedAt is { } c ? $"day {c}" : "no")} "
                + $"| {t.RoadTaken} / {t.RoadHeld} / {t.StoppedAtRaid} | {t.PatrolWon} / {t.PatrolLost} | {t.LeaderFights} | {Towns(t)} | {(t.StarvedAt is { } s ? $"day {s}" : "no")} |");
        }

        text.AppendLine();
        foreach (string f in _run.Majors.Where(f => Of(f).Salvaged > 0))
            text.AppendLine($"Saboteurs carried off {N(Of(f).Salvaged)} units of salvage from {_run.Name(f)}'s wrecked facilities.").AppendLine();
    }

    /// <summary>
    /// The towns a faction lost, for the report.
    /// </summary>
    static string Towns(Tally t) => t.TownsLost == 0 ? "0"
        : $"{t.TownsLost}: " + string.Join(", ", t.Flipped.Select(f => $"{f.Town} day {f.Day}"));

    /// <summary>
    /// A fraction as a whole percentage.
    /// </summary>
    static string Pct(double f) => (f * 100).ToString("0", CultureInfo.InvariantCulture) + "%";

    /// <summary>
    /// A number for the report.
    /// </summary>
    static string N(double value) => value.ToString("#,0", CultureInfo.InvariantCulture);

    #endregion
}
