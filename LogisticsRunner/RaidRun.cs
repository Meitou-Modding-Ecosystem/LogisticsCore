using System.Globalization;
using System.Text;
using Logistics.Core;
using Meitou.Simulation;

namespace Logistics.Runner;

/// <summary>
/// Who presses on one faction in a raid run: the player in person, by contracts with minor factions, or both.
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
    /// The player cuts off the faction's busiest node: no caravan reaches it, leaves it or passes through it.
    /// </summary>
    Isolate,

    /// <summary>
    /// The player holds the one road the faction's trade uses most: caravans take the next road round, or don't go when there is none.
    /// </summary>
    Blockade,

    /// <summary>
    /// The player isolates the faction's busiest node: minor factions it pays assault the node from one road (their raids hit only that node)
    /// while its own squad holds the next road, so caravans on both roads stop.
    /// </summary>
    Siege,
}

/// <summary>
/// The player in a raid run: who it presses on, how, from which day and for how many days.
/// </summary>
public sealed record PlayerPlan(string Faction, Pressure Pressure, int From, int Days, int ContractsPerDay = 1);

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
    /// Chance a band of recruits wins, and what a band of elites adds on top.
    /// </summary>
    public const double BandWin = 0.4, BandWinElite = 0.4;

    /// <summary>
    /// Daily chance a minor raider town sends a raid, the road days it reaches, and its chance to win.
    /// </summary>
    public const double MinorChance = 0.03, MinorWin = 0.4;

    /// <summary>
    /// Road days a minor raider reaches.
    /// </summary>
    public const int MinorRange = 3;

    /// <summary>
    /// Daily chance wild beasts or roaming bandits raid one of a major's working nodes, and their chance to win.
    /// </summary>
    public const double WildChance = 0.01, WildWin = 0.3;

    /// <summary>
    /// Days between two of the player's own raids, and their chance to win.
    /// </summary>
    public const int PersonEvery = 2;

    /// <summary>
    /// Chance the player's own raid wins.
    /// </summary>
    public const double PersonWin = 0.9;

    /// <summary>
    /// Days between two rounds of contracts the player buys (<see cref="PlayerPlan.ContractsPerDay"/> each), and the days a node is safe from
    /// another contract.
    /// </summary>
    public const int ContractEvery = 1, ContractCooldown = 0;

    /// <summary>
    /// Chance a contracted raid wins.
    /// </summary>
    public const double ContractWin = 0.7;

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
    /// Chance a shipment of three road days or more is lost on the way.
    /// </summary>
    public const double CaravanLoss = 0.02;

    /// <summary>
    /// A faction has collapsed when it ate less than this share of its food over <see cref="CollapseDays"/> days and raised no squad in
    /// <see cref="CollapseMusterDays"/> days.
    /// </summary>
    public const double CollapseFed = 0.5;

    /// <summary>
    /// The window collapse is judged over.
    /// </summary>
    public const int CollapseDays = 7, CollapseMusterDays = 9;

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
    /// Whether a shipment is lost on the road.
    /// </summary>
    public bool Lost(int day, string from, string to, string good, int travelDays)
    {
        if (travelDays < 3 || Rng.Float(Roll(from + to + good, day, 4)) >= CaravanLoss) return false;

        Of(_run.Owner(to)!).CaravansLost++;
        return true;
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
    /// What the besieged city needed and ate each day.
    /// </summary>
    readonly Dictionary<int, (double Need, double Eaten)> _city = [];

    /// <summary>
    /// Records the besieged city's day of eating.
    /// </summary>
    public void CityAte(int day, double need, double eaten) => _city[day] = (need, eaten);

    /// <summary>
    /// The besieged city's lowest share fed over <see cref="CollapseDays"/> days, with the day it ended.
    /// </summary>
    (double Fed, int Day)? CityLowest()
    {
        (double Fed, int Day)? lowest = null;
        foreach (int day in _city.Keys.Where(d => _city.ContainsKey(d - CollapseDays + 1)).Order())
        {
            var week = Enumerable.Range(day - CollapseDays + 1, CollapseDays).Select(d => _city.GetValueOrDefault(d)).ToList();
            double need = week.Sum(w => w.Need);
            double fed = need > 0 ? week.Sum(w => w.Eaten) / need : 1;
            if (lowest is null || fed < lowest.Value.Fed) lowest = (fed, day);
        }

        return lowest;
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

            if (t.CollapsedAt is null && day >= CollapseDays && fed < CollapseFed && day - t.LastMuster >= CollapseMusterDays) t.CollapsedAt = day;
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
        double skill = band.Sum(p => (int)p.Tier) / (2.0 * band.Count);
        var hit = Of(_run.Owner(target)!);
        hit.Bands++;
        if (Rng.Float(Roll(target, day, 6)) < BandWin + BandWinElite * skill)
        {
            double spoils = Win(target, day, hit, muster);
            Of(faction).SpoilsTaken += spoils;
            return;
        }

        foreach (var p in band) _run.LoseLevy(p.Id);
        Of(faction).BandsLost++;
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

        var hit = Of(_run.Owner(target)!);
        hit.Minors++;
        if (Rng.Float(Roll(raider + target, day, 10)) < MinorWin) Win(target, day, hit, null);
    }

    /// <summary>
    /// Wild beasts or roaming bandits may raid a working node.
    /// </summary>
    void WildRaid(string node, int day)
    {
        if (!Working(node).Any() || Rng.Float(Roll(node, day, 11)) >= WildChance) return;

        var hit = Of(_run.Owner(node)!);
        hit.Wild++;
        if (Rng.Float(Roll(node, day, 12)) < WildWin) Win(node, day, hit, null);
    }

    /// <summary>
    /// The player's raids on its target faction while the plan runs: in person every <see cref="PersonEvery"/> days, contracts every
    /// <see cref="ContractEvery"/> days on a node no contract hit in <see cref="ContractCooldown"/> days.
    /// </summary>
    void PlayerRaids(int day)
    {
        if (Player is not { } plan || day < plan.From || day >= plan.From + plan.Days) return;

        int since = day - plan.From;
        var hit = Of(plan.Faction);
        bool person = plan.Pressure is Pressure.Person or Pressure.Both;
        if (person && since % PersonEvery == 0 && PlayerTarget(plan.Faction, day, null) is { } node)
        {
            hit.Player++;
            if (Rng.Float(Roll(node, day, 13)) < PersonWin) Win(node, day, hit, null, focus: true);
        }
        else if (person) Ambush(plan.Faction, day, hit);

        if (plan.Pressure is not (Pressure.Contract or Pressure.Both or Pressure.Siege) || since % ContractEvery != 0) return;

        for (int i = 0; i < plan.ContractsPerDay; i++)
        {
            var contracted = PlayerTarget(plan.Faction, day, n => Contractable(plan, n, day));
            if (contracted is null) return;

            _contractAt[contracted] = day;
            hit.Contracts++;
            if (Rng.Float(Roll(contracted, day, 14 + (ulong)i * 31)) < ContractWin) Win(contracted, day, hit, null, focus: true);
        }
    }

    /// <summary>
    /// The besieged city's lowest week of eating, for the report.
    /// </summary>
    string CityNote() => CityLowest() is { } low && _run.Besieged is { } city
        ? $" {_run.Network.Node(city)?.Name ?? city} ate {Pct(low.Fed)} of its food in its worst week (to day {low.Day})."
        : "";

    /// <summary>
    /// Whether a contract may hit a node: one no contract hit in <see cref="ContractCooldown"/> days, and in a siege only the besieged node.
    /// </summary>
    bool Contractable(PlayerPlan plan, string node, int day)
    {
        if (plan.Pressure == Pressure.Siege && node != _run.Besieged) return false;
        return day - _contractAt.GetValueOrDefault(node, int.MinValue / 2) >= ContractCooldown;
    }

    /// <summary>
    /// The player ambushes the biggest caravan on the road to the faction (food counts double) and keeps it.
    /// </summary>
    void Ambush(string faction, int day, Tally hit)
    {
        if (Rng.Float(Roll(faction, day, 16)) >= PersonWin) return;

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
    /// workers of one working facility knocked out, or that facility wrecked when the node lost within <see cref="RepeatDays"/>. A focused raid
    /// hits the facility that carries the most; others pick one by chance. Returns the spoils.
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
    ulong Roll(string entity, int day, ulong purpose) =>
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
        /// Raids on it won, facilities wrecked (or ransacked), deposit failures and caravans lost.
        /// </summary>
        public int Won, Wrecked, DepositsFailed, CaravansLost;

        /// <summary>
        /// Its own war bands lost, and caravans to it the player ambushed.
        /// </summary>
        public int BandsLost, Ambushed;

        /// <summary>
        /// Units of goods raiders took from it, and units its bands took.
        /// </summary>
        public double SpoilsLost, SpoilsTaken;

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
        /// The day it collapsed, if it did.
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
            text.AppendLine($"The player presses on {_run.Name(p.Faction)} ({p.Pressure.ToString().ToLowerInvariant()}) from day {p.From} for {p.Days} days."
                + (_run.SiegeNote is { } note ? $" {note}" : "") + CityNote()).AppendLine();
        text.AppendLine("| Faction | Raids on it (bands / minors / wild / player / contracts) | Won | Wrecked | Deposits failed | Caravans lost "
            + "| Spoils lost / taken | Bands lost | Caravans ambushed | Lowest fed (7 days) | Fed at the end | Collapsed |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        foreach (string f in _run.Majors)
        {
            var t = Of(f);
            text.AppendLine($"| {_run.Name(f)} | {t.Bands} / {t.Minors} / {t.Wild} / {t.Player} / {t.Contracts} | {t.Won} | {t.Wrecked} "
                + $"| {t.DepositsFailed} | {t.CaravansLost} | {N(t.SpoilsLost)} / {N(t.SpoilsTaken)} | {t.BandsLost} | {t.Ambushed} "
                + $"| {Pct(t.LowestFed)} (day {t.LowestDay}) | {Pct(FedAt(f, days))} | {(t.CollapsedAt is { } c ? $"day {c}" : "no")} |");
        }

        text.AppendLine();
    }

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
