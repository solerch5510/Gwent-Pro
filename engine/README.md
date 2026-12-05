# Motor headless de Gwent-Pro

Las reglas del juego en C# puro, sin Unity, para simular miles de partidas y entrenar o evaluar oponentes de IA.
Las reglas que implementa están en [docs/reglas-canonicas.md](../docs/reglas-canonicas.md), y el porqué de cada decisión en
[docs/decisiones.md](../docs/decisiones.md).

## Requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download). No hace falta Unity.

## Proyectos

| Proyecto | Para qué | Target |
|---|---|---|
| `src/Gwent.Engine` | estado (`GameState`), reglas (`Rules.LegalMoves`, `Rules.Apply`, `Rules.Score`) y lo que ve cada jugador (`PlayerView`) | netstandard2.1 / C# 9 (compatible con Unity 2022.3) |
| `src/Gwent.Bots` | interfaz `IBot`, bots y `MatchRunner` | netstandard2.1 / C# 9 |
| `src/Gwent.Data` | carga `data/cards.json` y arma los mazos | net10.0 |
| `src/Gwent.Sim` | simulador por consola | net10.0 |
| `tools/ExportCards` | genera `data/cards.json` a partir de los `.asset` de Unity | net10.0 |
| `tests/Gwent.Engine.Tests` | pruebas xUnit, una o más por regla | net10.0 |

## Uso

Todos los comandos se ejecutan desde la carpeta `engine/`:

```powershell
dotnet test
```

```powershell
dotnet run --project src/Gwent.Sim -c Release -- --a random --b random --games 10000 --seed 1
```

```powershell
dotnet run --project src/Gwent.Sim -- --log 7
```

El último muestra una partida jugada a jugada.

Si cambian las cartas en Unity, regenera el JSON:

```powershell
dotnet run --project tools/ExportCards
```

## Cómo se usa desde código

```csharp
var catalog = CardCatalog.LoadDefault();
var state = Rules.NewGame(catalog.DeckFor(Faction.Paladins), catalog.DeckFor(Faction.Monsters), seed: 42);

while (!state.IsOver)
{
    var moves = Rules.LegalMoves(state);   // Mulligan, PlayCard o Pass
    Rules.Apply(state, moves[0]);
}
Console.WriteLine(state.Winner);           // 0, 1 o null (empate)
```

## Ideas de diseño

- **Estado y reglas separados**: `GameState` solo guarda datos y `Rules` es una clase estática sin estado.
  `GameState.Clone()` hace una copia profunda (incluido el generador aleatorio), que es lo que necesita MCTS.
- **El poder se calcula, no se guarda** (D3): no hay listas de cartas "ya afectadas" como en el original.
- **Partidas reproducibles** (D8): toda la aleatoriedad sale de `GameState.Rng`, a partir de una semilla.
- **Información oculta**: los bots reciben un `PlayerView`, no el `GameState`, así que no ven la mano del rival.

## Estado

- [x] Reglas, con las cartas del DSL (efecto 9) aún sin aplicar
- [x] Bot aleatorio y simulador
- [ ] Bot codicioso
- [ ] MCTS
- [ ] Migrar el DSL
- [ ] Conectarlo a Unity

Primera medición (Random contra Random, 20 000 partidas): sale 50/50, como se espera entre dos bots iguales.
Pero quien juega con **Monsters gana un 57 %** de las veces.
Habrá que ver si ese desequilibrio de las facciones se mantiene con bots que juegan mejor.
