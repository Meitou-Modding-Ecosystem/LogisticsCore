using System.Globalization;
using System.Text;
using Logistics.Core;
using Meitou.Simulation;

namespace Logistics.Core.Policy;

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
/// A stress test on one faction: from day <see cref="From"/> for <see cref="Days"/> days, every raid day a strong raid of <see cref="Extra"/>
/// points and a raid of <see cref="Player"/> points that fights to the end (0: none) hit its busiest town together.
/// </summary>
public sealed record StressPlan(string Faction, double Extra, double Player, int From, int Days);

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
    /// Days between two raids from one town, a major's or a minor raider's: about one raid a town every 3 days, when it has a ready squad, a
    /// target worth the risk and the food to send it. Towns take turns so each day's raids are spread.
    /// </summary>
    public const int RaidEvery = 3;

    /// <summary>
    /// Road days (at a weak caravan's pace) a war band travels to a target at most.
    /// </summary>
    public const double BandRange = 2.5;

    /// <summary>
    /// Road days (at a weak caravan's pace) a minor raider reaches.
    /// </summary>
    public const double MinorRange = 1.5;

    /// <summary>
    /// What a town still recovering from a lost raid is worth to raiders, as a share of what it would be worth.
    /// </summary>
    public const double RecoveringValue = 0.1;

    /// <summary>
    /// The share of each good a town held when it lost a raid that later raids can take until it has recovered.
    /// </summary>
    public const double RecoveringLoss = 0.1;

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
    public const double CollapseFed = Hunger.FactionStarvingFed;

    /// <summary>
    /// The window starving is judged over, and the days without a muster a starved faction has gone.
    /// </summary>
    public const int CollapseDays = Hunger.Days, CollapseMusterDays = 9;

    /// <summary>
    /// Days between two sabotage contracts, and the days a contracted blockade walks its road.
    /// </summary>
    public const int SabotageEvery = 3, BlockadeDays = 4;

    /// <summary>
    /// A town is starving under this share fed over <see cref="CollapseDays"/> days; starving and within <see cref="RespawnDays"/> of a lost raid
    /// (its people still recovering) it can be flipped by killing its leader.
    /// </summary>
    public const double StarvingFed = Hunger.TownStarvingFed;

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
    /// The last day each node lost a raid.
    /// </summary>
    readonly Dictionary<string, int> _lostAt = new(StringComparer.Ordinal);

    /// <summary>
    /// Days a node remembers the raids on it when judging its defence.
    /// </summary>
    public const int RaidMemoryDays = 14;

    /// <summary>
    /// The raids on each node over the last <see cref="RaidMemoryDays"/> days: the day and the raiders' points.
    /// </summary>
    readonly Dictionary<string, List<(int Day, double Points)>> _raidLog = new(StringComparer.Ordinal);

    /// <summary>
    /// Towns recovering from a lost raid: the day their workers are back, and what of each good later raids can still take.
    /// </summary>
    readonly Dictionary<string, (int Until, Dictionary<string, double> Left)> _recovering = new(StringComparer.Ordinal);

    /// <summary>
    /// The last day each node was hit by a contract.
    /// </summary>
    readonly Dictionary<string, int> _contractAt = new(StringComparer.Ordinal);

    /// <summary>
    /// Failed deposits: node and good, until which day.
    /// </summary>
    readonly Dictionary<(string Node, string Good), int> _failed = [];

    /// <summary>
    /// Towns under siege, by node: who sits on the town and with how many points, the faction it fights, the day it began and the last day it
    /// holds (<see cref="int.MaxValue"/>: until the defenders beat it off).
    /// </summary>
    readonly SortedDictionary<string, Siege> _sieges = new(StringComparer.Ordinal);

    /// <summary>
    /// A party sitting on a town (<see cref="Besiege"/>).
    /// </summary>
    sealed class Siege
    {
        public required string Side { get; init; }
        public required double Strength { get; set; }
        public required string Against { get; init; }
        public required int Since { get; init; }
        public required int Until { get; set; }
    }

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
        _crime = new Criminality(run, this);
    }

    /// <summary>
    /// Whether a faction (by name) is a minor raider.
    /// </summary>
    public static bool IsRaider(string name) => Raiders.ContainsKey(name);

    /// <summary>
    /// Criminality, made for every raid run.
    /// </summary>
    readonly Criminality _crime;

    /// <summary>
    /// Criminality, when the run has it (<see cref="TradeRun.UseCrime"/>).
    /// </summary>
    internal Criminality? Crime => _run.UseCrime ? _crime : null;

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
        foreach (string town in _recovering.Where(r => r.Value.Until <= day).Select(r => r.Key).ToList()) _recovering.Remove(town);
        _personTarget = null;
        if (Player is { } plan && Running(plan, day) && plan.Does(PlayerActions.Raid) && (day - plan.From) % PersonEvery == 0)
        {
            _personTarget = PlayerTarget(plan.Faction, day, null);
            if (_personTarget is not null) Roads.MarkRaided(_personTarget, day);
        }

        Roads.Move(day);
        HoldSieges(day);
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
        var towns = _run.StockNodes().ToList();
        for (int i = 0; i < towns.Count; i++)
        {
            if ((day + i) % RaidEvery == 0) WarBand(towns[i], day);
        }

        for (int i = 0; i < _raiderNodes.Count; i++)
        {
            if ((day + i) % RaidEvery == 0) MinorRaid(_raiderNodes[i].Node, _raiderNodes[i].Victims, day);
        }

        foreach (string node in _run.MajorNodes()) WildRaid(node, day);
        PlayerRaids(day);
        StressRaid(day);
    }

    /// <summary>
    /// The town the stress raids hit: the stressed faction's busiest town, kept while the faction holds it.
    /// </summary>
    string? _stressTown;

    /// <summary>
    /// A stress test (<see cref="TradeRun.Stress"/>): every <see cref="RaidEvery"/> days of the plan, a strong raid of
    /// <see cref="StressPlan.Extra"/> points and a raid of <see cref="StressPlan.Player"/> points that fights to the end hit the stressed
    /// faction's busiest town together, beside the town's usual raids; their points add up against all its defenders.
    /// </summary>
    internal void StressRaid(int day)
    {
        if (_run.Stress is not { } plan || day < plan.From || day >= plan.From + plan.Days || (day - plan.From) % RaidEvery != 0) return;
        if (_stressTown is null || _run.Owner(_stressTown) != plan.Faction) _stressTown = _run.BusiestNode(plan.Faction);
        if (_stressTown is not { } town) return;

        var hit = Of(plan.Faction);
        hit.StressRaids++;
        if (!Beats(plan.Extra + plan.Player, town, day, Roll(town, day, 40))) return;

        hit.StressWon++;
        Win(town, day, hit, null, focus: true);
        Besiege(town, StressSide, plan.Extra + plan.Player, plan.Faction, day, plan.From + plan.Days - 1);
    }

    /// <summary>
    /// The side a stress test's siege stands for (no faction: the test's raids are nobody's).
    /// </summary>
    const string StressSide = "stress";

    /// <summary>
    /// A concerted campaign's party that won a raid on a town stays and lays siege (a contracted raid, a stress raid): while it holds, the
    /// town's and its estates' food deposits give nothing, caravans neither leave for it nor set out from it, and those already on the way
    /// are lost at its gates as at a raid. A party already sitting there keeps the stronger of the two.
    /// </summary>
    void Besiege(string town, string side, double strength, string against, int day, int until)
    {
        if (_sieges.TryGetValue(town, out var siege))
        {
            siege.Strength = Math.Max(siege.Strength, strength);
            siege.Until = Math.Max(siege.Until, until);
            return;
        }

        _sieges[town] = new Siege { Side = side, Strength = strength, Against = against, Since = day, Until = until };
        Of(against).Sieges++;
    }

    /// <summary>
    /// Lays a siege of <paramref name="strength"/> points on a town from <paramref name="day"/> until it is beaten off (for tests).
    /// </summary>
    internal void LaySiege(string town, double strength, int day) => Besiege(town, "test", strength, _run.Owner(town)!, day, int.MaxValue);

    /// <summary>
    /// Whether a party sits on <paramref name="town"/> (or on the town an estate belongs to).
    /// </summary>
    internal bool Besieged(string town) => _sieges.ContainsKey(_run.Home(town));

    /// <summary>
    /// Each morning the defenders of a besieged town sally against the party on it, by points (<see cref="Beats"/>): beaten off, the siege
    /// ends and the party is gone; otherwise the town lost the fight again, and the siege keeps its food deposits idle and its gates shut for
    /// the day. A siege also ends past its last day or once the town's holder changes.
    /// </summary>
    void HoldSieges(int day)
    {
        foreach (var (town, siege) in _sieges.ToList())
        {
            if (day > siege.Until || _run.Owner(town) != siege.Against)
            {
                _sieges.Remove(town);
                continue;
            }

            if (!Beats(siege.Strength, town, day, Roll(town, day, 41)))
            {
                _sieges.Remove(town);
                Of(siege.Against).SiegesBroken++;
                continue;
            }

            Shut(town, day);
            Of(siege.Against).SiegeDays++;
        }
    }

    /// <summary>
    /// A held siege's day: the town lost a fight, caravans reaching it are lost, and its and its estates' food deposits give nothing.
    /// </summary>
    void Shut(string town, int day)
    {
        _lostAt[town] = day;
        Roads.MarkRaided(town, day);
        foreach (string node in _run.MajorNodes().Where(n => _run.Home(n) == town))
        {
            foreach (var d in _run.Network.Economy.Deposits(node).Where(d => d.Good == EconomyCatalog.Food))
                _failed[(node, d.Good)] = Math.Max(_failed.GetValueOrDefault((node, d.Good), int.MinValue), day);
        }
    }

    /// <summary>
    /// Share of its food a node ate over the <see cref="CollapseDays"/> days up to <paramref name="day"/> (<see cref="Hunger"/>).
    /// </summary>
    public double NodeFed(string node, int day) => _run.Hunger.TownFed(node, day);

    /// <summary>
    /// Records a muster.
    /// </summary>
    public void Mustered(string faction, int day) => Of(faction).LastMuster = day;

    /// <summary>
    /// Counts a faction's towns starving today and those that could be flipped tomorrow.
    /// </summary>
    void CountTowns(Tally t, string faction, int day)
    {
        foreach (string node in _run.FactionNodes(faction))
        {
            if (_run.Hunger.TownStarving(node, day)) t.TownStarvingDays++;
            if (Flippable(node, day + 1)) t.CouldFlipDays++;
        }
    }

    /// <summary>
    /// Judges collapse at the end of the day.
    /// </summary>
    public void Judge(int day)
    {
        foreach (string f in _run.Majors)
        {
            var t = Of(f);
            double fed = _run.Hunger.FactionFed(f, day);
            if (day >= CollapseDays && fed < t.LowestFed)
            {
                t.LowestFed = fed;
                t.LowestDay = day;
            }

            if (t.StarvedAt is null && day >= CollapseDays && fed < CollapseFed && day - t.LastMuster >= CollapseMusterDays) t.StarvedAt = day;
            CountTowns(t, f, day);
        }
    }

    #endregion

    #region Raids

    /// <summary>
    /// A major's town on its raid day sends a war band against the node at war in range that pays best: its own ready levies, joined by those
    /// of the faction's other towns within <see cref="BandRange"/> of the target (<see cref="Mass"/>). Or, when it pays more, its own levies
    /// hunt a smuggled caravan.
    /// </summary>
    void WarBand(string town, int day)
    {
        if (_run.Owner(town) is not { } faction || !_run.Majors.Contains(faction)) return;

        var away = Roads.Away();
        var own = _run.Levies.ReadyAt(town, away);
        if (own.Count == 0) return;

        Func<string, double> price = g => _run.Price(town, g);
        var best = BandTargets(faction, town)
            .Where(n => _run.Minors?.At(n) is not null || Working(n).Any())
            .Select(n => Mass(town, faction, own, n, away, price, day))
            .OfType<BandPlan>()
            .Where(m => m.Gain > 0)
            .OrderByDescending(m => m.Gain)
            .ThenBy(m => m.Target, StringComparer.Ordinal)
            .FirstOrDefault();
        double ownStrength = Strength(town, faction, own, 1, 0);
        if (BestHunt(faction, town, ownStrength) is { } hunt && hunt.Gain > (best?.Gain ?? 0))
        {
            Hunt(town, faction, own, ownStrength, hunt, day);
            return;
        }

        if (best is not null) Send(town, faction, best, day);
    }

    /// <summary>
    /// A war band put together for one target: the levies each town sends and the food each gives them, the band's points and its gain.
    /// </summary>
    sealed record BandPlan(string Target, List<(string Town, List<StockedPerson> People, double Food)> Parts, double Strength, double Gain);

    /// <summary>
    /// The war band <paramref name="town"/> would send against <paramref name="target"/>: its own ready levies, then each other town of the
    /// faction within <see cref="BandRange"/> of the target, nearest first, adding its ready levies while what they add to the chance to win
    /// times the loot is worth more than their food for the trip (at <paramref name="town"/>'s prices). A town that can't spare that food sends
    /// nobody; null when <paramref name="town"/> itself can't.
    /// </summary>
    BandPlan? Mass(string town, string faction, List<StockedPerson> own, string target, ISet<long> away, Func<string, double> price, int day)
    {
        double Food(string from, int heads) => heads * TradeRun.FoodPerHead * 2 * _run.Days(from, target);

        double ownFood = Food(town, own.Count);
        if (!_run.CanProvision(town, ownFood)) return null;

        double value = Loot(target, price) + Bonus(faction, target, day);
        double defence = Defence(target);
        var parts = new List<(string Town, List<StockedPerson> People, double Food)> { (town, own, ownFood) };
        var people = new List<StockedPerson>(own);
        double strength = Strength(town, faction, people, 1, 0);
        double gain = Roads.WinChance(strength, defence) * value;
        foreach (string helper in Helpers(town, faction, target))
        {
            var levies = _run.Levies.ReadyAt(helper, away);
            double food = Food(helper, levies.Count);
            if (levies.Count == 0 || !_run.CanProvision(helper, food)) continue;

            double more = Strength(town, faction, [.. people, .. levies], 1, 0);
            double gained = Roads.WinChance(more, defence) * value;
            if (gained - gain <= food * price(EconomyCatalog.Food)) continue;

            parts.Add((helper, levies, food));
            people.AddRange(levies);
            (strength, gain) = (more, gained);
        }

        return new BandPlan(target, parts, strength, gain);
    }

    /// <summary>
    /// The faction's other towns within <see cref="BandRange"/> of a target, nearest to it first.
    /// </summary>
    IEnumerable<string> Helpers(string town, string faction, string target) =>
        _run.StockNodes()
            .Where(n => n != town && _run.Owner(n) == faction && _run.RoadDays(n, target) <= BandRange)
            .OrderBy(n => _run.RoadDays(n, target))
            .ThenBy(n => n, StringComparer.Ordinal);

    /// <summary>
    /// Sends a war band: each town gives its levies their food, and the band marches from <paramref name="town"/>.
    /// </summary>
    void Send(string town, string faction, BandPlan band, int day)
    {
        foreach (var part in band.Parts) _run.Provision(part.Town, part.Food);
        _run.TakeCaravan(town);
        _run.Signatures?.BandExtra(town, spend: true);
        var party = Roads.March(PartyKind.Band, faction, band.Strength, town, band.Target, day);
        party.Levies.AddRange(band.Parts.SelectMany(p => p.People).Select(p => p.Id));
        Of(_run.Owner(band.Target)!).Bands++;
        if (band.Parts.Count > 1) Of(faction).Massed++;
    }

    /// <summary>
    /// The points a town's band fights with: its city raiders by its levies' tiers (the role's recruits with no band), times the signature goods
    /// at work there and <paramref name="factor"/>, plus the bands they bring and <paramref name="extra"/>.
    /// </summary>
    double Strength(string town, string faction, IReadOnlyList<StockedPerson>? band, double factor, double extra)
    {
        double points = Roads.BandStrength(faction, band is null ? [] : [.. band.Select(p => p.Tier)]);
        var signatures = _run.Signatures;
        return points * (signatures?.BandFactor(town) ?? 1) * factor + (signatures?.BandExtra(town, spend: false) ?? 0) + extra;
    }

    /// <summary>
    /// The nodes a major's band from a town may raid: towns of majors at war with it and capitals of minors hostile to it, within
    /// <see cref="BandRange"/> road days.
    /// </summary>
    IEnumerable<string> BandTargets(string faction, string town)
    {
        var towns = _run.MajorNodes().Where(n => _run.AtWar(faction, _run.Owner(n)!));
        var minors = _run.Minors?.All.Where(m => _run.Signatures!.Hostile(faction, m.Id)).Select(m => m.Capital) ?? [];
        return towns.Concat(minors).Where(n => _run.RoadDays(town, n) <= BandRange);
    }

    /// <summary>
    /// What a raid on a node is worth to a major beside its loot: for a minor's capital, what the minor took from it lately and (with
    /// <paramref name="held"/>) what the signature goods it holds are worth to the major.
    /// </summary>
    double Bonus(string faction, string node, int day, bool held = true)
    {
        if (_run.Minors?.At(node) is not { } m) return 0;

        return _run.Minors.Revenge(m.Id, faction, day) + (held ? _run.Signatures!.HeldWorth(m.Id, faction, day) : 0);
    }

    /// <summary>
    /// The smuggled signature good on the road a band could hunt for the most: the caravan, whom it carries for, and the band's gain (its value
    /// as raiders see it, markup included, times the chance to win and that the caravan doesn't get away).
    /// </summary>
    (long Trip, string Against, double Gain)? BestHunt(string faction, string town, double strength)
    {
        if (_run.Signatures is not { } signatures) return null;

        return signatures.Huntable(faction, town, BandRange)
            .Where(h => Roads.Carries(h.Trip))
            .Select(h => (h.Trip, h.Against, Gain: Roads.WinChance(strength, Roads.CaravanStrength(h.Trip)) * (1 - Roads.EscapeChance) * h.Value))
            .OrderByDescending(h => h.Gain)
            .ThenBy(h => h.Trip)
            .Select(h => ((long, string, double)?)h)
            .FirstOrDefault();
    }

    /// <summary>
    /// A town's band goes after a smuggled caravan on its roads.
    /// </summary>
    void Hunt(string town, string faction, List<StockedPerson> band, double strength, (long Trip, string Against, double Gain) hunt, int day)
    {
        if (!_run.Provision(town, band.Count * TradeRun.FoodPerHead * 2 * BandRange)) return;
        if (Roads.Hunt(faction, strength, town, hunt.Trip, hunt.Against, BandRange, day) is not { } party) return;

        _run.TakeCaravan(town);
        _run.Signatures?.BandExtra(town, spend: true);
        party.Levies.AddRange(band.Select(p => p.Id));
        Of(faction).Hunts++;
    }

    /// <summary>
    /// What a town's band would gain on its best raid now with its points times <paramref name="factor"/> plus <paramref name="extra"/>: the
    /// chance to win times the loot and revenge, at the town's prices (0 with no target). Held signature goods are left out: they are what this
    /// prices.
    /// </summary>
    internal double BandGain(string town, int day, double factor, double extra)
    {
        if (_run.Owner(town) is not { } faction || !_run.Majors.Contains(faction)) return 0;

        double strength = Strength(town, faction, _run.Levies.BandAt(town), factor, extra);
        return BandValues(faction, town, day)
            .Select(t => Roads.WinChance(strength, t.Defence) * t.Value)
            .DefaultIfEmpty(0)
            .Max();
    }

    /// <summary>
    /// The raids of the last <see cref="RaidMemoryDays"/> days by node, for the debug tools.
    /// </summary>
    internal IReadOnlyList<DebugRaid> RaidView(int day) =>
        [.. _raidLog
            .OrderBy(e => e.Key, StringComparer.Ordinal)
            .SelectMany(e => e.Value
                .Where(r => r.Day > day - RaidMemoryDays)
                .Select(r => new DebugRaid(e.Key, r.Day, r.Points, _lostAt.GetValueOrDefault(e.Key, int.MinValue) == r.Day)))];

    /// <summary>
    /// The day <see cref="_bandValues"/> holds.
    /// </summary>
    int _bandDay = -1;

    /// <summary>
    /// Each town's war band targets with their defence and worth (loot and bonus), as first priced today.
    /// </summary>
    readonly Dictionary<string, (double Defence, double Value)[]> _bandValues = new(StringComparer.Ordinal);

    /// <summary>
    /// The targets a town's war band could raid, each with its defence and what a won raid is worth to the band's faction; priced once a day,
    /// as signature goods' worth is (<see cref="Signatures.Worth"/>).
    /// </summary>
    (double Defence, double Value)[] BandValues(string faction, string town, int day)
    {
        if (_bandDay != day)
        {
            _bandDay = day;
            _bandValues.Clear();
        }

        if (_bandValues.TryGetValue(town, out var values)) return values;

        Func<string, double> price = g => _run.Price(town, g);
        return _bandValues[town] = [.. BandTargets(faction, town)
            .Where(n => _run.Minors?.At(n) is not null || Working(n).Any())
            .Select(n => (Defence(n), Loot(n, price) + Bonus(faction, n, day, held: false)))];
    }

    /// <summary>
    /// A war band reaches its target: it wins by its points against the town's guard and watch (<see cref="Beats"/>), carrying the spoils home;
    /// a lost band dies.
    /// </summary>
    void BandArrives(Roads.Party band, int day)
    {
        string? owner = _run.Owner(band.Target!);
        var levies = band.Levies.Select(_run.Network.Squads.Find).OfType<StockedPerson>().ToList();
        bool minor = _run.Minors?.At(band.Target!) is not null;
        if (owner is null || !_run.Majors.Contains(owner) && !minor || levies.Count == 0) return;

        if (Beats(band.Strength, band.Target!, day, Roll(band.Target!, day, 6)))
        {
            Of(band.Side).SpoilsTaken += Win(band.Target!, day, Of(owner), band.Home);
            if (minor) _run.Signatures?.Seize(owner, band.Side, day);
            foreach (var p in levies.Where(p => Rng.Float(Roll($"band:{p.Id}", day, 33)) < Casualties.WonToTheLast)) Lose(band.Side, p.Id, captured: false);
            return;
        }

        Retreat(band, levies, day);
        Of(band.Side).BandsLost++;
    }

    /// <summary>
    /// A beaten band retreats once about half of it is down (<see cref="Casualties.DownAtRetreat"/>): those left behind are dead
    /// (<see cref="Casualties.DeadOfLeftBehind"/>) or captured and jailed in the town, and lost to their faction; the rest get home out of
    /// action for <see cref="RespawnDays"/> days.
    /// </summary>
    void Retreat(Roads.Party band, List<StockedPerson> levies, int day)
    {
        int behind = Math.Min(levies.Count, (int)Math.Round(levies.Count * Casualties.DownAtRetreat, MidpointRounding.AwayFromZero));
        var order = levies.OrderBy(p => Roll($"band:{p.Id}", day, 34)).ToList();
        foreach (var p in order.Take(behind))
        {
            bool dead = Rng.Float(Roll($"band:{p.Id}", day, 35)) < Casualties.DeadOfLeftBehind;
            Lose(band.Side, p.Id, captured: !dead);
            if (!dead) Of(_run.Owner(band.Target!)!).Jailed++;
        }

        foreach (var p in order.Skip(behind)) _run.Network.Squads.KnockOut(p.Id, KnockOutHours);
    }

    /// <summary>
    /// A raider of a band is lost to its faction: dead, or captured.
    /// </summary>
    void Lose(string side, long id, bool captured)
    {
        _run.LoseLevy(id);
        if (captured) Of(side).Captured++;
        else Of(side).RaidersKilled++;
    }

    /// <summary>
    /// A minor raider town on its raid day raids what pays best (<see cref="BestLoot"/>, goods at catalogue price) within
    /// <see cref="MinorRange"/> days: a node of a major it preys on or, with treasuries, another minor's capital. With treasuries a raid is
    /// hired only when it promises more than its hire's food is worth.
    /// </summary>
    void MinorRaid(string raider, string[] victims, int day)
    {
        string side = _run.Network.Node(raider)!.Owner!;
        double strength = Roads.HiredStrength(side, PartyKind.Raider);
        var majors = _run.MajorNodes().Where(n => _run.Hostility is { } hostile ? hostile(_run.Owner(raider)!, _run.Owner(n)!)
            : victims.Contains(_run.Name(_run.Owner(n)!)));
        var targets = majors.Concat(MinorPrey(side)).Where(n => _run.RoadDays(raider, n) <= MinorRange);
        if (_run.Minors is { } minors)
        {
            HiredRaid(minors, side, raider, targets, strength, day);
            return;
        }

        if (BestLoot(targets, strength, CataloguePrice, Roll(raider, day, 9)) is not { } target) return;

        Roads.March(PartyKind.Raider, side, strength, raider, target, day);
        Of(_run.Owner(target)!).Minors++;
    }

    /// <summary>
    /// A minor with a treasury hires bandit raiders for the target and the number of squads that promise the most over their hire: squads are
    /// added while what one more adds to the chance to win times the loot is worth more than its <see cref="MinorFactions.HireCost"/>. It
    /// hires as many of them as it can pay for, and sends none when none pays.
    /// </summary>
    void HiredRaid(MinorFactions minors, string side, string raider, IEnumerable<string> targets, double squad, int day)
    {
        double hire = MinorFactions.HireCost * CataloguePrice(EconomyCatalog.Food);
        var best = targets
            .Where(n => _run.Minors?.At(n) is not null || Working(n).Any())
            .Select(n => (Target: n, Plan: HireSquads(n, squad, hire)))
            .Where(t => t.Plan.Net > 0)
            .OrderByDescending(t => t.Plan.Net)
            .ThenBy(t => t.Target, StringComparer.Ordinal)
            .FirstOrDefault();
        if (best.Target is null) return;

        int hired = 0;
        while (hired < best.Plan.Squads && minors.HireRaid(side)) hired++;
        if (hired == 0) return;

        if (minors.At(best.Target) is not null) minors.Of(side)!.AtMinors++;
        Roads.March(PartyKind.Raider, side, squad * hired, raider, best.Target, day);
        Of(_run.Owner(best.Target)!).Minors++;
        if (hired > 1) minors.Of(side)!.Massed++;
    }

    /// <summary>
    /// How many squads of <paramref name="squad"/> points a hired raid on <paramref name="target"/> takes, adding one while it adds more to the
    /// chance to win times the loot than its <paramref name="hire"/>, and what the raid then promises over its hire.
    /// </summary>
    internal (int Squads, double Net) HireSquads(string target, double squad, double hire)
    {
        double loot = Loot(target, CataloguePrice), defence = Defence(target);
        double Gain(int n) => Roads.WinChance(squad * n, defence) * loot;

        int squads = 1;
        while (squads < MaxHired && Gain(squads + 1) - Gain(squads) > hire) squads++;
        return (squads, Gain(squads) - squads * hire);
    }

    /// <summary>
    /// A bound on the squads one hired raid counts through (it stops far sooner: past the defence a squad adds next to nothing).
    /// </summary>
    const int MaxHired = 100;

    /// <summary>
    /// The capitals of the other minors a minor may raid (with treasuries; a minor raids another only when its loot pays best).
    /// </summary>
    IEnumerable<string> MinorPrey(string side) => _run.Minors?.All.Where(m => m.Id != side).Select(m => m.Capital) ?? [];

    /// <summary>
    /// The target that pays best: what a won raid would carry off (<see cref="Loot"/>) at <paramref name="price"/> plus its
    /// <paramref name="bonus"/>, times the chance to win by points; null when none has anything to take. Ties go to the dice.
    /// </summary>
    string? BestLoot(IEnumerable<string> targets, double strength, Func<string, double> price, ulong roll, Func<string, double>? bonus = null)
    {
        var paying = targets
            .Where(n => _run.Minors?.At(n) is not null || Working(n).Any())
            .Select(n => (Node: n, Win: Roads.WinChance(strength, Defence(n))))
            .Select(t => (t.Node, Gain: t.Win * (Loot(t.Node, price) + (bonus?.Invoke(t.Node) ?? 0))))
            .Where(t => t.Gain > 0)
            .OrderByDescending(t => t.Gain)
            .ThenBy(t => t.Node, StringComparer.Ordinal)
            .ToList();
        if (paying.Count == 0) return null;

        double best = paying[0].Gain;
        var tied = paying.TakeWhile(t => t.Gain >= best * (1 - 1e-9)).ToList();
        return tied[Rng.Int(roll, tied.Count)].Node;
    }

    /// <summary>
    /// What a won raid on a node would carry off (<see cref="Spoils"/>'s shares), valued at <paramref name="price"/>, a town still recovering
    /// at <see cref="RecoveringValue"/> of that; an estate keeps no stores.
    /// </summary>
    double Loot(string node, Func<string, double> price)
    {
        if (_run.Home(node) != node) return 0;

        double loot = _run.Network.Economy.Goods(node).Sum(g => Take(node, g.Key, g.Value) * price(g.Key));
        return _recovering.ContainsKey(node) ? loot * RecoveringValue : loot;
    }

    /// <summary>
    /// A good's catalogue price.
    /// </summary>
    double CataloguePrice(string good) => _run.Network.Economy.Catalog.Good(good)?.Cats ?? 0;

    /// <summary>
    /// Whether a minor faction preys on a major (it raids its towns and caravans).
    /// </summary>
    internal bool Preys(string minor, string major) => _run.Hostility is { } hostile ? hostile(minor, major)
        : Raiders.TryGetValue(_run.Name(minor), out var victims) && victims.Contains(_run.Name(major));

    /// <summary>
    /// Wild beasts or roaming bandits may raid a working node.
    /// </summary>
    void WildRaid(string node, int day)
    {
        if (!Working(node).Any() || Rng.Float(Roll(node, day, 11)) >= WildChance) return;

        var hit = Of(_run.Owner(node)!);
        hit.Wild++;
        if (Beats(SquadRoles.Spec(SquadRole.DesperateRaiders).Points, node, day, Roll(node, day, 12))) Win(node, day, hit, null);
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
            if (Beats(Roads.PlayerStrength, node, day, Roll(node, day, 13))) Win(node, day, hit, null, focus: true);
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
    /// A contract the debug tools buy (<c>lc contract</c>): the minor raider nearest <paramref name="target"/> raids it, sabotages its best
    /// facility, blockades its second busiest road for <see cref="BlockadeDays"/> days, or sends an assassination squad, against the town's holder.
    /// Returns what was sent.
    /// </summary>
    internal string Contract(PartyKind kind, string target, int day)
    {
        if (_run.Owner(target) is not { } faction) return "nobody holds the town.";
        if (HireNode(faction, target) is not { } camp) return "no minor raider can be hired.";

        string side = _run.Network.Node(camp)!.Owner!;
        double strength = Roads.HiredStrength(side, kind);
        if (kind == PartyKind.Blockader)
        {
            var roads = _run.BusiestRoads(target);
            if (roads.Count == 0) return "the town has no road with caravans to block.";

            var road = roads[Math.Min(1, roads.Count - 1)];
            Roads.Hold(kind, side, strength, road, day, BlockadeDays, faction);
            Of(faction).Contracts++;
            return $"{_run.Name(side)} blockade {_run.NodeName(road.Item1)} to {_run.NodeName(road.Item2)} for {BlockadeDays} days ({strength:N0} points).";
        }

        Roads.March(kind, side, strength, camp, target, day, faction);
        if (kind == PartyKind.Assassin) Of(faction).Assassins++;
        else Of(faction).Contracts++;
        return $"{_run.Name(side)} march from {_run.NodeName(camp)} ({kind}, {strength:N0} points), setting out tomorrow.";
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
    /// raid it lost within <see cref="RespawnDays"/> days. Only the player's attack or an assassination squad then flips it; news can tell
    /// the player it could fall.
    /// </summary>
    public bool CouldFlip(string town, int day) => Flippable(town, day);

    /// <summary>
    /// Records that <paramref name="town"/> lost a raid on <paramref name="day"/> (for tests).
    /// </summary>
    internal void LostRaid(string town, int day) => _lostAt[town] = day;

    /// <summary>
    /// <see cref="CouldFlip"/>, with <paramref name="grace"/> days more of the raid's recovery for a squad already on its way.
    /// </summary>
    bool Flippable(string town, int day, int grace = 0) =>
        NodeFed(town, day - 1) < StarvingFed && _lostAt.TryGetValue(town, out int at) && day - at <= RespawnDays + grace;

    /// <summary>
    /// A party reaches its target.
    /// </summary>
    internal void Arrived(Roads.Party party, int day, bool? won = null)
    {
        Forced = won;
        try
        {
            Judge(party, day);
        }
        finally
        {
            Forced = null;
        }
    }

    /// <summary>
    /// The outcome a dependent fought out in the world for the arrival being judged (<see cref="ILogisticsMod.SettleRaid"/>): every roll of
    /// that arrival comes out this way; null between arrivals and for the simulation's own.
    /// </summary>
    internal bool? Forced { get; private set; }

    /// <summary>
    /// Judges a party's arrival at its target (<see cref="Arrived"/>).
    /// </summary>
    void Judge(Roads.Party party, int day)
    {
        if (_run.Owner(party.Target!) is not { } owner) return;
        if (party.Kind == PartyKind.Band)
        {
            BandArrives(party, day);
            return;
        }

        if (party.Kind == PartyKind.Raider && _run.Minors?.At(party.Target!) is not null)
        {
            if (Beats(party.Strength, party.Target!, day, Roll(party.Side + party.Target, day, 10))) MinorWin(party, owner, day);
            return;
        }

        if (!_run.Majors.Contains(owner)) return;

        switch (party.Kind)
        {
            case PartyKind.Raider:
                if (Beats(party.Strength, party.Target!, day, Roll(party.Side + party.Target, day, 10))) MinorWin(party, owner, day);
                break;
            case PartyKind.Contractor:
                if (!Beats(party.Strength, party.Target!, day, Roll(party.Target!, day, 14 + (ulong)party.Id * 31))) break;

                Win(party.Target!, day, Of(owner), null, focus: true);
                Besiege(party.Target!, party.Side, party.Strength, owner, day, int.MaxValue);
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
    /// A minor's raiders won: the spoils go to the minor's capital (with treasuries; else they are lost) and a major remembers what it lost.
    /// </summary>
    void MinorWin(Roads.Party party, string owner, int day)
    {
        string? home = _run.Minors?.Capital(party.Side);
        Win(party.Target!, day, Of(owner), home);
        if (_run.Majors.Contains(owner)) _run.Minors?.Caused(party.Side, owner, _spoilsCats, day);
    }

    /// <summary>
    /// A paid saboteur wins by its points against the town's guard and watch (<see cref="Beats"/>) and wrecks the town's best facility (kitchens
    /// first); the stores are untouched and it
    /// keeps the facility's building goods as salvage.
    /// </summary>
    void Sabotage(Roads.Party party, string owner, int day)
    {
        var hit = Of(owner);
        if (!Beats(party.Strength, party.Target!, day, Roll(party.Target!, day, 19 + (ulong)party.Id * 31))) return;

        var facility = Working(party.Target!).OrderByDescending(f => Output(f) == EconomyCatalog.Food ? 2 : 1).ThenBy(f => f.Id).FirstOrDefault();
        hit.Won++;
        _lostAt[party.Target!] = day;
        if (facility is null || _run.Signatures?.NoWreck(party.Target!) == true) return;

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
        if (!(Forced ?? Rng.Float(Roll(town, day, 20)) < Roads.WinChance(party.Strength, Roads.LeaderStrength(town)))) return;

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
    /// Crime took a caravan on the road (<see cref="Criminality"/>): its buyers count it lost, its sender the goods.
    /// </summary>
    internal void CaravanTakenByCrime(string source, IEnumerable<string> buyers, double units)
    {
        foreach (string b in buyers.Where(_run.Majors.Contains)) Of(b).RoadCrime++;
        if (_run.Majors.Contains(source)) Of(source).SpoilsLost += units;
    }

    /// <summary>
    /// A caravan beat off a party on the road and went on.
    /// </summary>
    internal void CaravanHeld(Roads.Party party, string source, IEnumerable<string> buyers)
    {
        foreach (string b in buyers.Where(_run.Majors.Contains)) Of(b).RoadHeld++;
    }

    /// <summary>
    /// A weak caravan outran a party on the road and went on.
    /// </summary>
    internal void CaravanEvaded(Roads.Party party, IEnumerable<string> buyers)
    {
        foreach (string b in buyers.Where(_run.Majors.Contains)) Of(b).RoadEvaded++;
    }

    /// <summary>
    /// The points a raid on a town has to beat: all its ready defenders together (<see cref="DefenceSquads"/>) and the bands signature goods
    /// hired, times the goods at work there; a minor's capital its weak and strong squads (<see cref="MinorFactions.Defence"/>).
    /// </summary>
    internal double Defence(string node)
    {
        if (_run.Minors?.At(node) is not null) return _run.Minors.Defence(node);

        var signatures = _run.Signatures;
        return (_run.Defenders.Points(node) + (signatures?.DefenceExtra(node) ?? 0)) * (signatures?.DefenceFactor(node) ?? 1);
    }

    /// <summary>
    /// Whether <paramref name="attack"/> points beat a town's defence (its defenders fall by <see cref="Casualties"/>) on the dice <paramref name="roll"/>: by points, A / (A + D).
    /// </summary>
    bool Beats(double attack, string node, int day, ulong roll)
    {
        if (!_raidLog.TryGetValue(node, out var log)) _raidLog[node] = log = [];
        log.Add((day, attack));
        log.RemoveAll(r => r.Day <= day - RaidMemoryDays);

        bool won = Forced ?? Rng.Float(roll) < Roads.WinChance(attack, Defence(node));
        double dead = won ? Casualties.LostToTheLast : Casualties.WonAtRetreat;
        if (_run.Minors?.At(node) is not null) _run.Minors.Fought(node, won, dead, day, i => Rng.Float(Roll($"{node}:m{i}", day, 32)));
        else _run.Defenders.Fought(node, won, dead, id => Rng.Float(Roll($"{node}:{id}", day, 32)));
        return won;
    }

    /// <summary>
    /// The raids on a node over the last <see cref="RaidMemoryDays"/> days: the day and the raiders' points.
    /// </summary>
    internal IReadOnlyList<(int Day, double Points)> RaidsOn(string node, int day) =>
        _raidLog.TryGetValue(node, out var log) ? [.. log.Where(r => r.Day > day - RaidMemoryDays)] : [];

    /// <summary>
    /// A node's expected loss to raids over a week with <paramref name="defence"/> points of defenders, at its own prices: the raids on it over
    /// the last <see cref="RaidMemoryDays"/> days, scaled to a week, times the chance each would win against that defence, times what a lost
    /// raid costs: the workers' lost days (one working facility's output, by the mean, for <see cref="RespawnDays"/> days) and the spoils it
    /// would carry off now.
    /// </summary>
    internal double WeekLoss(string node, int day, double defence)
    {
        var raids = RaidsOn(node, day);
        var working = Working(node).ToList();
        if (raids.Count == 0 || working.Count == 0) return 0;

        double lose = raids.Average(r => Roads.WinChance(r.Points, defence));
        double lostDays = working.Average(f => f.MadeToday * _run.Price(node, Output(f))) * RespawnDays;
        double spoils = _run.Home(node) != node ? 0 : _run.Network.Economy.Goods(node).Sum(g => Take(node, g.Key, g.Value) * _run.Price(node, g.Key));
        double perLoss = lostDays + spoils;
        return raids.Count * 7.0 / RaidMemoryDays * lose * perLoss;
    }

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
    /// A won raid on <paramref name="node"/> (on a town still recovering from one, only what it may still lose is taken): spoils from its stores (to <paramref name="home"/>'s stores when a major's band took them) and the
    /// workers of one working facility knocked out (each dies at <see cref="Casualties.LostToTheLast"/> and is replaced), or that facility wrecked when the node lost within <see cref="RepeatDays"/>, and its deposits
    /// dig nothing for <see cref="RespawnDays"/> days (the diggers are knocked out too). A focused raid hits the facility that carries the most;
    /// others pick one by chance. Returns the spoils.
    /// </summary>
    double Win(string node, int day, Tally hit, string? home, bool focus = false)
    {
        hit.Won++;
        double spoils = Spoils(node, day, home);
        hit.SpoilsLost += spoils;
        if (_recovering.ContainsKey(node))
        {
            hit.RecoveringWon++;
            hit.RecoveringLost += spoils;
            return spoils;
        }

        var working = Working(node).ToList();
        if (working.Count > 0)
        {
            var facility = focus ? working.OrderByDescending(f => Output(f) == EconomyCatalog.Food ? 2 : 1).ThenBy(f => f.Id).First()
                : working[Rng.Int(Roll(node, day, 15), working.Count)];
            bool wreck = Repeat(node, day) && _run.Signatures?.NoWreck(node) != true;
            if (wreck && Repeats == RepeatHit.Ransack)
            {
                _run.Network.Economy.HitWorkers(facility.Id, facility.Workers, RansackHours, 0);
                hit.Wrecked++;
            }
            else if (wreck)
            {
                _run.Network.Economy.WreckFacility(facility.Id);
                hit.Wrecked++;
            }
            else
            {
                int dead = Enumerable.Range(0, facility.Workers).Count(i => Rng.Float(Roll($"{facility.Id}:{i}", day, 31)) < Casualties.LostToTheLast);
                _run.Network.Economy.HitWorkers(facility.Id, facility.Workers - dead, KnockOutHours, dead);
                hit.WorkersKilled += dead;
                if (dead > 0) _run.Signatures?.WorkersKilled(node, facility.Id, dead);
            }

            if (Sack) KnockOut(working.Where(f => f.Id != facility.Id));
        }

        foreach (var d in _run.Network.Economy.Deposits(node))
            _failed[(node, d.Good)] = Math.Max(_failed.GetValueOrDefault((node, d.Good)), day + RespawnDays);
        _lostAt[node] = day;
        Recover(node, day);
        return spoils;
    }

    /// <summary>
    /// A town that lost a raid recovers until its workers are back (<see cref="RespawnDays"/>): later raids can take only
    /// <see cref="RecoveringLoss"/> of each good it holds now.
    /// </summary>
    void Recover(string node, int day)
    {
        var left = _run.Network.Economy.Goods(node).ToDictionary(g => g.Key, g => g.Value * RecoveringLoss, StringComparer.Ordinal);
        _recovering[node] = (day + RespawnDays, left);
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
        _spoilsCats = 0;
        if (_run.Home(node) != node) return 0; // an estate keeps no stores of its own
        foreach (var (good, amount) in _run.Network.Economy.Goods(node).ToList())
        {
            double take = Take(node, good, amount);
            if (take <= 0.01 || _run.Network.Economy.TakeGoods(node, good, take) != EconomyResult.Done) continue;

            if (_recovering.TryGetValue(node, out var recovering)) recovering.Left[good] -= take;
            total += take;
            _spoilsCats += take * CataloguePrice(good);
            if (home is not null) _run.Deliver(day + _run.Days(node, home), home, good, take);
        }

        return total;
    }

    /// <summary>
    /// The last spoils taken (<see cref="Spoils"/>) at catalogue prices.
    /// </summary>
    double _spoilsCats;

    /// <summary>
    /// What a won raid takes of a good a node holds: <see cref="SpoilsShare"/> up to <see cref="SpoilsCap"/> (a sack <see cref="SackShare"/>),
    /// no more than a recovering town may still lose.
    /// </summary>
    double Take(string node, string good, double amount)
    {
        double take = Sack ? amount * SackShare : Math.Min(amount * SpoilsShare, SpoilsCap);
        return _recovering.TryGetValue(node, out var r) ? Math.Min(take, Math.Max(0, r.Left.GetValueOrDefault(good))) : take;
    }

    /// <summary>
    /// Whether a node lost a raid within <see cref="RepeatDays"/>.
    /// </summary>
    bool Repeat(string node, int day) => _lostAt.TryGetValue(node, out int at) && day - at <= RepeatDays;

    /// <summary>
    /// Whether a node lost a raid within the last <paramref name="days"/> days.
    /// </summary>
    internal bool LostWithin(string node, int day, int days) => _lostAt.TryGetValue(node, out int at) && day - at <= days;

    /// <summary>
    /// Whether a town is recovering from a lost raid (its workers aren't back).
    /// </summary>
    internal bool Recovering(string node) => _recovering.ContainsKey(node);

    /// <summary>
    /// Whether a node's deposit of a good has failed or its diggers are knocked out today.
    /// </summary>
    internal bool Failed(string node, string good, int day) => _failed.TryGetValue((node, good), out int until) && until >= day;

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
        /// Stress raids on the faction's busiest town, and how many won.
        /// </summary>
        public int StressRaids, StressWon;

        /// <summary>
        /// Bands it sent after smuggled caravans.
        /// </summary>
        public int Hunts;

        /// <summary>
        /// War bands it sent massed from more than one town.
        /// </summary>
        public int Massed;

        /// <summary>
        /// Sieges laid on its towns, days its towns stayed besieged, and sieges its defenders broke.
        /// </summary>
        public int Sieges, SiegeDays, SiegesBroken;

        /// <summary>
        /// Raids on it won, facilities wrecked (or ransacked), deposit failures (not counting raided ones) and caravans lost.
        /// </summary>
        public int Won, Wrecked, DepositsFailed;

        /// <summary>
        /// Its own war bands lost, and caravans to it the player ambushed.
        /// </summary>
        public int BandsLost, Ambushed;

        /// <summary>
        /// Raids won on its towns while they recovered from a lost raid, and the units those took.
        /// </summary>
        public int RecoveringWon;

        /// <summary>
        /// Units of goods taken by raids on its towns while they recovered.
        /// </summary>
        public double RecoveringLost;

        /// <summary>
        /// Its band raiders killed and captured, the workers raids killed in its towns, and raiders its towns jailed.
        /// </summary>
        public int RaidersKilled, Captured, WorkersKilled, Jailed;

        /// <summary>
        /// Units of goods raiders took from it, units its bands took, and building goods saboteurs salvaged from its wrecks.
        /// </summary>
        public double SpoilsLost, SpoilsTaken, Salvaged;

        /// <summary>
        /// Caravans bound for it taken on the road, caravans bound for it that beat off an attack, caravans lost at a town being raided, and
        /// caravans bound for it that crime took (<see cref="Criminality"/>).
        /// </summary>
        public int RoadTaken, RoadHeld, StoppedAtRaid, RoadCrime;

        /// <summary>
        /// Caravans bound for it that outran a party on the road.
        /// </summary>
        public int RoadEvaded;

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
        /// Town days spent starving, and town days a town could have been flipped (<see cref="CouldFlip"/>).
        /// </summary>
        public int TownStarvingDays, CouldFlipDays;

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
    public double FedAt(string faction, int day) => _run.Hunger.FactionFed(faction, day);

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
            + "| Caravans taken on the road / beat off / lost at a raid / to crime | Patrol fights won / lost | Leader fights | Towns lost | Starved | Town days starving / could flip |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        foreach (string f in _run.Majors)
        {
            var t = Of(f);
            text.AppendLine($"| {_run.Name(f)} | {t.Bands} / {t.Minors} / {t.Wild} / {t.Player} / {t.Contracts} | {t.Won} | {t.Wrecked} "
                + $"| {t.DepositsFailed} | {N(t.SpoilsLost)} / {N(t.SpoilsTaken)} | {t.BandsLost} | {t.Ambushed} "
                + $"| {Pct(t.LowestFed)} (day {t.LowestDay}) | {Pct(FedAt(f, days))} | {(t.CollapsedAt is { } c ? $"day {c}" : "no")} "
                + $"| {t.RoadTaken} / {t.RoadHeld} / {t.StoppedAtRaid} / {t.RoadCrime} | {t.PatrolWon} / {t.PatrolLost} | {t.LeaderFights} | {Towns(t)} | {(t.StarvedAt is { } s ? $"day {s}" : "no")} | {t.TownStarvingDays} / {t.CouldFlipDays} |");
        }

        text.AppendLine();
        foreach (string f in _run.Majors.Where(f => Of(f).Salvaged > 0))
            text.AppendLine($"Saboteurs carried off {N(Of(f).Salvaged)} units of salvage from {_run.Name(f)}'s wrecked facilities.").AppendLine();
        foreach (string f in _run.Majors.Where(f => Of(f).RoadEvaded > 0))
            text.AppendLine($"{N(Of(f).RoadEvaded)} weak caravans bound for {_run.Name(f)} outran a party on the road.").AppendLine();
        foreach (string f in _run.Majors.Where(f => Of(f).RecoveringWon > 0))
            text.AppendLine($"{N(Of(f).RecoveringWon)} won raids hit {_run.Name(f)}'s towns while they recovered and took {N(Of(f).RecoveringLost)} units.")
                .AppendLine();
        foreach (string f in _run.Majors.Where(f => _run.Levies.DefenceOf(f) > 0))
            text.AppendLine($"{_run.Name(f)} keeps {_run.Levies.DefenceOf(f)} paid defence squads ({_run.Levies.ShoddyOf(f)} in shoddy gear).").AppendLine();
        foreach (string f in _run.Majors.Where(f => Of(f).Sieges > 0))
            text.AppendLine($"{N(Of(f).Sieges)} sieges sat on {_run.Name(f)}'s towns for {N(Of(f).SiegeDays)} days; its defenders broke "
                + $"{N(Of(f).SiegesBroken)}.").AppendLine();
        foreach (string f in _run.Majors.Where(f => Of(f).Massed > 0))
            text.AppendLine($"{_run.Name(f)} massed {N(Of(f).Massed)} war bands from more than one town.").AppendLine();
        foreach (string f in _run.Majors.Where(f => _run.Defenders.Of(f).Lent > 0))
            text.AppendLine($"{_run.Name(f)} sent {N(_run.Defenders.Of(f).Lent)} squads of defenders to guard its towns that could flip.").AppendLine();
        foreach (string f in _run.Majors.Where(f => _run.Defenders.Of(f).Killed > 0 || Of(f).WorkersKilled > 0))
        {
            var d = _run.Defenders.Of(f);
            text.AppendLine($"Raids killed {N(d.Killed)} of {_run.Name(f)}'s defenders and {N(Of(f).WorkersKilled)} of its workers; it paid to replace "
                + $"{N(d.RaisedBack)} defenders and {N(_run.Defenders.Owed(f))} are not replaced yet.").AppendLine();
        }

        foreach (string f in _run.Majors.Where(f => Of(f).RaidersKilled + Of(f).Captured + Of(f).Jailed > 0))
            text.AppendLine($"{_run.Name(f)}'s bands lost {N(Of(f).RaidersKilled)} raiders killed and {N(Of(f).Captured)} captured; its towns jailed "
                + $"{N(Of(f).Jailed)} raiders.").AppendLine();

        if (_run.Stress is { } stress)
        {
            var s = Of(stress.Faction);
            text.AppendLine($"Stress on {_run.Name(stress.Faction)}: {N(s.StressRaids)} raids of {N(stress.Extra + stress.Player)} points "
                + $"({N(stress.Extra)} strong + {N(stress.Player)} to the end) on its busiest town, {N(s.StressWon)} won.").AppendLine();
        }

        int minorJailed = _run.Minors?.All.Sum(m => Of(m.Id).Jailed) ?? 0;
        if (minorJailed > 0) text.AppendLine($"Minor factions' capitals jailed {N(minorJailed)} raiders.").AppendLine();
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
