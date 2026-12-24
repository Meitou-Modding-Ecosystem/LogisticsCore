using Logistics.Core.Policy;
using Logistics.Core;
using Logistics.Runner;
using Meitou.Content;

// dotnet run --project LogisticsRunner -- [--days N] [--towns N] [--nests N] [--seed N] [--save-at HOUR]   (docs/balance-runner.md)
// dotnet run --project LogisticsRunner -- stock [--mods] [--out FILE]   (squad stock on the real map; needs the game install)
// dotnet run --project LogisticsRunner -- economy [--mods] [--trade [--calibrate] [--stores] [--raids [--ransack] [--sack]] [--player NAME [--pressure person|contract|both|campaign] [--actions raid,ambush,contract,sabotage,blockade,hold,assassinate] [--towns N] [--from DAY] [--for DAYS] [--contracts N]] [--caravans N] [--balance] [--no-signatures] [--no-crime] [--odds-power K] [--stress NAME [--stress-extra POINTS] [--stress-player POINTS] [--stress-from DAY] [--stress-for DAYS]] [--seed N]] [--days N] [--out FILE]   (the economy on the real map; needs the game install)
if (args.Length > 0 && args[0] == "stock") return Stock(args[1..]);
if (args.Length > 0 && args[0] == "economy") return Economy(args[1..]);

var options = new RunOptions();
for (int i = 0; i + 1 < args.Length; i += 2)
{
    options = args[i] switch
    {
        "--days" => options with { Days = int.Parse(args[i + 1]) },
        "--towns" => options with { Towns = int.Parse(args[i + 1]) },
        "--nests" => options with { Nests = int.Parse(args[i + 1]) },
        "--seed" => options with { Seed = ulong.Parse(args[i + 1]) },
        "--save-at" => options with { SaveAtHour = int.Parse(args[i + 1]) },
        _ => throw new ArgumentException($"Unknown option {args[i]}."),
    };
}

var report = BalanceRunner.Run(options);
foreach (var day in report.Days)
{
    string held = string.Join(" ", day.Held.Select(h => $"{h.Key}={h.Value}"));
    string events = string.Join(" ", day.Events.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => $"{e.Key}={e.Value}"));
    Console.WriteLine($"day {day.Day,3}  {held}  penalized={day.Penalized}  {events}");
}

if (options.SaveAtHour is not null)
{
    var straight = BalanceRunner.Run(options with { SaveAtHour = null });
    Console.WriteLine(straight.Hash == report.Hash ? "save and load: same hash" : "save and load: HASH DIFFERS");
    if (straight.Hash != report.Hash) return 1;
}

Console.WriteLine($"hash {report.Hash:X16}");
return 0;

// The squad stock report of the real map (docs/balance-runner.md "Squad stock on the real map").
static int Stock(string[] args)
{
    var install = GameInstall.Locate();
    if (install is null)
    {
        Console.Error.WriteLine("No Kenshi install found (KENSHI_PATH or meitou.local.json).");
        return 2;
    }

    var map = StockReport.Load(install, args.Contains("--mods"), m => Console.Error.WriteLine(m));
    Emit(args, StockReport.Write(map));
    return 0;
}

// The economy report of the real map (docs/balance-runner.md "Economy on the real map").
static int Economy(string[] args)
{
    var install = GameInstall.Locate();
    if (install is null)
    {
        Console.Error.WriteLine("No Kenshi install found (KENSHI_PATH or meitou.local.json).");
        return 2;
    }

    int daysAt = Array.IndexOf(args, "--days");
    int days = daysAt >= 0 && daysAt + 1 < args.Length ? int.Parse(args[daysAt + 1]) : 30;
    bool trade = args.Contains("--trade");
    var map = StockReport.Load(install, args.Contains("--mods"), m => Console.Error.WriteLine(m), trade ? TradeRun.Rules() : null);
    var snapshots = new[] { days / 2, days }.Where(d => d > 0).Distinct().ToArray();
    if (!trade)
    {
        Emit(args, EconomyReport.Write(map, days));
        return 0;
    }

    if (Option(args, "--odds-power") is { } power) Roads.OddsPower = double.Parse(power, System.Globalization.CultureInfo.InvariantCulture);
    var player = Player(args, map);
    var run = new TradeRun(map, args.Contains("--calibrate"), args.Contains("--stores"), args.Contains("--raids"), player,
        args.Contains("--ransack") ? RepeatHit.Ransack : RepeatHit.Wreck, Option(args, "--seed") is { } seed ? ulong.Parse(seed) : 0)
    {
        CaravansPerDay = Option(args, "--caravans") is { } c ? int.Parse(c) : LogisticsSettings.DefaultCaravansPerDay,
        Balance = args.Contains("--balance"),
        MarketAware = !args.Contains("--no-prices"),
        Sack = args.Contains("--sack"),
        UseSignatures = !args.Contains("--no-signatures"),
        UseCrime = !args.Contains("--no-crime"),
        Stress = Stress(args, map, days),
    };
    Emit(args, run.Run(days, snapshots));
    return 0;
}

// The stress plan from --stress NAME [--stress-extra POINTS (1800)] [--stress-player POINTS (0)] [--stress-from DAY (11)] [--stress-for DAYS], or null.
static StressPlan? Stress(string[] args, StockReport.RealMap map, int days)
{
    if (Option(args, "--stress") is not { } name) return null;

    string faction = Faction(map, name);
    double extra = Option(args, "--stress-extra") is { } e ? double.Parse(e, System.Globalization.CultureInfo.InvariantCulture) : 1_800;
    double player = Option(args, "--stress-player") is { } p ? double.Parse(p, System.Globalization.CultureInfo.InvariantCulture) : 0;
    int from = Option(args, "--stress-from") is { } f ? int.Parse(f) : 11;
    int span = Option(args, "--stress-for") is { } d ? int.Parse(d) : days;
    return new StressPlan(faction, extra, player, from, span);
}

// The faction id holding a node whose name is NAME.
static string Faction(StockReport.RealMap map, string name) => map.Network.Nodes().Select(n => n.Owner).OfType<string>().Distinct()
    .FirstOrDefault(o => string.Equals(map.Db.Find(o)?.Name, name, StringComparison.OrdinalIgnoreCase))
    ?? throw new ArgumentException($"No faction named {name} holds a node.");

// The player's plan from --player NAME [--pressure person|contract|both|campaign] [--actions raid,ambush,contract,sabotage,blockade,hold,assassinate] [--towns N] [--from DAY] [--for DAYS] [--contracts N], or null.
static PlayerPlan? Player(string[] args, StockReport.RealMap map)
{
    int at = Array.IndexOf(args, "--player");
    if (at < 0 || at + 1 >= args.Length) return null;

    string name = args[at + 1];
    string faction = map.Network.Nodes().Select(n => n.Owner).OfType<string>().Distinct()
        .FirstOrDefault(o => string.Equals(map.Db.Find(o)?.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"No faction named {name} holds a node.");
    var pressure = Option(args, "--pressure") is { } p ? Enum.Parse<Pressure>(p, ignoreCase: true) : Pressure.Both;
    int from = Option(args, "--from") is { } f ? int.Parse(f) : 11;
    int days = Option(args, "--for") is { } d ? int.Parse(d) : 30;
    int contracts = Option(args, "--contracts") is { } c ? int.Parse(c) : 1;
    int towns = Option(args, "--towns") is { } t ? int.Parse(t) : 4;
    PlayerActions? only = Option(args, "--actions") is { } a
        ? a.Split(',').Aggregate(PlayerActions.None, (all, x) => all | Enum.Parse<PlayerActions>(x, ignoreCase: true))
        : null;
    return new PlayerPlan(faction, pressure, from, days, contracts, towns, only);
}

// The value after an option, or null.
static string? Option(string[] args, string name)
{
    int at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

// Writes a report to --out's file, else the console.
static void Emit(string[] args, string report)
{
    int outAt = Array.IndexOf(args, "--out");
    if (outAt >= 0 && outAt + 1 < args.Length) File.WriteAllText(args[outAt + 1], report);
    else Console.Write(report);
}
