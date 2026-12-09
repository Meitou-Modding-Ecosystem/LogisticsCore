using System.Text;
using Logistics.Core;

namespace Logistics.Core.Policy;

/// <summary>
/// The signature goods in a trade run (docs/balance-runner.md "Signature goods"): each maker makes them on a 14-day cycle and holds at most one
/// of each; a holder uses one at its best node when that is worth more than the best offer, else sells it; a buyer hostile to the seller buys
/// through smugglers at a markup; a sold good travels by caravan and can be taken on the road.
/// </summary>
public sealed class Signatures
{
    #region State

    /// <summary>
    /// The trade run.
    /// </summary>
    readonly TradeRun _run;

    /// <summary>
    /// Each signature good's maker faction id, for the makers on the map.
    /// </summary>
    readonly Dictionary<string, string> _maker = new(StringComparer.Ordinal);

    /// <summary>
    /// The signature goods each faction holds.
    /// </summary>
    readonly Dictionary<string, List<string>> _held = new(StringComparer.Ordinal);

    /// <summary>
    /// Each maker's share made towards the cycle's second good.
    /// </summary>
    readonly Dictionary<string, double> _accrued = new(StringComparer.Ordinal);

    /// <summary>
    /// One good in use at a node.
    /// </summary>
    sealed class Active
    {
        /// <summary>
        /// The good.
        /// </summary>
        public required Signature Good { get; init; }

        /// <summary>
        /// The stock node it works at.
        /// </summary>
        public required string Node { get; init; }

        /// <summary>
        /// The last day it works.
        /// </summary>
        public required int Until { get; init; }

        /// <summary>
        /// What it still has to give: captives' workers, a warband's one raid.
        /// </summary>
        public double Left { get; set; }
    }

    /// <summary>
    /// The goods in use.
    /// </summary>
    readonly List<Active> _active = [];

    /// <summary>
    /// A sold good on the road.
    /// </summary>
    sealed record Shipment(Signature Good, string Seller, string Buyer, string From, string Node, double Value, bool Smuggled);

    /// <summary>
    /// Sold goods on the road, by caravan.
    /// </summary>
    readonly Dictionary<long, Shipment> _shipments = [];

    /// <summary>
    /// What one faction did with signature goods.
    /// </summary>
    public sealed class Counts
    {
        /// <summary>
        /// Goods made, used, sold, bought, bought through smugglers, wasted (made while holding one nobody wanted).
        /// </summary>
        public int Made, Used, Sold, Bought, Smuggled, Wasted;

        /// <summary>
        /// Goods it lost on the road, took on the road, took from a beaten holder.
        /// </summary>
        public int LostOnRoad, TakenOnRoad, Seized;

        /// <summary>
        /// What it got for its sales and paid for its buys, in cats at the buyer's prices.
        /// </summary>
        public double Earned, Paid;

        /// <summary>
        /// Goods used, by name.
        /// </summary>
        public Dictionary<string, int> UsedBy { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>
    /// Counts by faction.
    /// </summary>
    readonly Dictionary<string, Counts> _counts = new(StringComparer.Ordinal);

    /// <summary>
    /// The signature goods of a trade run, for the makers <paramref name="run"/>'s map holds.
    /// </summary>
    public Signatures(TradeRun run)
    {
        _run = run;
        var owners = run.Network.Nodes().Where(n => n.Kind == NodeKind.Ownable && n.Owner is not null).Select(n => n.Owner!).Distinct().ToList();
        foreach (var good in SignatureCatalog.All)
        {
            if (owners.FirstOrDefault(o => run.Name(o) == good.Maker) is { } maker) _maker[good.Id] = maker;
        }
    }

    /// <summary>
    /// The counts of a faction.
    /// </summary>
    public Counts Of(string faction)
    {
        if (!_counts.TryGetValue(faction, out var c)) _counts[faction] = c = new Counts();
        return c;
    }

    /// <summary>
    /// The goods a faction holds.
    /// </summary>
    public IReadOnlyList<string> Held(string faction) => _held.GetValueOrDefault(faction) ?? [];

    /// <summary>
    /// The maker of a good, when it is on the map.
    /// </summary>
    internal string? MakerOf(string good) => _maker.GetValueOrDefault(good);

    #endregion

    #region Day

    /// <summary>
    /// The day: goods lost on the road are counted, spent goods end, goods in use work, makers make, holders use or sell.
    /// </summary>
    public void Day(int day)
    {
        foreach (long trip in _shipments.Keys.Where(t => !_run.OnRoad(t)).ToList()) Taken(trip, "", day);
        Tick(day);
        foreach (var (good, maker) in _maker) Make(SignatureCatalog.Of(good), maker, day);
        foreach (string faction in _held.Keys.ToList())
        {
            foreach (string good in Held(faction).ToList()) Consider(faction, SignatureCatalog.Of(good), day, forced: false);
        }
    }

    /// <summary>
    /// Spent goods end and the goods still in use do their day's work.
    /// </summary>
    internal void Tick(int day)
    {
        _active.RemoveAll(a => a.Until < day);
        foreach (var a in _active.ToList()) Work(a, day);
    }

    /// <summary>
    /// A maker makes one free at its capital on the cycle's first day, and one more once its capital has worked
    /// <see cref="SignatureCatalog.CycleWorkers"/> workers for a cycle (a minor: every day its capital isn't recovering from a lost raid).
    /// </summary>
    void Make(Signature good, string maker, int day)
    {
        if (Capital(maker) is not { } capital) return;

        if (day % SignatureCatalog.Cycle == 1) Receive(maker, good, day, made: true);
        double share = Math.Min(SignatureCatalog.CycleWorkers, Workers(maker, capital)) / (double)SignatureCatalog.CycleWorkers;
        _accrued[maker] = _accrued.GetValueOrDefault(maker) + share / SignatureCatalog.Cycle;
        if (_accrued[maker] < 1 - 1e-9) return;

        _accrued[maker] -= 1;
        Receive(maker, good, day, made: true);
    }

    /// <summary>
    /// A faction's capital: a major's muster, a minor's main holding.
    /// </summary>
    string? Capital(string faction) => _run.Majors.Contains(faction) ? _run.MusterOf(faction) : _run.Minors?.Capital(faction);

    /// <summary>
    /// The workers making a maker's good today: a major's ready workers at its capital, a minor's full crew unless its capital is recovering.
    /// </summary>
    int Workers(string maker, string capital)
    {
        if (!_run.Majors.Contains(maker)) return _run.Raids?.Recovering(capital) == true ? 0 : SignatureCatalog.CycleWorkers;

        return _run.Network.Economy.Facilities(capital).Where(f => f.State == FacilityState.Working).Sum(f => f.WorkersReady);
    }

    /// <summary>
    /// A faction gets a good; one it already holds of that good must be used or sold first (nothing wanted it: wasted).
    /// </summary>
    internal void Receive(string faction, Signature good, int day, bool made = false)
    {
        if (!_held.TryGetValue(faction, out var held)) _held[faction] = held = [];
        if (held.Contains(good.Id)) Consider(faction, good, day, forced: true);
        held.Add(good.Id);
        if (made) Of(faction).Made++;
    }

    /// <summary>
    /// A holder uses a good at its best node when that is worth more than the best offer, else sells it to the best buyer; with neither worth
    /// anything it keeps it, or loses it when <paramref name="forced"/>.
    /// </summary>
    void Consider(string faction, Signature good, int day, bool forced)
    {
        var (node, use) = _run.Majors.Contains(faction) ? BestUse(faction, good, day) : (null, 0);
        var sale = BestSale(faction, good, use, day);
        if (node is not null && use > 0 && use >= (sale?.Net ?? 0))
        {
            Use(faction, good, node, day);
            return;
        }

        if (sale is { } s && Sell(faction, good, s, day)) return;
        if (!forced) return;

        Drop(faction, good);
        Of(faction).Wasted++;
    }

    /// <summary>
    /// Takes a good out of a faction's holding.
    /// </summary>
    void Drop(string faction, Signature good) => _held.GetValueOrDefault(faction)?.Remove(good.Id);

    #endregion

    #region Use

    /// <summary>
    /// The faction's stock node where a good is worth most now, and that worth; none for a good the faction refuses.
    /// </summary>
    internal (string? Node, double Worth) BestUse(string faction, Signature good, int day)
    {
        if (good.Refused.Contains(_run.Name(faction))) return (null, 0);

        return _run.StockNodes()
            .Where(n => _run.Owner(n) == faction && !Blocked(good, n))
            .Select(n => (Node: (string?)n, Worth: Worth(good, n, day)))
            .OrderByDescending(x => x.Worth)
            .ThenBy(x => x.Node, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    /// <summary>
    /// Whether a node already has a good of the same kind, or of its group, at work.
    /// </summary>
    bool Blocked(Signature good, string node) =>
        _active.Any(a => a.Node == node && (a.Good.Effect == good.Effect || good.Group is not null && a.Good.Group == good.Group));

    /// <summary>
    /// Spends a good at a node.
    /// </summary>
    internal void Use(string faction, Signature good, string node, int day)
    {
        Drop(faction, good);
        var counts = Of(faction);
        counts.Used++;
        counts.UsedBy[good.Name] = counts.UsedBy.GetValueOrDefault(good.Name) + 1;
        var eco = _run.Network.Economy;
        switch (good.Effect)
        {
            case SignatureEffect.Lot:
                eco.AddGoods(node, good.Good!, good.Amount);
                return;
            case SignatureEffect.Fenced:
                if (DearestRaw(node) is { } raw) eco.AddGoods(node, raw, good.Amount);
                return;
            case SignatureEffect.Recruits:
                _run.Levies.AddRecruits(faction, node, (int)good.Amount, day);
                return;
            case SignatureEffect.Prosperity:
                _run.Levies.AddRecruits(faction, node, (int)good.Amount, day);
                break;
        }

        double left = good.Effect is SignatureEffect.Captives ? good.Amount : good.Effect is SignatureEffect.Warband ? 1 : 0;
        _active.Add(new Active { Good = good, Node = node, Until = day + good.Days - 1, Left = left });
        if (good.Effect is SignatureEffect.FastRebuild or SignatureEffect.CheapRebuild) HastenAll(node, good.Amount);
    }

    /// <summary>
    /// The raw good a node pays most for.
    /// </summary>
    string? DearestRaw(string node) => _run.Network.Economy.Catalog.Goods
        .Where(g => g.Tier == GoodTier.Raw)
        .OrderByDescending(g => _run.Price(node, g.Id))
        .ThenBy(g => g.Id, StringComparer.Ordinal)
        .Select(g => g.Id)
        .FirstOrDefault();

    /// <summary>
    /// Speeds up every rebuild under way at a node.
    /// </summary>
    void HastenAll(string node, double share)
    {
        foreach (var f in _run.Members(node).SelectMany(_run.Network.Economy.Facilities).Where(f => f.State == FacilityState.Building))
            _run.Network.Economy.Hasten(f.Id, share, SignatureCatalog.RebuildFloorDays * 24L);
    }

    /// <summary>
    /// A good in use does its day's work: deposits dig, facilities make more or need less.
    /// </summary>
    void Work(Active a, int day)
    {
        var eco = _run.Network.Economy;
        switch (a.Good.Effect)
        {
            case SignatureEffect.TempDeposit when !eco.IsCutOff(a.Node):
                eco.AddGoods(a.Node, a.Good.Good!, a.Good.Amount);
                break;
            case SignatureEffect.DepositBoost:
                foreach (var (good, amount) in Dug(a.Node, day)) eco.AddGoods(a.Node, good, amount * a.Good.Amount);
                break;
            case SignatureEffect.Labour:
                eco.AddGoods(a.Node, EconomyCatalog.Food, a.Good.Amount);
                break;
            default:
                foreach (var (good, amount) in Extra(a.Good, a.Node)) eco.AddGoods(a.Node, good, amount);
                break;
        }
    }

    /// <summary>
    /// What a node's and its estates' deposits dig today, by good (a failed or cut-off deposit digs nothing).
    /// </summary>
    IEnumerable<(string Good, double Amount)> Dug(string node, int day) => _run.Members(node)
        .Where(m => !_run.Network.Economy.IsCutOff(m) && !_run.Network.IsPenalized(m))
        .SelectMany(m => _run.Network.Economy.Deposits(m).Where(d => _run.Raids?.Failed(m, d.Good, day) != true))
        .Select(d => (d.Good, d.PerDay));

    /// <summary>
    /// What a facility good adds today at a node: more output, or plating its recipes no longer need.
    /// </summary>
    IEnumerable<(string Good, double Amount)> Extra(Signature good, string node)
    {
        var catalog = _run.Network.Economy.Catalog;
        foreach (var f in _run.Members(node).SelectMany(_run.Network.Economy.Facilities).Where(f => f.MadeToday > 0))
        {
            var type = catalog.Facility(f.Type)!;
            double plating = type.Inputs.SelectMany(i => i.Options).Where(o => o.Good == EconomyCatalog.Plating).Sum(o => o.PerOutput);
            string name = type.Name;
            switch (good.Effect)
            {
                case SignatureEffect.Refining when catalog.Good(type.Output)?.Tier == GoodTier.Processed:
                    yield return (type.Output, Math.Max(f.MadeToday * good.Amount, SignatureCatalog.RefiningFloor));
                    break;
                case SignatureEffect.OutputBoost when good.Facilities.Contains(f.Type):
                    yield return (type.Output, f.MadeToday * good.Amount);
                    break;
                case SignatureEffect.ExtraWeapons when name == "smithy":
                    yield return (type.Output, f.MadeToday * good.Amount);
                    break;
                case SignatureEffect.BoneArms when name is "smithy" or "armoury":
                    yield return (EconomyCatalog.Plating, f.MadeToday * plating * good.Amount);
                    break;
                case SignatureEffect.ShellArmour when name == "armoury":
                    yield return (EconomyCatalog.Plating, f.MadeToday * plating);
                    break;
            }
        }
    }

    #endregion

    #region Effects others ask about

    /// <summary>
    /// A wrecked facility at a node began its rebuild: engineers or copper alloy at work there shorten it, and copper gives back its share of
    /// the food.
    /// </summary>
    internal void Rebuilt(long facility, string node)
    {
        var eco = _run.Network.Economy;
        double share = RebuildShare(node);
        if (share < 1) eco.Hasten(facility, share, SignatureCatalog.RebuildFloorDays * 24L);
        double refund = EconomyCatalog.Rebuild.Food * (1 - BuildCostShare(node));
        if (refund > 0) eco.AddGoods(_run.Home(node), EconomyCatalog.Food, refund);
    }

    /// <summary>
    /// A new facility of <paramref name="type"/> began at a node: copper alloy at work there halves its days and gives back half its goods.
    /// </summary>
    internal void Built(string node, string type)
    {
        double share = BuildCostShare(node);
        if (share >= 1) return;

        var eco = _run.Network.Economy;
        var cost = eco.Catalog.BuildFor(type);
        foreach (var (good, amount) in cost.Goods()) eco.AddGoods(_run.Home(node), good, amount * (1 - share));
        if (eco.Facilities(node).Where(f => f.Type == type && f.State == FacilityState.Building).MaxBy(f => f.Id) is { } built)
            eco.Hasten(built.Id, share, SignatureCatalog.RebuildFloorDays * 24L);
    }

    /// <summary>
    /// The goods at work at a node's stock node.
    /// </summary>
    IEnumerable<Active> At(string node)
    {
        string home = _run.Home(node);
        return _active.Where(a => a.Node == home);
    }

    /// <summary>
    /// The factor on a node's defenders' points: Holy steel, cut stone, dread.
    /// </summary>
    public double DefenceFactor(string node) => At(node)
        .Where(a => a.Good.Effect is SignatureEffect.GearGrade or SignatureEffect.Walls or SignatureEffect.DefenderSkill)
        .Aggregate(1.0, (f, a) => f * (a.Good.Effect == SignatureEffect.DefenderSkill ? _run.Defenders.AttackFactor(node) : a.Good.Amount));

    /// <summary>
    /// Hired bands' points fighting at a node.
    /// </summary>
    public double DefenceExtra(string node) => At(node).Where(a => a.Good.Effect == SignatureEffect.HiredBand).Sum(a => a.Good.Amount);

    /// <summary>
    /// The factor on the points of a band leaving a node: Holy steel, ninja instructors.
    /// </summary>
    public double BandFactor(string node) => At(node)
        .Where(a => a.Good.Effect is SignatureEffect.GearGrade or SignatureEffect.RaiderSkill)
        .Aggregate(1.0, (f, a) => f * a.Good.Amount);

    /// <summary>
    /// Points joining a band leaving a node: hired bands, and a warband once (<paramref name="spend"/> spends it).
    /// </summary>
    public double BandExtra(string node, bool spend)
    {
        double extra = DefenceExtra(node);
        foreach (var a in At(node).Where(a => a.Good.Effect == SignatureEffect.Warband && a.Left > 0))
        {
            extra += a.Good.Amount;
            if (spend) a.Left = 0;
        }

        return extra;
    }

    /// <summary>
    /// The share of armour a node pays to raise and keep paid squads (Hive fabric).
    /// </summary>
    public double ArmourShare(string node) => At(node).Where(a => a.Good.Effect == SignatureEffect.LightArmour).Aggregate(1.0, (f, a) => f * a.Good.Amount);

    /// <summary>
    /// Whether paid squads at a node owe no drink upkeep (hashish and sake).
    /// </summary>
    public bool NoDrink(string node) => At(node).Any(a => a.Good.Effect == SignatureEffect.Prosperity);

    /// <summary>
    /// The factor on drill at a node.
    /// </summary>
    public double DrillFactor(string node) => At(node).Where(a => a.Good.Effect == SignatureEffect.Drill).Select(a => a.Good.Amount).DefaultIfEmpty(1).Max();

    /// <summary>
    /// The factor on the load of caravans leaving a node.
    /// </summary>
    public double LoadFactor(string node) => At(node).Where(a => a.Good.Effect == SignatureEffect.BigCaravans).Select(a => a.Good.Amount).DefaultIfEmpty(1).Max();

    /// <summary>
    /// The factor on the pace of caravans leaving a node.
    /// </summary>
    public double SpeedFactor(string node) => At(node).Where(a => a.Good.Effect == SignatureEffect.FastCaravans).Select(a => a.Good.Amount).DefaultIfEmpty(1).Max();

    /// <summary>
    /// Whether a node's facilities can't be wrecked (protection).
    /// </summary>
    public bool NoWreck(string node) => At(node).Any(a => a.Good.Effect == SignatureEffect.Protection);

    /// <summary>
    /// The share of its days a rebuild at a node takes (engineers, copper alloy), 1 with none.
    /// </summary>
    public double RebuildShare(string node) =>
        At(node).Where(a => a.Good.Effect is SignatureEffect.FastRebuild or SignatureEffect.CheapRebuild).Select(a => a.Good.Amount).DefaultIfEmpty(1).Min();

    /// <summary>
    /// The share of its cost a rebuild or new facility at a node pays (copper alloy), 1 with none.
    /// </summary>
    public double BuildCostShare(string node) =>
        At(node).Where(a => a.Good.Effect == SignatureEffect.CheapRebuild).Select(a => a.Good.Amount).DefaultIfEmpty(1).Min();

    /// <summary>
    /// Workers killed at a node: captives at work there bring them back at once, free, while they last.
    /// </summary>
    public void WorkersKilled(string node, long facility, int dead)
    {
        foreach (var a in At(node).Where(a => a.Good.Effect == SignatureEffect.Captives && a.Left >= 1))
        {
            int back = _run.Network.Economy.Revive(facility, Math.Min(dead, (int)a.Left));
            a.Left -= back;
            dead -= back;
            if (dead <= 0) return;
        }
    }

    #endregion

    #region Worth

    /// <summary>
    /// What a good would deliver now at a node, in cats at the node's prices (docs/balance-runner.md "Signature goods", "Priced"); priced once
    /// a day.
    /// </summary>
    internal double Worth(Signature good, string node, int day)
    {
        if (_worthDay != day)
        {
            _worthDay = day;
            _worth.Clear();
        }

        if (_worth.TryGetValue((good.Id, node), out double worth)) return worth;

        return _worth[(good.Id, node)] = WorthNow(good, node, day);
    }

    /// <summary>
    /// The day <see cref="_worth"/> holds.
    /// </summary>
    int _worthDay = -1;

    /// <summary>
    /// Each good's worth at each node, as first priced today.
    /// </summary>
    readonly Dictionary<(string Good, string Node), double> _worth = [];

    /// <summary>
    /// What a good would deliver now at a node (<see cref="Worth"/>, uncached).
    /// </summary>
    double WorthNow(Signature good, string node, int day)
    {
        double days = good.Days;
        return good.Effect switch
        {
            SignatureEffect.Lot => good.Amount * Price(node, good.Good!),
            SignatureEffect.Fenced => DearestRaw(node) is { } raw ? good.Amount * Price(node, raw) : 0,
            SignatureEffect.TempDeposit => good.Amount * days * Price(node, good.Good!),
            SignatureEffect.DepositBoost => Dug(node, day).Sum(d => d.Amount * Price(node, d.Good)) * good.Amount * days,
            SignatureEffect.Labour => good.Amount * days * Price(node, EconomyCatalog.Food),
            SignatureEffect.Refining or SignatureEffect.OutputBoost or SignatureEffect.ExtraWeapons or SignatureEffect.BoneArms
                or SignatureEffect.ShellArmour => Extra(good, node).Sum(x => x.Amount * Price(node, x.Good)) * days,
            SignatureEffect.GearGrade => Defending(node, day, good.Amount, 0, days) + Raiding(node, day, good.Amount, 0, days / RaidRun.RaidEvery),
            SignatureEffect.Walls => Defending(node, day, good.Amount, 0, days),
            SignatureEffect.DefenderSkill => Defending(node, day, _run.Defenders.AttackFactor(node), 0, days),
            SignatureEffect.RaiderSkill => Raiding(node, day, good.Amount, 0, days / RaidRun.RaidEvery),
            SignatureEffect.HiredBand => Defending(node, day, 1, good.Amount, days) + Raiding(node, day, 1, good.Amount, days / RaidRun.RaidEvery),
            SignatureEffect.Warband => Raiding(node, day, 1, good.Amount, 1),
            SignatureEffect.Drill => Drilled(node, good.Amount - 1, days),
            SignatureEffect.LightArmour => _run.Levies.ArmourDue(node, days) * (1 - good.Amount) * Price(node, EconomyCatalog.Id("armour")),
            SignatureEffect.Prosperity => Recruited(node, good.Amount) + _run.Levies.DrinkDue(node, days) * Price(node, EconomyCatalog.Id("drink")),
            SignatureEffect.Recruits => Recruited(node, good.Amount),
            SignatureEffect.FastRebuild => Rebuilt(node, good.Amount, cheap: false),
            SignatureEffect.CheapRebuild => Rebuilt(node, good.Amount, cheap: true),
            SignatureEffect.Protection => Protected(node, day),
            SignatureEffect.Captives => CaptivesWorth(node, good.Amount, day),
            SignatureEffect.FastCaravans => Carried(node, day, 1 - 1 / good.Amount, risk: true) * days,
            SignatureEffect.BigCaravans => Carried(node, day, 1 - 1 / good.Amount, risk: false) * days,
            _ => 0,
        };
    }

    /// <summary>
    /// A good's price at a node.
    /// </summary>
    double Price(string node, string good) => _run.Price(node, good);

    /// <summary>
    /// The raid losses a node saves over <paramref name="days"/> with its defenders' points times <paramref name="factor"/> plus
    /// <paramref name="extra"/>.
    /// </summary>
    double Defending(string node, int day, double factor, double extra, double days)
    {
        if (_run.Raids is not { } raids) return 0;

        double now = raids.Defence(node);
        double saved = raids.WeekLoss(node, day, now) - raids.WeekLoss(node, day, now * factor + extra);
        return Math.Max(0, saved) * days / 7;
    }

    /// <summary>
    /// What a node's war bands gain over <paramref name="raids"/> raids with their points times <paramref name="factor"/> plus
    /// <paramref name="extra"/>.
    /// </summary>
    double Raiding(string node, int day, double factor, double extra, double raids)
    {
        if (_run.Raids is not { } run) return 0;

        return Math.Max(0, run.BandGain(node, day, factor, extra) - run.BandGain(node, day, 1, 0)) * raids;
    }

    /// <summary>
    /// The drink a node saves on veterans drill makes instead: its levies' extra promotions over <paramref name="days"/>.
    /// </summary>
    double Drilled(string node, double more, double days)
    {
        double promotions = _run.Network.Squads.People(node)
            .Where(p => p.SquadType == TradeRun.Levy)
            .Sum(p => p.Tier switch { Tier.Recruit => TradeRun.DrillVeteran, Tier.Veteran => TradeRun.DrillElite, _ => 0 });
        return promotions * more * days * TradeRun.VeteranDrink * Price(node, EconomyCatalog.Id("drink"));
    }

    /// <summary>
    /// The muster food recruits save.
    /// </summary>
    double Recruited(string node, double heads) => heads * LevySquads.RaiseFood * Price(node, EconomyCatalog.Food);

    /// <summary>
    /// What faster (and, for copper, cheaper) rebuilds save at a node now: the days saved on each wrecked or rebuilding facility at its
    /// output cap, and copper's half of the rebuild food.
    /// </summary>
    double Rebuilt(string node, double share, bool cheap)
    {
        var eco = _run.Network.Economy;
        double factor = eco.FactionFactor(_run.Owner(node));
        double full = (EconomyCatalog.Rebuild.MinDays + EconomyCatalog.Rebuild.MaxDays) / 2.0 * factor;
        double saved = full - Math.Max(SignatureCatalog.RebuildFloorDays, full * share);
        double worth = 0;
        foreach (var f in _run.Members(node).SelectMany(eco.Facilities).Where(f => f.State is FacilityState.Wrecked or FacilityState.Building))
        {
            var type = eco.Catalog.Facility(f.Type)!;
            worth += Math.Max(0, saved) * type.CapPerDay * Price(node, type.Output);
            if (cheap && f.State == FacilityState.Wrecked) worth += EconomyCatalog.Rebuild.Food * (1 - share) * Price(node, EconomyCatalog.Food);
        }

        return worth;
    }

    /// <summary>
    /// What protection saves at a node: the wrecks its raids would cause over 14 days (lost raids past the first in a week), each costing the
    /// rebuild food and its days at a mean facility's output.
    /// </summary>
    double Protected(string node, int day)
    {
        if (_run.Raids is not { } raids) return 0;

        var log = raids.RaidsOn(node, day);
        var working = _run.Network.Economy.Facilities(node).Where(f => f.State == FacilityState.Working).ToList();
        if (log.Count == 0 || working.Count == 0) return 0;

        double defence = raids.Defence(node);
        double perWeek = log.Count * 7.0 / RaidRun.RaidMemoryDays * log.Average(r => Roads.WinChance(r.Points, defence));
        double wrecks = 2 * Math.Max(0, perWeek - 1 + Math.Exp(-perWeek));
        double days = (EconomyCatalog.Rebuild.MinDays + EconomyCatalog.Rebuild.MaxDays) / 2.0;
        double output = working.Average(f => f.MadeToday * Price(node, _run.Network.Economy.Catalog.Facility(f.Type)!.Output));
        return wrecks * (EconomyCatalog.Rebuild.Food * Price(node, EconomyCatalog.Food) + days * output);
    }

    /// <summary>
    /// Captives' worth: the workers plus the production the node could lose over 3 days; doubled when it lost a raid lately, tripled with no
    /// defenders left but its workers alive, quadrupled while its workers are dead.
    /// </summary>
    double CaptivesWorth(string node, double heads, int day)
    {
        var eco = _run.Network.Economy;
        var facilities = _run.Members(node).SelectMany(eco.Facilities).ToList();
        double workers = heads * EconomyCatalog.ReplacementFood * Price(node, EconomyCatalog.Food);
        double output = facilities.Sum(f => f.MadeToday * Price(node, eco.Catalog.Facility(f.Type)!.Output)) * RaidRun.RespawnDays;
        double times = facilities.Any(f => eco.Dead(f.Id) > 0) ? 4
            : _run.Raids is { } raids && raids.Defence(node) <= 0 ? 3
            : _run.Raids?.LostWithin(node, day, RaidRun.RepeatDays) == true ? 2
            : 1;
        return (workers + output) * times;
    }

    /// <summary>
    /// What a node's caravans save a day with <paramref name="share"/> fewer trips (bigger loads) or days (faster walks): the escort's food,
    /// and for faster walks the cargo the road would take in the days saved.
    /// </summary>
    double Carried(string node, int day, double share, bool risk)
    {
        var (perDay, full, value, lost, days) = _run.TripStats(node, day);
        double escort = SquadRoles.Spec(SquadRole.WeakCaravan).Heads * TradeRun.FoodPerHead * days * Price(node, EconomyCatalog.Food);
        return risk ? perDay * share * (escort + value * lost) : full * share * escort;
    }

    #endregion

    #region Trade

    /// <summary>
    /// The best sale of a good: the buyer, the node it would use it at, what it is worth to it, and its net after any markup.
    /// </summary>
    internal sealed record Sale(string Buyer, string Node, double Worth, double Net, bool Smuggled, double Reserve);

    /// <summary>
    /// The buyer that would pay most for a good, after the smugglers' markup when it is hostile to the seller: none that already holds or awaits
    /// one, refuses it, or can't have it (a band through smugglers; anything from a minor that trades with nobody).
    /// </summary>
    Sale? BestSale(string seller, Signature good, double reserve, int day)
    {
        if (SignatureCatalog.TradesWithNobody(_run.Name(seller))) return null;

        Sale? best = null;
        foreach (string buyer in _run.Majors.Where(b => b != seller && !Held(b).Contains(good.Id) && !Awaits(b, good)))
        {
            if (Offer(seller, buyer, good, day) is not { } offer) continue;

            if (offer.Net > reserve && (best is null || offer.Net > best.Net)) best = offer with { Reserve = reserve };
        }

        return best;
    }

    /// <summary>
    /// What a buyer would offer a seller for a good: what it is worth at the buyer's best node, less the smugglers' markup when the two are
    /// hostile; none when it is worth nothing to the buyer, the buyer refuses it, it is a band and they are hostile, or the seller trades with
    /// nobody.
    /// </summary>
    internal Sale? Offer(string seller, string buyer, Signature good, int day)
    {
        if (SignatureCatalog.TradesWithNobody(_run.Name(seller))) return null;

        bool hostile = Hostile(seller, buyer);
        if (hostile && good.Band) return null;
        if (BestUse(buyer, good, day) is not { Node: { } node, Worth: > 0 } use) return null;

        return new Sale(buyer, node, use.Worth, use.Worth / (hostile ? SignatureCatalog.SmugglerMarkup : 1), hostile, 0);
    }

    /// <summary>
    /// Whether a good is on the road to a faction.
    /// </summary>
    bool Awaits(string faction, Signature good) => _shipments.Values.Any(s => s.Buyer == faction && s.Good.Id == good.Id);

    /// <summary>
    /// Whether two factions are hostile: majors by the run's relations, a minor and a major by the minor's table.
    /// </summary>
    internal bool Hostile(string a, string b)
    {
        bool am = _run.Majors.Contains(a), bm = _run.Majors.Contains(b);
        if (am && bm) return _run.Relation(a, b) == 2;
        if (am == bm) return false;
        if (_run.Hostility is { } hostile) return hostile(a, b);
        return SignatureCatalog.MinorHostile(_run.Name(am ? b : a), _run.Name(am ? a : b));
    }

    /// <summary>
    /// Sells a good: the price is halfway between the seller's own worth and the buyer's net; the buyer pays it (plus the markup through
    /// smugglers) in its spare goods at its prices, the seller gets the price in those goods, and the good goes by caravan.
    /// </summary>
    bool Sell(string seller, Signature good, Sale sale, int day)
    {
        double markup = sale.Smuggled ? SignatureCatalog.SmugglerMarkup : 1;
        double price = (sale.Reserve + sale.Net) / 2;
        string from = Capital(seller) ?? _run.FactionNodes(seller).FirstOrDefault() ?? "";
        if (from.Length == 0 || !_run.Pay(sale.Node, from, price * markup, 1 / markup, day)) return false;

        Drop(seller, good);
        long trip = _run.ShipSignature(from, sale.Node, day, good.Id);
        _shipments[trip] = new Shipment(good, seller, sale.Buyer, from, sale.Node, price * markup, sale.Smuggled);
        Of(seller).Sold++;
        Of(seller).Earned += price;
        Of(sale.Buyer).Bought++;
        Of(sale.Buyer).Paid += price * markup;
        if (sale.Smuggled) Of(sale.Buyer).Smuggled++;
        return true;
    }

    /// <summary>
    /// A sold good reached its buyer.
    /// </summary>
    internal void Arrived(long trip, int day)
    {
        if (!_shipments.Remove(trip, out var s)) return;

        Receive(s.Buyer, s.Good, day);
    }

    /// <summary>
    /// A caravan carrying a sold good was taken on the road: the taker holds the good (when it is a faction that can hold one).
    /// </summary>
    internal void Taken(long trip, string taker, int day)
    {
        if (!_shipments.Remove(trip, out var s)) return;

        Of(s.Buyer).LostOnRoad++;
        if (!_run.Majors.Contains(taker) && _run.Minors?.Capital(taker) is null) return;

        Of(taker).TakenOnRoad++;
        Receive(taker, s.Good, day);
    }

    /// <summary>
    /// Smuggled goods on the road a war band from <paramref name="town"/> could hunt: the caravan, the party to it the band's faction is hostile
    /// to, and its value as raiders see it (the price paid, markup included); only caravans whose road passes within <paramref name="range"/>
    /// road days of the town.
    /// </summary>
    internal IEnumerable<(long Trip, string Against, double Value)> Huntable(string faction, string town, double range)
    {
        foreach (var (trip, s) in _shipments.Where(s => s.Value.Smuggled))
        {
            if (s.Seller == faction || s.Buyer == faction || !Hostile(faction, s.Seller) && !Hostile(faction, s.Buyer)) continue;
            if (!_run.Path(s.From, s.Node).Any(n => _run.RoadDays(town, n) <= range)) continue;

            yield return (trip, Hostile(faction, s.Buyer) ? s.Buyer : s.Seller, s.Value);
        }
    }

    /// <summary>
    /// A war band took a holder's goods when it beat its defenders: the band's faction holds them.
    /// </summary>
    internal void Seize(string holder, string taker, int day)
    {
        foreach (string id in Held(holder).ToList())
        {
            Drop(holder, SignatureCatalog.Of(id));
            Of(taker).Seized++;
            Receive(taker, SignatureCatalog.Of(id), day);
        }
    }

    /// <summary>
    /// What a holder's goods are worth to a faction that would take them.
    /// </summary>
    internal double HeldWorth(string holder, string taker, int day) =>
        Held(holder).Sum(id => BestUse(taker, SignatureCatalog.Of(id), day).Worth);

    #endregion

    #region Report

    /// <summary>
    /// The report's signature goods section.
    /// </summary>
    public void Report(StringBuilder text, IEnumerable<string> majors, IEnumerable<string> minors)
    {
        text.AppendLine("## Signature goods").AppendLine();
        text.AppendLine("Each maker makes its good every 14 days at its capital, plus one more by worker-days; a holder uses it where it is worth most or "
            + "sells it (hostile buyers through smugglers at +30%); a sold good travels by caravan.").AppendLine();
        text.AppendLine("| Faction | Made | Used | Sold | Bought (smuggled) | Lost on the road | Taken on the road | Seized | Wasted | Earned (cats) | Used goods |");
        text.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
        foreach (string f in majors.Concat(minors))
        {
            var c = Of(f);
            if (c.Made + c.Bought + c.TakenOnRoad + c.Seized == 0) continue;

            string used = string.Join(", ", c.UsedBy.OrderByDescending(u => u.Value).ThenBy(u => u.Key, StringComparer.Ordinal).Select(u => $"{u.Key} {u.Value}"));
            text.AppendLine($"| {_run.Name(f)} | {c.Made} | {c.Used} | {c.Sold} | {c.Bought} ({c.Smuggled}) | {c.LostOnRoad} | {c.TakenOnRoad} | {c.Seized} | "
                + $"{c.Wasted} | {c.Earned:N0} | {used} |");
        }

        text.AppendLine();
    }

    #endregion
}
