using Meitou.Data.Gameplay;

namespace Logistics.Core;

/// <summary>
/// The economy's goods and facility types, and the rules that place facilities (docs/economy.md): slots per kind of town, the chain rule, and the
/// numbers for upkeep, building and workers. <see cref="Draft18"/> is the plan's goods list (Draft 18+) with draft prices.
/// </summary>
public sealed class EconomyCatalog
{
    #region Numbers

    /// <summary>
    /// Units a food deposit (grain, produce, meat) yields a day: enough that the majors' farms feed the people stocked at their nodes
    /// (0.1 food a head a day) with a quarter of each grain deposit left over for breweries (docs/vanilla-economy-trade.md).
    /// </summary>
    public const double FoodYield = 40;

    /// <summary>
    /// Food a kitchen makes a day at most: three quarters of one grain deposit's yield, so a quarter of each grain deposit is left for breweries
    /// (docs/vanilla-economy-trade.md).
    /// </summary>
    public const double KitchenCap = 15;

    /// <summary>
    /// Units a fibre or hemp deposit yields a day.
    /// </summary>
    public const double FarmYield = 6;

    /// <summary>
    /// Units a mine deposit (iron, copper, stone, salvage) yields a day.
    /// </summary>
    public const double MineYield = 4;

    /// <summary>
    /// Workers a facility has.
    /// </summary>
    public const int Workers = 2;

    /// <summary>
    /// Building materials each facility that pays upkeep takes from its node every 7 days.
    /// </summary>
    public const double UpkeepBmat = 2;

    /// <summary>
    /// Food a replacement worker costs, taken from the node's stock.
    /// </summary>
    public const double ReplacementFood = 5;

    /// <summary>
    /// Hours before a killed worker can be replaced.
    /// </summary>
    public const long ReplacementHours = 48;

    /// <summary>
    /// What a new facility takes from its node: building materials, metal plating, and the days it takes (a range, before the faction factor).
    /// A facility that makes a processed good takes <see cref="ProcessedElectronics"/> electronics on top (<see cref="BuildFor"/>).
    /// </summary>
    public static readonly BuildCost Build = new(20, 10, 7, 14);

    /// <summary>
    /// Electronics building or converting to a facility that makes a processed good takes (decided 2026-12-06: electronics must be worth
    /// having; defensive structures will want them too).
    /// </summary>
    public const double ProcessedElectronics = 3;

    /// <summary>
    /// Electronics each facility that makes a processed good and pays upkeep takes from its node every 7 days, beside its building materials
    /// (decided 2026-12-06). Kitchens pay no upkeep, so food never waits on electronics.
    /// </summary>
    public const double UpkeepElectronics = 1;

    /// <summary>
    /// What rebuilding a wrecked facility in place takes: food for the town's labour and 3 to 7 days (decided 2026-12-05: every raid's damage
    /// can be undone with food, so a collapse is never permanent).
    /// </summary>
    public static readonly BuildCost Rebuild = new(0, 0, 3, 7, Food: 30);

    /// <summary>
    /// What a conversion to another type takes.
    /// </summary>
    public static readonly BuildCost Convert = new(10, 5, 4, 7);

    /// <summary>
    /// The good upkeep is paid in.
    /// </summary>
    public const string Bmat = "vanilla:bmat";

    /// <summary>
    /// The good building takes besides building materials.
    /// </summary>
    public const string Plating = "vanilla:plating";

    /// <summary>
    /// The good a facility that makes a processed good takes to build.
    /// </summary>
    public const string Electronics = "vanilla:electronics";

    /// <summary>
    /// The good replacement workers cost.
    /// </summary>
    public const string Food = "vanilla:food";

    /// <summary>
    /// How many facilities a node of <paramref name="site"/> holds: towns 3, military bases 2 (arms work only), villages, outposts, slave camps and
    /// prisons 1, anything else (ruins, nests, an unknown kind) none.
    /// </summary>
    public static int SlotsOf(TownType? site) => site switch
    {
        TownType.Town => 3,
        TownType.Military => 2,
        TownType.Village or TownType.Outpost or TownType.SlaveCamp or TownType.Prison => 1,
        _ => 0,
    };

    #endregion

    #region Types

    /// <summary>
    /// The goods by id.
    /// </summary>
    readonly SortedDictionary<string, GoodType> _goods = new(StringComparer.Ordinal);

    /// <summary>
    /// The facility types by id.
    /// </summary>
    readonly SortedDictionary<string, FacilityType> _facilities = new(StringComparer.Ordinal);

    /// <summary>
    /// For each facility type, the types that eat its output.
    /// </summary>
    readonly Dictionary<string, HashSet<string>> _feeds = new(StringComparer.Ordinal);

    /// <summary>
    /// The facility types in the order given, which the default seeding follows.
    /// </summary>
    readonly List<FacilityType> _order = [];

    /// <summary>
    /// A catalog of <paramref name="goods"/> and <paramref name="facilities"/>. A facility type naming a good the catalog lacks (in its output,
    /// recipe, seeding goods, upkeep or costs) is refused.
    /// </summary>
    public EconomyCatalog(IEnumerable<GoodType> goods, IEnumerable<FacilityType> facilities)
    {
        foreach (var g in goods) _goods.Add(g.Id, g);
        foreach (var f in facilities)
        {
            if (MissingGood(f) is { } missing)
                throw new ArgumentException($"Facility type {f.Id} names {missing}, which the catalog lacks.", nameof(facilities));

            _facilities.Add(f.Id, f);
            _order.Add(f);
        }

        foreach (var f in _facilities.Values)
            _feeds[f.Id] = [.. _facilities.Values.Where(h => h.Inputs.Any(i => i.Options.Any(o => o.Good == f.Output))).Select(h => h.Id)];
    }

    /// <summary>
    /// A catalog with no goods: an economy that does nothing.
    /// </summary>
    public static EconomyCatalog Empty { get; } = new([], []);

    /// <summary>
    /// Every good, sorted by id.
    /// </summary>
    public IReadOnlyList<GoodType> Goods => [.. _goods.Values];

    /// <summary>
    /// Every facility type, sorted by id.
    /// </summary>
    public IReadOnlyList<FacilityType> Facilities => [.. _facilities.Values];

    /// <summary>
    /// Every facility type in the order the catalog was given them (Draft 18's, then the dependents' in registration order): the order the
    /// default seeding places them in.
    /// </summary>
    public IReadOnlyList<FacilityType> FacilitiesInOrder => _order;

    /// <summary>
    /// The first good <paramref name="type"/> names that the catalog lacks; null when it has them all.
    /// </summary>
    public string? MissingGood(FacilityType type)
    {
        var named = new List<string> { type.Output };
        named.AddRange(type.Inputs.SelectMany(i => i.Options).Select(o => o.Good));
        named.AddRange(type.SeedOn ?? []);
        named.AddRange((type.Upkeep ?? []).Select(u => u.Good));
        named.AddRange((type.Build?.Others ?? []).Concat(type.Convert?.Others ?? []).Select(o => o.Good));
        return named.FirstOrDefault(g => !_goods.ContainsKey(g));
    }

    /// <summary>
    /// The raw goods whose deposit calls for a facility of <paramref name="type"/> in the default seeding: its <see cref="FacilityType.SeedOn"/>,
    /// else the options of its first input.
    /// </summary>
    public static IReadOnlyList<string> SeedGoods(FacilityType type) =>
        type.SeedOn ?? (type.Inputs.Count > 0 ? [.. type.Inputs[0].Options.Select(o => o.Good)] : []);

    /// <summary>
    /// The good with <paramref name="id"/>; null when there is none.
    /// </summary>
    public GoodType? Good(string id) => _goods.GetValueOrDefault(id);

    /// <summary>
    /// The facility type with <paramref name="id"/>; null when there is none.
    /// </summary>
    public FacilityType? Facility(string id) => _facilities.GetValueOrDefault(id);

    /// <summary>
    /// What a new facility of <paramref name="type"/> takes: its own <see cref="FacilityType.Build"/> when set, else <see cref="Build"/>, plus
    /// <see cref="ProcessedElectronics"/> electronics when it makes a processed good.
    /// </summary>
    public BuildCost BuildFor(string type) => Facility(type)?.Build ?? WithElectronics(Build, type);

    /// <summary>
    /// What converting a facility to <paramref name="type"/> takes: its own <see cref="FacilityType.Convert"/> when set, else
    /// <see cref="Convert"/>, plus <see cref="ProcessedElectronics"/> electronics when it makes a processed good.
    /// </summary>
    public BuildCost ConvertFor(string type) => Facility(type)?.Convert ?? WithElectronics(Convert, type);

    /// <summary>
    /// What a facility of <paramref name="type"/> takes every 7 days: its own <see cref="FacilityType.Upkeep"/> when set; else
    /// <see cref="UpkeepBmat"/> building materials when it pays upkeep, and <see cref="UpkeepElectronics"/> electronics too when it makes a
    /// processed good. Empty for one that pays none.
    /// </summary>
    public IReadOnlyList<(string Good, double Amount)> UpkeepFor(string type)
    {
        if (Facility(type) is { Upkeep: { } own }) return [.. own.Where(u => u.Amount > 0).Select(u => (u.Good, u.Amount))];
        if (Facility(type) is not { PaysUpkeep: true }) return [];
        return MakesProcessed(type) ? [(Bmat, UpkeepBmat), (Electronics, UpkeepElectronics)] : [(Bmat, UpkeepBmat)];
    }

    /// <summary>
    /// <paramref name="cost"/> with the electronics a facility of <paramref name="type"/> takes on top.
    /// </summary>
    BuildCost WithElectronics(BuildCost cost, string type) =>
        MakesProcessed(type) ? cost with { Electronics = cost.Electronics + ProcessedElectronics } : cost;

    /// <summary>
    /// Whether a facility of <paramref name="type"/> makes a processed good.
    /// </summary>
    bool MakesProcessed(string type) => Facility(type) is { } t && Good(t.Output)?.Tier == GoodTier.Processed;

    /// <summary>
    /// Whether <paramref name="type"/> may stand beside every one of <paramref name="others"/>: none of them eats its output or makes one of its
    /// inputs (the chain rule: a node holds no two links of one chain, so goods have to travel).
    /// </summary>
    public bool ChainAllows(IEnumerable<string> others, string type) =>
        others.All(o => !Feeds(type, o) && !Feeds(o, type));

    /// <summary>
    /// Whether <paramref name="maker"/>'s output is an input of <paramref name="eater"/>.
    /// </summary>
    bool Feeds(string maker, string eater) => _feeds.TryGetValue(maker, out var eaters) && eaters.Contains(eater);

    #endregion

    #region Draft 18

    /// <summary>
    /// The plan's goods (Draft 18+) with draft prices per unit (vanilla base values), and its ten facility types.
    /// </summary>
    public static EconomyCatalog Draft18 { get; } = new(Draft18Goods(), Draft18Facilities());

    /// <summary>
    /// The goods.
    /// </summary>
    static IEnumerable<GoodType> Draft18Goods()
    {
        GoodType[] raw =
        [
            FoodGood("grain", 4), FoodGood("produce", 4), FoodGood("meat", 6), Raw("fibre", 5, FarmYield), Raw("hemp", 6, FarmYield),
            Raw("iron", 8, MineYield), Raw("copper", 8, MineYield), Raw("stone", 3, MineYield), Raw("salvage", 20, MineYield),
        ];
        (string Name, GoodTier Tier, double Cats)[] goods =
        [
            ("food", GoodTier.Processed, 10), ("fabric", GoodTier.Processed, 20), ("plating", GoodTier.Processed, 30),
            ("bmat", GoodTier.Processed, 15), ("electronics", GoodTier.Processed, 150),
            ("weapons", GoodTier.Finished, 100), ("armour", GoodTier.Finished, 100), ("medicine", GoodTier.Finished, 50),
            ("drink", GoodTier.Finished, 25), ("hashish", GoodTier.Finished, 60),
        ];
        return raw.Concat(goods.Select(g => new GoodType(Id(g.Name), g.Name, g.Tier, g.Cats)));
    }

    /// <summary>
    /// A raw good whose deposits yield <see cref="FoodYield"/> a day times the owner's food factor.
    /// </summary>
    static GoodType FoodGood(string name, double cats) => new(Id(name), name, GoodTier.Raw, cats, FoodYield, FoodDeposit: true);

    /// <summary>
    /// A raw good whose deposits yield <paramref name="perDay"/> a day times the owner's raw factor.
    /// </summary>
    static GoodType Raw(string name, double cats, double perDay) => new(Id(name), name, GoodTier.Raw, cats, perDay);

    /// <summary>
    /// The facility types, in the default seeding's order: output, cap a day with both workers, inputs (units per unit made). A workshop is
    /// placed on copper or salvage; the rest on their first input.
    /// </summary>
    static IEnumerable<FacilityType> Draft18Facilities()
    {
        yield return Type("refinery", "plating", 10, arms: false, upkeep: true, In(("iron", 1)));
        yield return Type("mill", "bmat", 10, arms: false, upkeep: true, In(("stone", 1)), In(("copper", 0.5)));
        yield return Type("kitchen", "food", KitchenCap, arms: false, upkeep: false, In(("grain", 2), ("produce", 2.5), ("meat", 1)));
        yield return Type("brewery", "drink", 8, arms: false, upkeep: false, In(("grain", 2), ("produce", 2)));
        yield return Type("loom", "fabric", 10, arms: false, upkeep: true, In(("fibre", 1), ("hemp", 1)));
        yield return Type("workshop", "electronics", 3, arms: false, upkeep: true, In(("copper", 1)), In(("salvage", 1))) with
        {
            SeedOn = [Id("copper"), Id("salvage")],
        };
        yield return Type("dryshed", "hashish", 6, arms: false, upkeep: true, In(("hemp", 2)));
        yield return Type("smithy", "weapons", 4, arms: true, upkeep: true, In(("plating", 0.9)), In(("fabric", 0.45)));
        yield return Type("armoury", "armour", 4, arms: true, upkeep: true, In(("plating", 0.9)), In(("fabric", 0.9)));
        yield return Type("clinic", "medicine", 4, arms: true, upkeep: true, In(("fabric", 1)), In(("fibre", 1), ("hemp", 1)));
    }

    /// <summary>
    /// The id of a Draft 18 good or facility type.
    /// </summary>
    public static string Id(string name) => "vanilla:" + name;

    /// <summary>
    /// A Draft 18 facility type.
    /// </summary>
    static FacilityType Type(string name, string output, double cap, bool arms, bool upkeep, params RecipeInput[] inputs) =>
        new(Id(name), name, Id(output), cap, inputs, arms, upkeep);

    /// <summary>
    /// A recipe input fed by any of <paramref name="options"/>.
    /// </summary>
    static RecipeInput In(params (string Good, double PerOutput)[] options) => new([.. options.Select(o => new RecipeOption(Id(o.Good), o.PerOutput))]);

    #endregion
}

