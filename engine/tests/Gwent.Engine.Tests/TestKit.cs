using Gwent.Engine;

namespace Gwent.Engine.Tests;

/// <summary>Cartas inventadas para las pruebas (independientes de cards.json).</summary>
public static class C
{
    public static readonly CardDef Knight = Unit("knight", RowType.Melee, 5);
    public static readonly CardDef Archer = Unit("archer", RowType.Range, 3);
    public static readonly CardDef Catapult = Unit("catapult", RowType.Siege, 6);
    public static readonly CardDef Weak = Unit("weak", RowType.Melee, 1);
    public static readonly CardDef Hero = Unit("hero", RowType.Melee, 7, gold: true);
    public static readonly CardDef Twin = Unit("twin", RowType.Melee, 2, Ability.SameCardMultiplier);
    public static readonly CardDef Sniper = Unit("sniper", RowType.Range, 4, Ability.KillWeakestEnemy);
    public static readonly CardDef Assassin = Unit("assassin", RowType.Melee, 1, Ability.KillStrongest, gold: true);
    public static readonly CardDef Scout = Unit("scout", RowType.Siege, 2, Ability.Draw1);
    public static readonly CardDef Executioner = Unit("executioner", RowType.Melee, 6, Ability.KillSmallestRow, gold: true);
    public static readonly CardDef Averager = Unit("averager", RowType.Range, 3, Ability.Average);
    public static readonly CardDef Curse = Unit("curse", RowType.Range, 2, Ability.Minus5Strongest);

    public static readonly CardDef Frost = new("frost", "Frost", Faction.Paladins, CardKind.Weather, Row: RowType.Melee);
    public static readonly CardDef Fog = new("fog", "Fog", Faction.Paladins, CardKind.Weather, Row: RowType.Range);
    public static readonly CardDef Sun = new("sun", "Sun", Faction.Paladins, CardKind.Clear);
    public static readonly CardDef Horn = new("horn", "Horn", Faction.Paladins, CardKind.Buff);
    public static readonly CardDef Decoy = new("decoy", "Decoy", Faction.Paladins, CardKind.Decoy);

    public static readonly CardDef NoLeader = new("leader-none", "Nadie", Faction.Paladins, CardKind.Leader);
    public static readonly CardDef TieLeader = new("leader-ties", "Ethernythus", Faction.Paladins, CardKind.Leader, LeaderAbility: LeaderAbility.WinsTies);
    public static readonly CardDef KeepLeader = new("leader-keep", "Lord del Caos", Faction.Monsters, CardKind.Leader, LeaderAbility: LeaderAbility.KeepsRandomUnit);

    private static CardDef Unit(string id, RowType row, int power, Ability ability = Ability.None, bool gold = false) =>
        new(id, id, Faction.Paladins, CardKind.Unit, gold ? Rarity.Gold : Rarity.Silver, row, power, ability);
}

/// <summary>Monta partidas con un tablero concreto, ya en la fase de juego.</summary>
public sealed class Board
{
    public GameState State { get; }
    private int _uid = 1000;

    public Board(CardDef? leader0 = null, CardDef? leader1 = null, ulong seed = 1)
    {
        State = new GameState(
            new PlayerState(0, Faction.Paladins, leader0 ?? C.NoLeader),
            new PlayerState(1, Faction.Monsters, leader1 ?? C.NoLeader),
            new Rng(seed))
        {
            Phase = Phase.Playing,
        };
        State.Players[0].MulliganDone = State.Players[1].MulliganDone = true;
    }

    public CardInstance Hand(int player, CardDef def)
    {
        var c = new CardInstance(_uid++, def, player);
        State.Players[player].Hand.Add(c);
        return c;
    }

    public CardInstance OnBoard(int player, CardDef def, RowType? row = null)
    {
        var c = new CardInstance(_uid++, def, player);
        State.Players[player].Row(row ?? def.Row!.Value).Cards.Add(c);
        return c;
    }

    public void Deck(int player, CardDef def, int count = 1)
    {
        for (int i = 0; i < count; i++) State.Players[player].Deck.Add(new CardInstance(_uid++, def, player));
    }

    /// <summary>Juega una carta de la mano del jugador actual.</summary>
    public void Play(CardInstance card, RowType? row = null, CardInstance? target = null) =>
        Rules.Apply(State, new PlayCard(card.Uid, row, target?.Uid));

    public void Pass() => Rules.Apply(State, Engine.Pass.Instance);

    public int Score(int player) => Rules.Score(State, player);
    public int Power(CardInstance c) => Rules.Power(State, c);
}
