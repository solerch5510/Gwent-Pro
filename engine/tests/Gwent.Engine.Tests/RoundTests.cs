using Gwent.Bots;
using Gwent.Data;
using Gwent.Engine;

namespace Gwent.Engine.Tests;

public class RoundTests
{
    [Fact]
    public void HigherScoreWinsTheRound_WinnerStartsNext_EachPlayerDrawsTwo()
    {
        var b = new Board();
        b.OnBoard(0, C.Knight);
        b.OnBoard(1, C.Catapult);
        b.Deck(0, C.Archer, 5);
        b.Deck(1, C.Archer, 5);

        b.Pass();
        b.Pass();

        var s = b.State;
        Assert.Equal(new RoundResult(1, 5, 6, false, true), s.History.Single());
        Assert.Equal(1, s.Players[1].RoundsWon);
        Assert.Equal(2, s.Round);
        Assert.Equal(1, s.Current);
        Assert.All(s.Players, p => Assert.Equal(2, p.Hand.Count));
        Assert.All(s.Players, p => Assert.Empty(p.BoardCards));
        Assert.All(s.Players, p => Assert.False(p.Passed));
    }

    [Fact]
    public void Tie_IsWonByTheLeaderWithWinsTies()
    {
        var b = new Board(leader0: C.NoLeader, leader1: C.TieLeader);
        b.OnBoard(0, C.Knight);
        b.OnBoard(1, C.Knight);
        b.Pass();
        b.Pass();
        Assert.Equal(new RoundResult(1, 5, 5, false, true), b.State.History.Single());
    }

    [Fact]
    public void Tie_WithoutTieBreaker_GivesTheRoundToBoth_AndCanEndInADraw()
    {
        var b = new Board();
        b.State.Players[0].RoundsWon = 1;
        b.State.Players[1].RoundsWon = 1;
        b.Pass();
        b.Pass();
        Assert.True(b.State.IsOver);
        Assert.Null(b.State.Winner);
    }

    [Fact]
    public void Tie_WithoutTieBreaker_NextRoundStartsWithTheOtherPlayer()
    {
        var b = new Board();
        b.Pass();
        b.Pass();
        Assert.Equal(1, b.State.RoundStarter);
        Assert.Equal(1, b.State.Current);
    }

    [Fact]
    public void KeepsRandomUnit_LeaderKeepsExactlyOneOfItsUnits_WithModifiersCleared()
    {
        var b = new Board(leader1: C.KeepLeader);
        b.OnBoard(1, C.Knight).SetPower = 1;
        b.OnBoard(1, C.Archer).SetPower = 1;
        b.OnBoard(1, C.Catapult).SetPower = 1;
        b.OnBoard(0, C.Knight);
        b.Pass();
        b.Pass();

        var kept = b.State.Players[1].BoardCards.ToList();
        Assert.Single(kept);
        Assert.Null(kept[0].SetPower);
        Assert.Equal(2, b.State.Players[1].Graveyard.Count);
        Assert.Empty(b.State.Players[0].BoardCards);
    }

    [Fact]
    public void RoundEnd_SendsWeatherAndBuffsToTheirOwnersGraveyards()
    {
        var b = new Board();
        b.State.Weather.Add(new CardInstance(1, C.Frost, 1));
        b.State.Players[0].Row(RowType.Range).Buff = new CardInstance(2, C.Horn, 0);
        b.Pass();
        b.Pass();
        Assert.Empty(b.State.Weather);
        Assert.Null(b.State.Players[0].Row(RowType.Range).Buff);
        Assert.Contains(b.State.Players[1].Graveyard, c => c.Uid == 1);
        Assert.Contains(b.State.Players[0].Graveyard, c => c.Uid == 2);
    }

    [Fact]
    public void NewRoundDraw_NeverExceedsTenCards()
    {
        var b = new Board();
        for (int i = 0; i < 9; i++) b.Hand(0, C.Archer);
        b.Deck(0, C.Knight, 5);
        b.OnBoard(0, C.Knight);
        b.State.Current = 1;
        b.Pass();          // pasa J1
        b.Pass();          // pasa J0 (le toca: J1 ya pasó)
        Assert.Equal(10, b.State.Players[0].Hand.Count);
    }

    [Fact]
    public void GameEndsWhenAPlayerWinsTwoRounds()
    {
        var b = new Board();
        b.State.Players[0].RoundsWon = 1;
        b.OnBoard(0, C.Knight);
        b.Pass();
        b.Pass();
        Assert.True(b.State.IsOver);
        Assert.Equal(0, b.State.Winner);
        Assert.Empty(Rules.LegalMoves(b.State));
        Assert.Throws<InvalidMoveException>(() => b.Pass());
    }

    /// <summary>
    /// Prueba de robustez: miles de partidas aleatorias con las cartas reales terminan,
    /// duran como mucho 3 rondas y no se pierde ni se duplica ninguna carta en ningún momento.
    /// </summary>
    [Fact]
    public void RandomGames_AlwaysFinish_AndConserveCards()
    {
        var catalog = CardCatalog.LoadDefault();
        var paladins = catalog.DeckFor(Faction.Paladins);
        var monsters = catalog.DeckFor(Faction.Monsters);

        for (ulong seed = 0; seed < 2000; seed++)
        {
            var result = MatchRunner.Play(new RandomBot(seed + 100), new RandomBot(seed + 200), paladins, monsters, seed,
                (state, move) => AssertCardsConserved(state));
            Assert.InRange(result.Rounds, 2, 3);
        }
    }

    private static void AssertCardsConserved(GameState s)
    {
        var all = new List<CardInstance>(s.Weather);
        foreach (var p in s.Players)
        {
            all.AddRange(p.Deck);
            all.AddRange(p.Hand);
            all.AddRange(p.Graveyard);
            all.AddRange(p.BoardCards);
            all.AddRange(p.Rows.Where(r => r.Buff != null).Select(r => r.Buff!));
        }
        Assert.Equal(84, all.Count);
        Assert.Equal(84, all.Select(c => c.Uid).Distinct().Count());
    }
}
