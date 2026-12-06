namespace Logistics.Core;

/// <summary>
/// The dependents' economy registrations (deposits, facilities, bans, slots, the goods and facility types they define or change, and the
/// items they map), kept by the mod that made them and applied over each world's default seeding. Frozen once the first world is built.
/// </summary>
public sealed class EconomyRules
{
    /// <summary>
    /// A node's deposit of one good.
    /// </summary>
    internal sealed record DepositRule(string Mod, string NodeId, string Good, double PerDay);

    /// <summary>
    /// A node's starting facilities.
    /// </summary>
    internal sealed record FacilitiesRule(string Mod, string NodeId, IReadOnlyList<string> Types);

    /// <summary>
    /// A good a faction will not make or buy.
    /// </summary>
    internal sealed record BanRule(string Mod, string Faction, string Good);

    /// <summary>
    /// How many facilities a node holds, in place of what its kind of town gives.
    /// </summary>
    internal sealed record SlotsRule(string Mod, string NodeId, int Slots);

    /// <summary>
    /// A deposit at every placed town of a TOWN record; a null <see cref="PerDay"/> takes the good's yield and the owner's factor.
    /// </summary>
    internal sealed record TownDepositRule(string Mod, string Town, string Good, double? PerDay);

    /// <summary>
    /// A slot count for every placed town of a TOWN record.
    /// </summary>
    internal sealed record TownSlotsRule(string Mod, string Town, int Slots);

    /// <summary>
    /// An item's good when sold to a shopkeeper (a <see cref="PerItem"/> of 0 ignores the item).
    /// </summary>
    internal sealed record ItemRule(string Mod, string Item, string Good, double PerItem);

    /// <summary>
    /// A node made an estate of <see cref="Parent"/>, or (a null parent) no estate.
    /// </summary>
    internal sealed record EstateRule(string Mod, string NodeId, string? Parent);

    /// <summary>
    /// The deposits in registration order.
    /// </summary>
    readonly List<DepositRule> _deposits = [];

    /// <summary>
    /// The deposits by TOWN record in registration order.
    /// </summary>
    readonly List<TownDepositRule> _townDeposits = [];

    /// <summary>
    /// The slot counts by TOWN record in registration order.
    /// </summary>
    readonly List<TownSlotsRule> _townSlots = [];

    /// <summary>
    /// The item mappings in registration order.
    /// </summary>
    readonly List<ItemRule> _items = [];

    /// <summary>
    /// The estate links in registration order.
    /// </summary>
    readonly List<EstateRule> _estates = [];

    /// <summary>
    /// The catalog edits in registration order.
    /// </summary>
    readonly List<CatalogEdit> _edits = [];

    /// <summary>
    /// The facility lists in registration order.
    /// </summary>
    readonly List<FacilitiesRule> _facilities = [];

    /// <summary>
    /// The bans in registration order.
    /// </summary>
    readonly List<BanRule> _bans = [];

    /// <summary>
    /// The slot counts in registration order.
    /// </summary>
    readonly List<SlotsRule> _slots = [];

    /// <summary>
    /// Whether registration has closed.
    /// </summary>
    public bool Frozen { get; private set; }

    /// <summary>
    /// Records <paramref name="mod"/>'s deposit of <paramref name="good"/> at a node (0 removes it).
    /// </summary>
    public void SetDeposit(string mod, string nodeId, string good, double perDay)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(nodeId);
        ArgumentException.ThrowIfNullOrEmpty(good);
        if (!double.IsFinite(perDay) || perDay < 0) throw new ArgumentOutOfRangeException(nameof(perDay), perDay, "Must be 0 or more.");

        _deposits.Add(new DepositRule(mod, nodeId, good, perDay));
    }

    /// <summary>
    /// Records <paramref name="mod"/>'s starting facilities for a node, replacing the default seeding's (empty removes them).
    /// </summary>
    public void SetFacilities(string mod, string nodeId, IReadOnlyList<string> types)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(nodeId);
        ArgumentNullException.ThrowIfNull(types);
        _facilities.Add(new FacilitiesRule(mod, nodeId, [.. types]));
    }

    /// <summary>
    /// Records that <paramref name="faction"/> bans <paramref name="good"/>.
    /// </summary>
    public void Ban(string mod, string faction, string good)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(faction);
        ArgumentException.ThrowIfNullOrEmpty(good);
        _bans.Add(new BanRule(mod, faction, good));
    }

    /// <summary>
    /// Records <paramref name="mod"/>'s slot count for a node.
    /// </summary>
    public void SetSlots(string mod, string nodeId, int slots)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(nodeId);
        ArgumentOutOfRangeException.ThrowIfNegative(slots);
        _slots.Add(new SlotsRule(mod, nodeId, slots));
    }

    /// <summary>
    /// Records <paramref name="mod"/>'s deposit of <paramref name="good"/> at every placed town of TOWN record <paramref name="town"/> (null: the
    /// good's yield times the owner's factor; 0 removes it).
    /// </summary>
    public void SetTownDeposit(string mod, string town, string good, double? perDay)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(town);
        ArgumentException.ThrowIfNullOrEmpty(good);
        if (perDay is { } p && (!double.IsFinite(p) || p < 0)) throw new ArgumentOutOfRangeException(nameof(perDay), perDay, "Must be 0 or more.");

        _townDeposits.Add(new TownDepositRule(mod, town, good, perDay));
    }

    /// <summary>
    /// Records <paramref name="mod"/>'s slot count for every placed town of TOWN record <paramref name="town"/>.
    /// </summary>
    public void SetTownSlots(string mod, string town, int slots)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(town);
        ArgumentOutOfRangeException.ThrowIfNegative(slots);
        _townSlots.Add(new TownSlotsRule(mod, town, slots));
    }

    /// <summary>
    /// Records that item record <paramref name="item"/> sold to a shopkeeper counts as <paramref name="perItem"/> units of <paramref name="good"/>
    /// (0 ignores it).
    /// </summary>
    public void MapItem(string mod, string item, string good, double perItem)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(item);
        ArgumentException.ThrowIfNullOrEmpty(good);
        if (!double.IsFinite(perItem) || perItem < 0) throw new ArgumentOutOfRangeException(nameof(perItem), perItem, "Must be 0 or more.");

        _items.Add(new ItemRule(mod, item, good, perItem));
    }

    /// <summary>
    /// Records that <paramref name="nodeId"/> is an estate of <paramref name="parent"/>, or no estate when it is null.
    /// </summary>
    public void SetEstate(string mod, string nodeId, string? parent)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(nodeId);
        if (parent == nodeId) throw new ArgumentException("A node can't be its own estate.", nameof(parent));

        _estates.Add(new EstateRule(mod, nodeId, parent));
    }

    /// <summary>
    /// Records <paramref name="mod"/>'s new good; its id must be <c>&lt;mod&gt;:&lt;name&gt;</c> and new.
    /// </summary>
    public void DefineGood(string mod, GoodType good)
    {
        Open();
        ArgumentNullException.ThrowIfNull(good);
        RequirePrefix(mod, good.Id, "Good");
        ArgumentException.ThrowIfNullOrEmpty(good.Name);
        NotNegative(good.Cats, "cats");
        NotNegative(good.DepositYield, "depositYield");
        if (_edits.OfType<DefineGoodEdit>().Any(e => e.Good.Id == good.Id)) throw new ArgumentException($"Good {good.Id} is defined twice.", nameof(good));

        _edits.Add(new DefineGoodEdit(mod, good));
    }

    /// <summary>
    /// Records <paramref name="mod"/>'s change to any good.
    /// </summary>
    public void ChangeGood(string mod, string goodId, GoodChange change)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(goodId);
        ArgumentNullException.ThrowIfNull(change);
        if (change.Cats is { } cats) NotNegative(cats, "cats");
        if (change.DepositYield is { } yield) NotNegative(yield, "depositYield");
        _edits.Add(new ChangeGoodEdit(mod, goodId, change));
    }

    /// <summary>
    /// Records <paramref name="mod"/>'s new facility type; its id must be <c>&lt;mod&gt;:&lt;name&gt;</c> and new.
    /// </summary>
    public void DefineFacilityType(string mod, FacilityType type)
    {
        Open();
        ArgumentNullException.ThrowIfNull(type);
        RequirePrefix(mod, type.Id, "Facility type");
        ArgumentException.ThrowIfNullOrEmpty(type.Name);
        ArgumentException.ThrowIfNullOrEmpty(type.Output);
        ArgumentNullException.ThrowIfNull(type.Inputs);
        if (!(type.CapPerDay > 0) || !double.IsFinite(type.CapPerDay)) throw new ArgumentOutOfRangeException(nameof(type), type.CapPerDay, "Cap must be above 0.");
        if (_edits.OfType<DefineFacilityEdit>().Any(e => e.Type.Id == type.Id))
            throw new ArgumentException($"Facility type {type.Id} is defined twice.", nameof(type));

        _edits.Add(new DefineFacilityEdit(mod, type));
    }

    /// <summary>
    /// Records <paramref name="mod"/>'s change to any facility type.
    /// </summary>
    public void ChangeFacilityType(string mod, string typeId, FacilityChange change)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(typeId);
        ArgumentNullException.ThrowIfNull(change);
        if (change.CapPerDay is { } cap && (!(cap > 0) || !double.IsFinite(cap)))
            throw new ArgumentOutOfRangeException(nameof(change), cap, "Cap must be above 0.");

        _edits.Add(new ChangeFacilityEdit(mod, typeId, change));
    }

    /// <summary>
    /// Records a new input for a facility type's recipe.
    /// </summary>
    public void AddRecipeInput(string mod, string typeId, RecipeInput input)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(typeId);
        ArgumentNullException.ThrowIfNull(input);
        if (input.Options.Count == 0) throw new ArgumentException("A recipe input needs at least one option.", nameof(input));
        foreach (var option in input.Options) Positive(option);
        _edits.Add(new AddInputEdit(mod, typeId, input));
    }

    /// <summary>
    /// Records a new way to feed input <paramref name="input"/> (counted from 0) of a facility type's recipe.
    /// </summary>
    public void AddRecipeOption(string mod, string typeId, int input, RecipeOption option)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(typeId);
        ArgumentOutOfRangeException.ThrowIfNegative(input);
        ArgumentNullException.ThrowIfNull(option);
        Positive(option);
        _edits.Add(new AddOptionEdit(mod, typeId, input, option));
    }

    /// <summary>
    /// Records that <paramref name="good"/> no longer feeds any input of a facility type's recipe.
    /// </summary>
    public void RemoveRecipeOption(string mod, string typeId, string good)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(typeId);
        ArgumentException.ThrowIfNullOrEmpty(good);
        _edits.Add(new RemoveOptionEdit(mod, typeId, good));
    }

    /// <summary>
    /// Records that a facility type leaves the catalog.
    /// </summary>
    public void RemoveFacilityType(string mod, string typeId)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(typeId);
        _edits.Add(new RemoveFacilityEdit(mod, typeId));
    }

    /// <summary>
    /// <paramref name="catalog"/> with the dependents' edits: every new good, then every new facility type, then the changes in registration order
    /// (so a mod can change what a mod loaded after it defines). An edit that can't apply, or a type left naming a good no mod defines, is
    /// logged and skipped. <paramref name="catalog"/> itself when there are no edits.
    /// </summary>
    public EconomyCatalog Apply(EconomyCatalog catalog, Action<string> log)
    {
        if (_edits.Count == 0) return catalog;

        var draft = new CatalogDraft(catalog);
        var ordered = _edits.OfType<DefineGoodEdit>()
            .Concat<CatalogEdit>(_edits.OfType<DefineFacilityEdit>())
            .Concat(_edits.Where(e => e is not (DefineGoodEdit or DefineFacilityEdit)));
        foreach (var edit in ordered)
        {
            if (edit.Apply(draft) is { } why) log($"{edit.Mod}: {Describe(edit)} ignored: {why}");
        }

        return draft.Finish(log);
    }

    /// <summary>
    /// Closes registration.
    /// </summary>
    public void Freeze() => Frozen = true;

    /// <summary>
    /// Drops everything <paramref name="mod"/> registered (its <c>Initialize</c> failed).
    /// </summary>
    public void Remove(string mod)
    {
        _deposits.RemoveAll(d => d.Mod == mod);
        _facilities.RemoveAll(f => f.Mod == mod);
        _bans.RemoveAll(b => b.Mod == mod);
        _slots.RemoveAll(s => s.Mod == mod);
        _townDeposits.RemoveAll(d => d.Mod == mod);
        _townSlots.RemoveAll(s => s.Mod == mod);
        _items.RemoveAll(i => i.Mod == mod);
        _estates.RemoveAll(e => e.Mod == mod);
        _edits.RemoveAll(e => e.Mod == mod);
    }

    /// <summary>
    /// The deposits in registration order.
    /// </summary>
    internal IReadOnlyList<DepositRule> Deposits => _deposits;

    /// <summary>
    /// The facility lists in registration order.
    /// </summary>
    internal IReadOnlyList<FacilitiesRule> Facilities => _facilities;

    /// <summary>
    /// The bans in registration order.
    /// </summary>
    internal IReadOnlyList<BanRule> Bans => _bans;

    /// <summary>
    /// The slot counts in registration order.
    /// </summary>
    internal IReadOnlyList<SlotsRule> Slots => _slots;

    /// <summary>
    /// The deposits by TOWN record in registration order.
    /// </summary>
    internal IReadOnlyList<TownDepositRule> TownDeposits => _townDeposits;

    /// <summary>
    /// The slot counts by TOWN record in registration order.
    /// </summary>
    internal IReadOnlyList<TownSlotsRule> TownSlots => _townSlots;

    /// <summary>
    /// The item mappings in registration order.
    /// </summary>
    internal IReadOnlyList<ItemRule> Items => _items;

    /// <summary>
    /// The estate links in registration order.
    /// </summary>
    internal IReadOnlyList<EstateRule> Estates => _estates;

    /// <summary>
    /// A catalog edit as the log names it.
    /// </summary>
    static string Describe(CatalogEdit edit) => edit switch
    {
        DefineGoodEdit d => $"good {d.Good.Id}",
        ChangeGoodEdit c => $"change to good {c.Id}",
        DefineFacilityEdit d => $"facility type {d.Type.Id}",
        ChangeFacilityEdit c => $"change to facility type {c.Id}",
        AddInputEdit a => $"new input for {a.Id}",
        AddOptionEdit a => $"{a.Option.Good} for input {a.Input} of {a.Id}",
        RemoveOptionEdit r => $"removing {r.Good} from {r.Id}",
        RemoveFacilityEdit r => $"removing facility type {r.Id}",
        _ => edit.GetType().Name,
    };

    /// <summary>
    /// Throws unless <paramref name="id"/> is <c>&lt;mod&gt;:&lt;name&gt;</c>.
    /// </summary>
    static void RequirePrefix(string mod, string id, string what)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        if (!id.StartsWith(mod + ":", StringComparison.Ordinal) || id.Length == mod.Length + 1)
            throw new ArgumentException($"{what} {id} must be named {mod}:<name>.", nameof(id));
    }

    /// <summary>
    /// Throws unless <paramref name="value"/> is 0 or more and finite.
    /// </summary>
    static void NotNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(name, value, "Must be 0 or more.");
    }

    /// <summary>
    /// Throws unless the option names a good and takes more than 0 of it.
    /// </summary>
    static void Positive(RecipeOption option)
    {
        ArgumentException.ThrowIfNullOrEmpty(option.Good);
        if (!(option.PerOutput > 0) || !double.IsFinite(option.PerOutput))
            throw new ArgumentOutOfRangeException(nameof(option), option.PerOutput, "Must be above 0.");
    }

    /// <summary>
    /// Throws once registration has closed.
    /// </summary>
    void Open()
    {
        if (Frozen) throw new InvalidOperationException("Logistics Core takes economy registrations only in Initialize.");
    }
}
