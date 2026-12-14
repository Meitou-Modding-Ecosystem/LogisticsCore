using System.Reflection;
using System.Text.Json;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Data.World;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace Logistics.Seed;

/// <summary>
/// A vanilla squad type: a SQUAD_TEMPLATE or UNIQUE_SQUAD_TEMPLATE of the loaded game. <see cref="Heads"/> is its expected size (people and animals);
/// <see cref="StatsPointsPerHead"/> its members' worth from their <c>combat stats</c> on the tier ladder times their race's factor (null when no
/// member resolves) and
/// <see cref="EstimatedPointsPerHead"/> that times the calibration (<see cref="VanillaSquads.Calibration"/>); <see cref="Measured"/> the SquadArena
/// measurement of the template, when there is one and the loaded template still has the size it was measured at.
/// </summary>
public sealed record VanillaSquadType(string Template, string Name, string? Faction, double Heads, double? StatsPointsPerHead,
    double? EstimatedPointsPerHead, MeasuredSquad? Measured);

/// <summary>
/// A SquadArena measurement (results/lcv-values, base game data): the whole squad's <see cref="Points"/> with <see cref="Fighters"/> people on
/// average per roll. <see cref="Heads"/> is Logistics Core's expected size of the template on the same data, which the loaded template must keep
/// for the measurement to apply. <see cref="Capped"/> means it beat every rung of its ladder, so <see cref="Points"/> is a floor.
/// </summary>
public sealed record MeasuredSquad(string Template, string Name, double Points, double Fighters, double Heads, bool Capped)
{
    /// <summary>
    /// Points per head as measured.
    /// </summary>
    public double PointsPerHead => Points / Fighters;
}

/// <summary>
/// Squads a node starts with: <see cref="Squads"/> of <see cref="Template"/>, from the town's resident table.
/// </summary>
public sealed record VanillaGarrison(string NodeId, string Template, int Squads);

/// <summary>
/// Builds the vanilla squad types and the squads each town node starts with from a world's population data (docs/squad-stock.md).
/// </summary>
public static class VanillaSquads
{
    /// <summary>
    /// The squad type id of a template.
    /// </summary>
    public static string TypeId(string template) => "vanilla:" + template;

    /// <summary>
    /// How far the loaded template's expected size may stray from the measured one before the measurement no longer describes it (the mod list
    /// changed the roster).
    /// </summary>
    public const double MeasuredSizeTolerance = 0.1;

    #region Types

    /// <summary>
    /// Every squad template of the loaded game, sorted by template id, its stats estimate calibrated against the measurements that still apply.
    /// </summary>
    public static IReadOnlyList<VanillaSquadType> Types(GameDatabase db, IReadOnlyDictionary<string, MeasuredSquad>? measured = null,
        IReadOnlyDictionary<string, double>? races = null)
    {
        ArgumentNullException.ThrowIfNull(db);
        measured ??= Measured;
        races ??= RaceFactors;
        var raw = SquadTemplate.LoadAll(db)
            .Select(t => Type(db, t, measured, races))
            .OrderBy(t => t.Template, StringComparer.Ordinal)
            .ToList();
        double k = Calibration(raw);
        return [.. raw.Select(t => t with { EstimatedPointsPerHead = t.StatsPointsPerHead * k })];
    }

    /// <summary>
    /// One template as a squad type, not yet calibrated.
    /// </summary>
    static VanillaSquadType Type(GameDatabase db, SquadTemplate template, IReadOnlyDictionary<string, MeasuredSquad> measured,
        IReadOnlyDictionary<string, double> races)
    {
        double heads = Heads(template);
        var m = measured.GetValueOrDefault(template.Id);
        if (m is not null && Math.Abs(heads - m.Heads) > MeasuredSizeTolerance * m.Heads) m = null;

        double? stats = EstimatePointsPerHead(db, template, races);
        return new VanillaSquadType(template.Id, template.Name, template.Faction, heads, stats, stats, m);
    }

    /// <summary>
    /// What the stats estimate is multiplied by: the geometric mean of measured over estimated points per head across the measured templates that
    /// still apply and beat less than the whole ladder (a capped measurement is only a floor); 1 when there are none. The ladder's people carry one
    /// basic kit, so real squads' gear and races put them above it.
    /// </summary>
    public static double Calibration(IEnumerable<VanillaSquadType> types)
    {
        var logs = types
            .Where(t => t.Measured is { Capped: false } && t.StatsPointsPerHead > 0)
            .Select(t => Math.Log(t.Measured!.PointsPerHead / t.StatsPointsPerHead!.Value))
            .ToList();
        return logs.Count == 0 ? 1 : Math.Exp(logs.Average());
    }

    /// <summary>
    /// The expected size: the game's own (<see cref="SquadFactory.ExpectedSize"/>: the leader, <c>squad</c>, <c>squad2</c>, <c>animals</c>,
    /// <c>animals2</c>) plus the mean of <c>num random chars</c> picks from the <c>choosefrom list</c>.
    /// </summary>
    public static double Heads(SquadTemplate template) => SquadFactory.ExpectedSize(template, 1) + RandomPicks(template);

    /// <summary>
    /// The mean number of <c>choosefrom list</c> picks.
    /// </summary>
    static double RandomPicks(SquadTemplate template)
    {
        if (template.ChooseFrom.Count == 0) return 0;

        int min = template.NumRandomChars, max = Math.Max(min, template.NumRandomCharsMax);
        return (min + max) / 2.0;
    }

    /// <summary>
    /// The mean worth of a member, each member's points from its <c>combat stats</c> (<see cref="SquadPrices.PointsForStats"/>) times its race's
    /// factor (<see cref="RaceOf"/>; a race without one counts 1), weighted by how many of it the template makes on average; null when none of its
    /// members' records is in the database.
    /// </summary>
    public static double? EstimatePointsPerHead(GameDatabase db, SquadTemplate template, IReadOnlyDictionary<string, double>? races = null)
    {
        races ??= RaceFactors;
        double points = 0, weight = 0;
        foreach (var (id, count) in Members(template))
        {
            if (count <= 0 || db.Find(id) is not { } record) continue;

            double race = races.GetValueOrDefault(RaceOf(record), 1);
            points += count * race * SquadPrices.PointsForStats(record.GetInt("combat stats"));
            weight += count;
        }

        return weight > 0 ? points / weight : null;
    }

    /// <summary>
    /// A character's race: its first <c>race</c> link, else the Greenlander (<see cref="Greenlander"/>), as SquadArena's fit reads it.
    /// </summary>
    public static string RaceOf(GameRecord character) =>
        character.GetReferences("race") is { Count: > 0 } races ? races[0].TargetStringId : Greenlander;

    /// <summary>
    /// The Greenlander RACE record: the race factors' baseline.
    /// </summary>
    public const string Greenlander = "17-gamedata.quack";

    /// <summary>
    /// Each member record with the mean number the template makes of it.
    /// </summary>
    static IEnumerable<(string Id, double Count)> Members(SquadTemplate template)
    {
        if (template.Leader is { } leader) yield return (leader.Id, 1);

        foreach (var list in (IReadOnlyList<RecordLink>[])[template.Squad, template.Squad2, template.Animals, template.Animals2])
            foreach (var e in list)
                yield return (e.Id, EntryCount(e));

        double picks = RandomPicks(template), total = template.ChooseFrom.Sum(PickWeight);
        if (picks <= 0 || total <= 0) yield break;

        foreach (var e in template.ChooseFrom) yield return (e.Id, picks * PickWeight(e) / total);
    }

    /// <summary>
    /// The mean count of a member entry: v0 when v1 is 0 or the sentinel 100, else the middle of v0..v1 (a reversed range gives v0).
    /// </summary>
    static double EntryCount(RecordLink e)
    {
        if (e.V0 <= 0 && e.V1 <= 0) return 0;
        if (e.V1 is 0 or 100 || e.V1 < e.V0) return e.V0;
        return Math.Max(1, (e.V0 + e.V1) / 2.0);
    }

    /// <summary>
    /// A <c>choosefrom list</c> weight: v0, with 0 counting as 100.
    /// </summary>
    static double PickWeight(RecordLink e) => e.V0 == 0 ? 100 : Math.Max(0, e.V0);

    #endregion

    #region Garrisons

    /// <summary>
    /// The squads every ownable node with a holder starts with: its resident table (<see cref="ResidentHomes.Entries"/>, v0 squads per template).
    /// Roaming squads are not a garrison (their v0 is a pool weight, 800 for the slavers' caravans, not a count). World-state gates are not tested:
    /// a node stocks what its town can field. Sorted by node, then template.
    /// </summary>
    public static IReadOnlyList<VanillaGarrison> Garrisons(PopulationData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var garrisons = new List<VanillaGarrison>();
        foreach (var site in data.Sites)
        {
            if (string.IsNullOrEmpty(site.InstanceId) || !VanillaNodes.IsOwnable(site.Record.Type)) continue;

            garrisons.AddRange(Garrison(data, site));
        }

        return [.. garrisons
            .OrderBy(g => g.NodeId, StringComparer.Ordinal)
            .ThenBy(g => g.Template, StringComparer.Ordinal)];
    }

    /// <summary>
    /// One town's resident squads.
    /// </summary>
    static IEnumerable<VanillaGarrison> Garrison(PopulationData data, TownSite site)
    {
        string? factionId = site.Town.Faction ?? site.Record.Faction;
        int f = factionId is null ? -1 : data.FactionIndex(factionId);
        if (f < 0) return [];

        string node = VanillaNodes.NodeId(site);
        return ResidentHomes.Entries(site.Town, data.Factions[f])
            .Where(e => ResidentHomes.IsTemplate(data.Db.Find(e.Id)))
            .Select(e => new VanillaGarrison(node, e.Id, e.V0));
    }

    #endregion

    #region Measured

    /// <summary>
    /// SquadArena's base-game measurements by template id (the embedded <c>vanilla-squad-points.json</c>), without the excluded ones.
    /// </summary>
    public static IReadOnlyDictionary<string, MeasuredSquad> Measured => EmbeddedFile.Value.Measured;

    /// <summary>
    /// Measurements left out, by template id, with why (the Anti-Slavers' crossbow squad, which the melee arena favours).
    /// </summary>
    public static IReadOnlyDictionary<string, string> Excluded => EmbeddedFile.Value.Excluded;

    /// <summary>
    /// SquadArena's race factors by RACE id, at the same stats and kit (the Greenlander 1).
    /// </summary>
    public static IReadOnlyDictionary<string, double> RaceFactors => EmbeddedFile.Value.Races;

    /// <summary>
    /// The embedded file, read once.
    /// </summary>
    static readonly Lazy<Embedded> EmbeddedFile = new(LoadEmbedded);

    /// <summary>
    /// The embedded file's contents.
    /// </summary>
    sealed record Embedded(Dictionary<string, MeasuredSquad> Measured, Dictionary<string, string> Excluded, Dictionary<string, double> Races);

    /// <summary>
    /// Reads the embedded file.
    /// </summary>
    static Embedded LoadEmbedded()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Logistics.Seed.vanilla-squad-points.json")
            ?? throw new InvalidOperationException("vanilla-squad-points.json is not embedded.");
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var file = JsonSerializer.Deserialize<MeasuredFile>(stream, options) ?? throw new InvalidDataException("Empty vanilla-squad-points.json.");
        return new Embedded(
            file.Squads.Where(s => s.Exclude is null).ToDictionary(s => s.Template, s => s.Squad, StringComparer.Ordinal),
            file.Squads.Where(s => s.Exclude is not null).ToDictionary(s => s.Template, s => s.Exclude!, StringComparer.Ordinal),
            file.Races.ToDictionary(r => r.Race, r => r.Factor, StringComparer.Ordinal));
    }

    /// <summary>
    /// The measurements file.
    /// </summary>
    sealed record MeasuredFile(string Source, IReadOnlyList<RaceEntry> Races, IReadOnlyList<SquadEntry> Squads);

    /// <summary>
    /// One race factor in the file.
    /// </summary>
    sealed record RaceEntry(string Race, string Name, double Factor);

    /// <summary>
    /// One measured squad in the file; <see cref="Exclude"/> says why it is left out, when it is.
    /// </summary>
    sealed record SquadEntry(string Template, string Name, double Points, double Fighters, double Heads, bool Capped, string? Exclude)
    {
        /// <summary>
        /// The measurement.
        /// </summary>
        public MeasuredSquad Squad => new(Template, Name, Points, Fighters, Heads, Capped);
    }

    #endregion
}
