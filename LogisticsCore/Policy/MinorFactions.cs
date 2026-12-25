using System.Globalization;
using System.Text;
using Logistics.Core;

namespace Logistics.Core.Policy;

/// <summary>
/// The minor factions in a trade run (docs/balance-runner.md "Minor treasury"): each keeps its goods at its capital as a treasury, turns part of
/// it into food while it lacks food, and pays only food for its squads: a free weak squad and free warlords that always come back, a strong
/// squad it buys once wealthy, and bandit raiders it hires for each raid. Its treasury makes it a target for the majors it is hostile to.
/// </summary>
public sealed class MinorFactions
{
    #region Rules

    /// <summary>
    /// Share of its treasury's value a minor turns into food every <see cref="ConvertEvery"/> days while it lacks food.
    /// </summary>
    public const double ConvertShare = 0.2;

    /// <summary>
    /// Days between a minor's conversions of treasury into food.
    /// </summary>
    public const int ConvertEvery = 3;

    /// <summary>
    /// Food every minor's capital gets a day, beside what it converts and takes in raids.
    /// </summary>
    public const double DailyFood = 5;

    /// <summary>
    /// Days a dead member of a free squad (the weak squad and the free warlords) takes to come back, free.
    /// </summary>
    public const int WeakBackDays = 7;

    /// <summary>
    /// Food each head of the strong squad costs to raise (and to replace when dead).
    /// </summary>
    public const double RaiseFood = LevySquads.RaiseFood;

    /// <summary>
    /// Food each head of the strong squad costs a week.
    /// </summary>
    public const double UpkeepFood = LevySquads.FoodPerHeadWeek;

    /// <summary>
    /// Weeks of the strong squad's upkeep a minor's treasury must hold beside the raise before it buys the squad.
    /// </summary>
    public const int ReserveWeeks = 4;

    /// <summary>
    /// Food each head of hired bandit raiders costs for one raid.
    /// </summary>
    public const double HireFood = 5;

    /// <summary>
    /// Raids' hire a minor keeps food for.
    /// </summary>
    public const int RaidsInReserve = 2;

    /// <summary>
    /// Days a major remembers what a minor took from it.
    /// </summary>
    public const int RevengeDays = 14;

    /// <summary>
    /// Food a minor wants to hold: a week of the strong squad's upkeep, its raise, and <see cref="RaidsInReserve"/> raids' hire.
    /// </summary>
    public static double Need =>
        StrongHeads * UpkeepFood + StrongHeads * RaiseFood + RaidsInReserve * HireCost;

    /// <summary>
    /// Food one raid's hire costs.
    /// </summary>
    public static double HireCost => SquadRoles.Spec(SquadRole.BanditRaiders).Heads * HireFood;

    /// <summary>
    /// Food the strong squad costs to raise.
    /// </summary>
    public static double StrongRaise => StrongHeads * RaiseFood;

    /// <summary>
    /// Heads of the weak squad (desperate raiders).
    /// </summary>
    static int WeakHeads => SquadRoles.Spec(SquadRole.DesperateRaiders).Heads;

    /// <summary>
    /// Heads of the strong squad (warlords).
    /// </summary>
    static int StrongHeads => SquadRoles.Spec(SquadRole.Warlords).Heads;

    #endregion

    #region State

    /// <summary>
    /// The trade run.
    /// </summary>
    readonly TradeRun _run;

    /// <summary>
    /// One minor faction.
    /// </summary>
    public sealed class Minor
    {
        /// <summary>
        /// Its faction id.
        /// </summary>
        public required string Id { get; init; }

        /// <summary>
        /// Its name.
        /// </summary>
        public required string Name { get; init; }

        /// <summary>
        /// The node its treasury and squads are at: its holding with the most people.
        /// </summary>
        public required string Capital { get; init; }

        /// <summary>
        /// The major's stock node whose prices are its local prices (<see cref="Price"/>), once found.
        /// </summary>
        public string? Market { get; set; }

        /// <summary>
        /// Members of the weak squad standing.
        /// </summary>
        public int Weak { get; set; }

        /// <summary>
        /// The days the weak squad's dead come back.
        /// </summary>
        public List<int> WeakBack { get; } = [];

        /// <summary>
        /// Members of the free warlords squad standing.
        /// </summary>
        public int Guard { get; set; }

        /// <summary>
        /// The days the free warlords' dead come back.
        /// </summary>
        public List<int> GuardBack { get; } = [];

        /// <summary>
        /// Members of the strong squad standing (0: it has none).
        /// </summary>
        public int Strong { get; set; }

        /// <summary>
        /// Whether it keeps a strong squad.
        /// </summary>
        public bool HasStrong { get; set; }

        /// <summary>
        /// What it took from each major in won raids: the day, the major, the value at catalogue prices.
        /// </summary>
        public List<(int Day, string Major, double Value)> Caused { get; } = [];

        /// <summary>
        /// Food it made from its treasury, and food it got as its daily income.
        /// </summary>
        public double Converted, Income;

        /// <summary>
        /// Counts for the report.
        /// </summary>
        public int StrongBought, StrongDisbanded, Hired, Unpaid, Defended, Lost, AtMinors, Massed;
    }

    /// <summary>
    /// The minors by faction id.
    /// </summary>
    readonly Dictionary<string, Minor> _minors = new(StringComparer.Ordinal);

    /// <summary>
    /// The minors now, for the debug tools.
    /// </summary>
    internal IReadOnlyList<DebugMinor> View() => [.. _minors.Values.Select(m => new DebugMinor(m.Id, m.Name, m.Capital,
        _run.Network.Economy.Amount(m.Capital, EconomyCatalog.Food), Treasury(m), m.Weak, m.Guard, m.Strong))];

    /// <summary>
    /// The minors of <paramref name="run"/>'s map (every faction of <see cref="SignatureCatalog.MinorHostility"/> holding a node), each
    /// with its free squads standing; with <paramref name="stores"/> (a new game, not a load) it also starts with the food it wants at its capital.
    /// </summary>
    public MinorFactions(TradeRun run, bool stores)
    {
        _run = run;
        var nodes = run.Network.Nodes()
            .Where(n => n.Kind == NodeKind.Ownable && n.Owner is { } o && SignatureCatalog.MinorHostility.ContainsKey(run.Name(o)))
            .GroupBy(n => n.Owner!, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal);
        foreach (var g in nodes)
        {
            string capital = g
                .OrderByDescending(n => run.Network.Squads.People(n.Id).Count)
                .ThenBy(n => n.Id, StringComparer.Ordinal)
                .First().Id;
            _minors[g.Key] = new Minor { Id = g.Key, Name = run.Name(g.Key), Capital = capital, Weak = WeakHeads, Guard = StrongHeads };
            if (stores) run.Network.Economy.AddGoods(capital, EconomyCatalog.Food, Need);
        }
    }

    /// <summary>
    /// Every minor, by id.
    /// </summary>
    public IEnumerable<Minor> All => _minors.Values;

    /// <summary>
    /// A minor by faction id, when it is one.
    /// </summary>
    public Minor? Of(string faction) => _minors.GetValueOrDefault(faction);

    /// <summary>
    /// A minor's capital, when the faction is a minor on the map.
    /// </summary>
    public string? Capital(string faction) => Of(faction)?.Capital;

    /// <summary>
    /// The minor whose capital a node is.
    /// </summary>
    public Minor? At(string node) => _minors.Values.FirstOrDefault(m => m.Capital == node);

    #endregion

    #region Day

    /// <summary>
    /// The day: each capital gets its daily food; the free squads' dead come back; each week the strong squad is paid or disbands; the strong
    /// squad's dead are replaced; every <see cref="ConvertEvery"/> days a minor short of food turns treasury into food; a wealthy one buys its
    /// strong squad.
    /// </summary>
    public void Day(int day)
    {
        foreach (var m in _minors.Values)
        {
            Earn(m);
            WeakBack(m, day);
            if (day % LevySquads.UpkeepEvery == 0) Upkeep(m);
            Replace(m);
            if (day % ConvertEvery == 0) Convert(m);
            BuyStrong(m);
        }
    }

    /// <summary>
    /// A minor's daily food income (<see cref="DailyFood"/>) at its capital.
    /// </summary>
    void Earn(Minor m)
    {
        _run.Network.Economy.AddGoods(m.Capital, EconomyCatalog.Food, DailyFood);
        m.Income += DailyFood;
    }

    /// <summary>
    /// The free squads' dead whose day has come stand again.
    /// </summary>
    static void WeakBack(Minor m, int day)
    {
        int back = m.WeakBack.RemoveAll(d => d <= day);
        m.Weak = Math.Min(WeakHeads, m.Weak + back);
        int guard = m.GuardBack.RemoveAll(d => d <= day);
        m.Guard = Math.Min(StrongHeads, m.Guard + guard);
    }

    /// <summary>
    /// The strong squad's week: its standing heads' food, else it disbands.
    /// </summary>
    void Upkeep(Minor m)
    {
        if (!m.HasStrong) return;

        double bill = m.Strong * UpkeepFood;
        if (Take(m, bill)) return;

        m.HasStrong = false;
        m.Strong = 0;
        m.StrongDisbanded++;
    }

    /// <summary>
    /// Replaces the strong squad's dead while the food lasts.
    /// </summary>
    void Replace(Minor m)
    {
        while (m.HasStrong && m.Strong < StrongHeads && Take(m, RaiseFood)) m.Strong++;
    }

    /// <summary>
    /// While a minor holds less food than it wants (<see cref="Need"/>), it turns <see cref="ConvertShare"/> of its treasury's value into food, no more than it lacks: an even share of every good, at local prices.
    /// </summary>
    void Convert(Minor m)
    {
        var eco = _run.Network.Economy;
        double lack = Need - eco.Amount(m.Capital, EconomyCatalog.Food);
        double treasury = Treasury(m);
        double foodCats = Price(m, EconomyCatalog.Food);
        if (lack <= 0 || treasury <= 0 || foodCats <= 0) return;

        double share = Math.Min(ConvertShare, lack * foodCats / treasury);
        foreach (var (good, amount) in eco.Goods(m.Capital).Where(g => g.Key != EconomyCatalog.Food).ToList())
            eco.TakeGoods(m.Capital, good, amount * share);
        double food = treasury * share / foodCats;
        eco.AddGoods(m.Capital, EconomyCatalog.Food, food);
        m.Converted += food;
    }

    /// <summary>
    /// A minor without a strong squad buys one once its treasury is worth its raise and <see cref="ReserveWeeks"/> weeks of its upkeep in food,
    /// paying the raise in food.
    /// </summary>
    void BuyStrong(Minor m)
    {
        if (m.HasStrong) return;

        double reserve = (StrongRaise + ReserveWeeks * StrongHeads * UpkeepFood) * Price(m, EconomyCatalog.Food);
        if (Treasury(m) < reserve || !Take(m, StrongRaise)) return;

        m.HasStrong = true;
        m.Strong = StrongHeads;
        m.StrongBought++;
    }

    /// <summary>
    /// A minor's treasury: every good but food at its capital, at local prices.
    /// </summary>
    public double Treasury(Minor m) => _run.Network.Economy.Goods(m.Capital).Where(g => g.Key != EconomyCatalog.Food).Sum(g => g.Value * Price(m, g.Key));

    /// <summary>
    /// A good's local price at a minor's capital: the price at the major's stock node nearest by road (a minor keeps no market of its own).
    /// </summary>
    public double Price(Minor m, string good) => Market(m) is { } market ? _run.Price(market, good) : _run.Network.Economy.Catalog.Good(good)?.Cats ?? 0;

    /// <summary>
    /// The major's stock node nearest a minor's capital by road, found on first use.
    /// </summary>
    string? Market(Minor m) => m.Market ??= _run.StockNodes()
        .OrderBy(n => _run.RoadDays(m.Capital, n))
        .ThenBy(n => n, StringComparer.Ordinal)
        .FirstOrDefault();

    /// <summary>
    /// Takes food from a minor's capital when it holds that much.
    /// </summary>
    bool Take(Minor m, double food) => food <= 0 || _run.Network.Economy.TakeGoods(m.Capital, EconomyCatalog.Food, food) == EconomyResult.Done;

    #endregion

    #region Raids

    /// <summary>
    /// A minor hires bandit raiders for one raid, paying <see cref="HireCost"/> food; false when it can't.
    /// </summary>
    public bool HireRaid(string faction)
    {
        if (Of(faction) is not { } m) return false;

        if (!Take(m, HireCost))
        {
            m.Unpaid++;
            return false;
        }

        m.Hired++;
        return true;
    }

    /// <summary>
    /// The points a raid on a minor's capital has to beat: its weak squad, its free warlords and its strong squad, by the heads standing.
    /// </summary>
    public double Defence(string node)
    {
        if (At(node) is not { } m) return 0;

        double warlords = Points(m.Id, SquadRole.Warlords);
        return Points(m.Id, SquadRole.DesperateRaiders) * m.Weak / WeakHeads + warlords * (m.Guard + m.Strong) / StrongHeads;
    }

    /// <summary>
    /// A full squad of a role of a minor (its type in the catalog when one is defined, else the role's points).
    /// </summary>
    double Points(string faction, SquadRole role) =>
        _run.Network.Squads.Catalog.Find(SquadRoles.TypeId(faction, role)) is { } t ? SquadStock.HeadsOf(t) * t.PointsPerHead : SquadRoles.Spec(role).Points;

    /// <summary>
    /// A raid fought a minor's capital: each standing defender dies on its <paramref name="roll"/> below <paramref name="dead"/>; the free
    /// squads' dead come back in <see cref="WeakBackDays"/> days, the strong squad's are replaced with food. The others get up for the next fight.
    /// </summary>
    public void Fought(string node, bool lost, double dead, int day, Func<int, double> roll)
    {
        if (At(node) is not { } m) return;

        if (lost) m.Lost++;
        else m.Defended++;
        int i = 0;
        int weakDead = Enumerable.Range(0, m.Weak).Count(_ => roll(i++) < dead);
        int guardDead = Enumerable.Range(0, m.Guard).Count(_ => roll(i++) < dead);
        int strongDead = Enumerable.Range(0, m.Strong).Count(_ => roll(i++) < dead);
        m.Weak -= weakDead;
        for (int k = 0; k < weakDead; k++) m.WeakBack.Add(day + WeakBackDays);
        m.Guard -= guardDead;
        for (int k = 0; k < guardDead; k++) m.GuardBack.Add(day + WeakBackDays);
        m.Strong -= strongDead;
    }

    /// <summary>
    /// A minor's raiders took goods worth <paramref name="value"/> from a major.
    /// </summary>
    public void Caused(string faction, string major, double value, int day)
    {
        if (Of(faction) is not { } m || value <= 0) return;

        m.Caused.Add((day, major, value));
        m.Caused.RemoveAll(c => c.Day <= day - RevengeDays);
    }

    /// <summary>
    /// What a minor took from a major over the last <see cref="RevengeDays"/> days: what beating it is worth to that major beside its loot.
    /// </summary>
    public double Revenge(string faction, string major, int day) =>
        Of(faction)?.Caused.Where(c => c.Major == major && c.Day > day - RevengeDays).Sum(c => c.Value) ?? 0;

    #endregion

    #region Report

    /// <summary>
    /// The report's minor factions section.
    /// </summary>
    public void Report(StringBuilder text)
    {
        text.AppendLine("## Minor factions").AppendLine();
        text.AppendLine($"Each minor keeps its goods at its capital, gets {N(DailyFood)} food a day, turns 20% of that treasury into food every "
            + $"{ConvertEvery} days while it holds less than {N(Need)} food, keeps a free weak squad and free warlords, buys a strong squad when its treasury is worth "
            + $"{N(StrongRaise + ReserveWeeks * StrongHeads * UpkeepFood)} food and hires bandit raiders for {N(HireCost)} food a squad, as many squads for a raid as its loot pays for.").AppendLine();
        text.AppendLine("| Minor | Food | Treasury (cats) | Food made / earned | Weak | Free warlords | Strong | Strong bought / disbanded | Squads hired / unpaid | Raids on minors | Defended / lost |");
        text.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- | ---: | --- |");
        foreach (var m in _minors.Values.OrderBy(m => m.Name, StringComparer.Ordinal))
        {
            double food = _run.Network.Economy.Amount(m.Capital, EconomyCatalog.Food);
            text.AppendLine($"| {m.Name} | {N(food)} | {N(Treasury(m))} | {N(m.Converted)} / {N(m.Income)} | {m.Weak} | {m.Guard} | {m.Strong} | {m.StrongBought} / {m.StrongDisbanded} | "
                + $"{m.Hired} / {m.Unpaid} | {m.AtMinors} | {m.Defended} / {m.Lost} |");
        }

        text.AppendLine();
    }

    /// <summary>
    /// A number for the report.
    /// </summary>
    static string N(double value) => value.ToString("#,0", CultureInfo.InvariantCulture);

    #endregion
}
