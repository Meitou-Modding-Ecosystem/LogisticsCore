namespace Logistics.Core;

/// <summary>
/// A dependent's change to the economy's goods or facility types (docs/economy.md "Changing the catalog"), kept in registration order.
/// </summary>
internal abstract record CatalogEdit(string Mod)
{
    /// <summary>
    /// Applies the edit to <paramref name="draft"/>; a reason when it can't (logged and skipped).
    /// </summary>
    public abstract string? Apply(CatalogDraft draft);
}

/// <summary>
/// A dependent's new good.
/// </summary>
internal sealed record DefineGoodEdit(string Mod, GoodType Good) : CatalogEdit(Mod)
{
    /// <inheritdoc />
    public override string? Apply(CatalogDraft draft)
    {
        if (!draft.Goods.TryAdd(Good.Id, Good)) return $"good {Good.Id} already exists";
        return null;
    }
}

/// <summary>
/// A change to any good.
/// </summary>
internal sealed record ChangeGoodEdit(string Mod, string Id, GoodChange Change) : CatalogEdit(Mod)
{
    /// <inheritdoc />
    public override string? Apply(CatalogDraft draft)
    {
        if (!draft.Goods.TryGetValue(Id, out var good)) return $"no good {Id}";

        draft.Goods[Id] = good with
        {
            Name = Change.Name ?? good.Name,
            Tier = Change.Tier ?? good.Tier,
            Cats = Change.Cats ?? good.Cats,
            DepositYield = Change.DepositYield ?? good.DepositYield,
            FoodDeposit = Change.FoodDeposit ?? good.FoodDeposit,
        };
        return null;
    }
}

/// <summary>
/// A dependent's new facility type.
/// </summary>
internal sealed record DefineFacilityEdit(string Mod, FacilityType Type) : CatalogEdit(Mod)
{
    /// <inheritdoc />
    public override string? Apply(CatalogDraft draft)
    {
        if (draft.Index(Type.Id) >= 0) return $"facility type {Type.Id} already exists";

        draft.Types.Add(Type);
        return null;
    }
}

/// <summary>
/// A change to any facility type.
/// </summary>
internal sealed record ChangeFacilityEdit(string Mod, string Id, FacilityChange Change) : CatalogEdit(Mod)
{
    /// <inheritdoc />
    public override string? Apply(CatalogDraft draft) => draft.Update(Id, t => t with
    {
        Name = Change.Name ?? t.Name,
        Output = Change.Output ?? t.Output,
        CapPerDay = Change.CapPerDay ?? t.CapPerDay,
        Inputs = Change.Inputs ?? t.Inputs,
        ArmsWork = Change.ArmsWork ?? t.ArmsWork,
        PaysUpkeep = Change.PaysUpkeep ?? t.PaysUpkeep,
        SeedOn = Change.SeedOn ?? t.SeedOn,
        Upkeep = Change.Upkeep ?? t.Upkeep,
        Build = Change.Build ?? t.Build,
        Convert = Change.Convert ?? t.Convert,
    });
}

/// <summary>
/// A new input added to a facility type's recipe.
/// </summary>
internal sealed record AddInputEdit(string Mod, string Id, RecipeInput Input) : CatalogEdit(Mod)
{
    /// <inheritdoc />
    public override string? Apply(CatalogDraft draft) => draft.Update(Id, t => t with { Inputs = [.. t.Inputs, Input] });
}

/// <summary>
/// A new way to feed one input of a facility type's recipe, tried after its others.
/// </summary>
internal sealed record AddOptionEdit(string Mod, string Id, int Input, RecipeOption Option) : CatalogEdit(Mod)
{
    /// <inheritdoc />
    public override string? Apply(CatalogDraft draft)
    {
        int at = draft.Index(Id);
        if (at < 0) return $"no facility type {Id}";
        if (Input < 0 || Input >= draft.Types[at].Inputs.Count) return $"{Id} has no input {Input}";

        return draft.Update(Id, t => t with { Inputs = [.. t.Inputs.Select((i, n) => n == Input ? Added(i) : i)] });
    }

    /// <summary>
    /// <paramref name="input"/> with the option, in place of any it already has for the same good.
    /// </summary>
    RecipeInput Added(RecipeInput input) => new([.. input.Options.Where(o => o.Good != Option.Good), Option]);
}

/// <summary>
/// A good taken out of every input of a facility type's recipe; an input left with no option goes too.
/// </summary>
internal sealed record RemoveOptionEdit(string Mod, string Id, string Good) : CatalogEdit(Mod)
{
    /// <inheritdoc />
    public override string? Apply(CatalogDraft draft) => draft.Update(Id, t => t with { Inputs = [.. t.Inputs.Select(Without).Where(i => i.Options.Count > 0)] });

    /// <summary>
    /// <paramref name="input"/> without the good.
    /// </summary>
    RecipeInput Without(RecipeInput input) => new([.. input.Options.Where(o => o.Good != Good)]);
}

/// <summary>
/// A facility type taken out of the catalog.
/// </summary>
internal sealed record RemoveFacilityEdit(string Mod, string Id) : CatalogEdit(Mod)
{
    /// <inheritdoc />
    public override string? Apply(CatalogDraft draft)
    {
        int at = draft.Index(Id);
        if (at < 0) return $"no facility type {Id}";

        draft.Types.RemoveAt(at);
        return null;
    }
}

/// <summary>
/// A catalog being changed: its goods and its facility types in seeding order.
/// </summary>
internal sealed class CatalogDraft
{
    /// <summary>
    /// The goods by id.
    /// </summary>
    public SortedDictionary<string, GoodType> Goods { get; }

    /// <summary>
    /// The facility types in seeding order.
    /// </summary>
    public List<FacilityType> Types { get; }

    /// <summary>
    /// A draft of <paramref name="catalog"/>.
    /// </summary>
    public CatalogDraft(EconomyCatalog catalog)
    {
        Goods = new SortedDictionary<string, GoodType>(catalog.Goods.ToDictionary(g => g.Id), StringComparer.Ordinal);
        Types = [.. catalog.FacilitiesInOrder];
    }

    /// <summary>
    /// Where the type with <paramref name="id"/> sits; -1 when there is none.
    /// </summary>
    public int Index(string id) => Types.FindIndex(t => t.Id == id);

    /// <summary>
    /// Replaces the type with <paramref name="id"/> by <paramref name="change"/> of it; a reason when there is none.
    /// </summary>
    public string? Update(string id, Func<FacilityType, FacilityType> change)
    {
        int at = Index(id);
        if (at < 0) return $"no facility type {id}";

        Types[at] = change(Types[at]);
        return null;
    }

    /// <summary>
    /// The finished catalog: each type that names a good the draft lacks, or has a cap of 0 or less, is logged and left out.
    /// </summary>
    public EconomyCatalog Finish(Action<string> log)
    {
        var goodsOnly = new EconomyCatalog(Goods.Values, []);
        var kept = new List<FacilityType>();
        foreach (var type in Types)
        {
            if (goodsOnly.MissingGood(type) is { } missing) log($"facility type {type.Id} left out: it names {missing}, which no mod defines");
            else if (!(type.CapPerDay > 0)) log($"facility type {type.Id} left out: its cap a day is not above 0");
            else kept.Add(type);
        }

        return new EconomyCatalog(Goods.Values, kept);
    }
}
