// Simulador por consola: enfrenta a dos bots durante muchas partidas.
//
//   dotnet run --project src/Gwent.Sim -c Release -- --a random --b random --games 10000 --seed 1
//   dotnet run --project src/Gwent.Sim -- --log 1        (muestra una partida jugada a jugada)
//
// Para que el resultado sea justo, se rotan asientos y facciones: el bot A juega
// una cuarta parte de las partidas en cada combinación (asiento 0/1 × Paladins/Monsters).
// El asiento 0 empieza la primera ronda.

using System.Diagnostics;
using Gwent.Bots;
using Gwent.Data;
using Gwent.Engine;

var opts = Options.Parse(args);
var catalog = CardCatalog.LoadDefault();
var decks = new Dictionary<Faction, Deck>
{
    [Faction.Paladins] = catalog.DeckFor(Faction.Paladins),
    [Faction.Monsters] = catalog.DeckFor(Faction.Monsters),
};

if (opts.LogSeed is { } logSeed)
{
    PrintGame(opts, decks, logSeed);
    return 0;
}

int winsA = 0, winsB = 0, draws = 0, rounds = 0, moves = 0;
var winsAByConfig = new int[4];
var sw = Stopwatch.StartNew();

for (int i = 0; i < opts.Games; i++)
{
    ulong seed = opts.Seed + (ulong)i;
    int config = i % 4;
    bool aInSeat0 = config % 2 == 0;
    Faction aFaction = config < 2 ? Faction.Paladins : Faction.Monsters;
    Faction bFaction = aFaction == Faction.Paladins ? Faction.Monsters : Faction.Paladins;

    IBot a = Bots.Create(opts.BotA, seed * 2 + 1);
    IBot b = Bots.Create(opts.BotB, seed * 2 + 2);
    var result = aInSeat0
        ? MatchRunner.Play(a, b, decks[aFaction], decks[bFaction], seed)
        : MatchRunner.Play(b, a, decks[bFaction], decks[aFaction], seed);

    int aSeat = aInSeat0 ? 0 : 1;
    if (result.Winner == null) draws++;
    else if (result.Winner == aSeat) { winsA++; winsAByConfig[config]++; }
    else winsB++;
    rounds += result.Rounds;
    moves += result.Moves;
}
sw.Stop();

int n = opts.Games;
Console.WriteLine($"{opts.BotA} (A) vs {opts.BotB} (B): {n} partidas, semilla {opts.Seed}");
Console.WriteLine($"  Victorias A: {winsA,6} ({Pct(winsA, n)})  IC95% {Wilson(winsA, n)}");
Console.WriteLine($"  Victorias B: {winsB,6} ({Pct(winsB, n)})");
Console.WriteLine($"  Empates:     {draws,6} ({Pct(draws, n)})");
Console.WriteLine($"  Rondas/partida: {(double)rounds / n:F2}   Jugadas/partida: {(double)moves / n:F1}");
Console.WriteLine($"  Victorias de A por configuración (de {n / 4} partidas cada una):");
string[] names = { "asiento 0, Paladins", "asiento 1, Paladins", "asiento 0, Monsters", "asiento 1, Monsters" };
for (int c = 0; c < 4; c++)
{
    int games = n / 4 + (c < n % 4 ? 1 : 0);
    Console.WriteLine($"    {names[c],-22} {Pct(winsAByConfig[c], games)}");
}
Console.WriteLine($"  Tiempo: {sw.Elapsed.TotalSeconds:F2} s ({n / Math.Max(sw.Elapsed.TotalSeconds, 1e-9):F0} partidas/s)");
return 0;

static string Pct(int k, int n) => n == 0 ? "-" : $"{100.0 * k / n:F1}%";

// Intervalo de Wilson al 95%: cuánto nos podemos fiar de la tasa de victorias observada.
static string Wilson(int k, int n)
{
    if (n == 0) return "-";
    const double z = 1.96;
    double p = (double)k / n;
    double denom = 1 + z * z / n;
    double center = (p + z * z / (2 * n)) / denom;
    double half = z * Math.Sqrt(p * (1 - p) / n + z * z / (4.0 * n * n)) / denom;
    return $"[{100 * (center - half):F1}%, {100 * (center + half):F1}%]";
}

static void PrintGame(Options opts, Dictionary<Faction, Deck> decks, ulong seed)
{
    IBot a = Bots.Create(opts.BotA, seed * 2 + 1);
    IBot b = Bots.Create(opts.BotB, seed * 2 + 2);
    int lastRound = 1;
    var result = MatchRunner.Play(a, b, decks[Faction.Paladins], decks[Faction.Monsters], seed, (state, move) =>
    {
        if (state.Round != lastRound)
        {
            var r = state.History[^1];
            Console.WriteLine($"--- Fin de la ronda {r.Round}: {r.Score0} - {r.Score1}");
            lastRound = state.Round;
        }
        var who = state.Current == 0 ? $"J0 {a.Name}" : $"J1 {b.Name}";
        string desc = move switch
        {
            PlayCard p => $"juega {state.Find(p.Uid)}" +
                          (p.Row is { } row ? $" en {row}" : "") +
                          (p.TargetUid is { } t ? $" sobre {state.Find(t)}" : ""),
            _ => move.ToString()!,
        };
        Console.WriteLine($"R{state.Round} [{Rules.Score(state, 0),3} - {Rules.Score(state, 1),3}] {who}: {desc}");
    });
    Console.WriteLine($"--- Rondas: {result.Rounds}. Ganador: {(result.Winner is { } w ? $"J{w}" : "empate")}");
}

static class Bots
{
    public static IBot Create(string name, ulong seed) => name.ToLowerInvariant() switch
    {
        "random" => new RandomBot(seed),
        _ => throw new ArgumentException($"Bot desconocido '{name}'. Disponibles: random"),
    };
}

sealed record Options(string BotA, string BotB, int Games, ulong Seed, ulong? LogSeed)
{
    public static Options Parse(string[] args)
    {
        var o = new Options("random", "random", 1000, 1, null);
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Falta el valor de {args[i]}");
            o = args[i] switch
            {
                "--a" => o with { BotA = Next() },
                "--b" => o with { BotB = Next() },
                "--games" => o with { Games = int.Parse(Next()) },
                "--seed" => o with { Seed = ulong.Parse(Next()) },
                "--log" => o with { LogSeed = ulong.Parse(Next()) },
                _ => throw new ArgumentException($"Opción desconocida '{args[i]}'"),
            };
        }
        return o;
    }
}
