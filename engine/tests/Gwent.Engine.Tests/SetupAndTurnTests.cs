using Gwent.Data;
using Gwent.Engine;

namespace Gwent.Engine.Tests;

public class SetupAndTurnTests
{
    private static Deck SimpleDeck(CardDef leader) =>
        new(Faction.Paladins, leader, Enumerable.Repeat(C.Knight, 20).Concat(Enumerable.Repeat(C.Archer, 20)).ToList());

    [Fact]
    public void CardsJson_HasFullDecksForBothFactions()
    {
        var catalog = CardCatalog.LoadDefault();
        foreach (var f in new[] { Faction.Paladins, Faction.Monsters })
        {
            var deck = catalog.DeckFor(f);
            Assert.Equal(42, deck.Cards.Count);
            Assert.Equal(CardKind.Leader, deck.Leader.Kind);
        }
    }

    [Fact]
    public void NewGame_DealsTenCardsAndStartsInMulligan()
    {
        var s = Rules.NewGame(SimpleDeck(C.NoLeader), SimpleDeck(C.NoLeader), seed: 3);
        Assert.Equal(Phase.Mulligan, s.Phase);
        Assert.All(s.Players, p => Assert.Equal(10, p.Hand.Count));
        Assert.All(s.Players, p => Assert.Equal(30, p.Deck.Count));
        Assert.Equal(0, s.Current);
    }

    [Fact]
    public void NewGame_IsReproducibleWithSameSeed_AndShuffled()
    {
        var catalog = CardCatalog.LoadDefault();
        var d = catalog.DeckFor(Faction.Paladins);
        string Hand(ulong seed) => string.Join(",", Rules.NewGame(d, d, seed).Players[0].Hand.Select(c => c.Def.Id));
        Assert.Equal(Hand(42), Hand(42));
        Assert.NotEqual(Hand(42), Hand(43)); // antes el robo inicial no se barajaba (bug 4)
    }

    [Fact]
    public void Mulligan_ReplacesUpToTwoCards_ThenPlayStartsWithFirstPlayer()
    {
        var s = Rules.NewGame(SimpleDeck(C.NoLeader), SimpleDeck(C.NoLeader), seed: 5);
        var two = s.Players[0].Hand.Take(2).Select(c => c.Uid).ToArray();

        Rules.Apply(s, new Mulligan(two));
        Assert.Equal(10, s.Players[0].Hand.Count);
        Assert.Equal(30, s.Players[0].Deck.Count);
        Assert.Equal(1, s.Current);

        Rules.Apply(s, Mulligan.Keep);
        Assert.Equal(Phase.Playing, s.Phase);
        Assert.Equal(0, s.Current);
    }

    [Fact]
    public void Mulligan_MoreThanTwoCards_IsRejected()
    {
        var s = Rules.NewGame(SimpleDeck(C.NoLeader), SimpleDeck(C.NoLeader), seed: 5);
        var three = s.Players[0].Hand.Take(3).Select(c => c.Uid).ToArray();
        Assert.Throws<InvalidMoveException>(() => Rules.Apply(s, new Mulligan(three)));
    }

    [Fact]
    public void LegalMoves_IdenticalCopiesProduceOneMove()
    {
        var b = new Board();
        b.Hand(0, C.Knight);
        b.Hand(0, C.Knight);
        b.Hand(0, C.Archer);
        var moves = Rules.LegalMoves(b.State);
        Assert.Equal(3, moves.Count); // pasar + caballero + arquero
    }

    [Fact]
    public void Turns_Alternate_AndAfterOpponentPassesYouKeepPlaying()
    {
        var b = new Board();
        var k1 = b.Hand(0, C.Knight);
        var k2 = b.Hand(0, C.Knight);
        b.Hand(0, C.Archer);
        b.Hand(1, C.Archer);

        b.Play(k1);
        Assert.Equal(1, b.State.Current);
        b.Pass();
        Assert.Equal(0, b.State.Current);
        b.Play(k2);
        Assert.Equal(0, b.State.Current); // el rival pasó: sigo yo
        Assert.Equal(10, b.Score(0));
    }

    [Fact]
    public void PlayingYourLastCard_PassesAutomatically()
    {
        var b = new Board();
        var k = b.Hand(0, C.Knight);
        b.Hand(1, C.Archer);
        b.Hand(1, C.Archer);
        b.Play(k);
        Assert.True(b.State.Players[0].Passed);
        Assert.Equal(1, b.State.Current);
    }

    [Fact]
    public void PlayingCardNotInHand_IsRejected()
    {
        var b = new Board();
        b.Hand(0, C.Knight);
        Assert.Throws<InvalidMoveException>(() => Rules.Apply(b.State, new PlayCard(9999)));
    }

    [Fact]
    public void Clone_IsIndependent_AndContinuesTheSameRandomSequence()
    {
        var s = Rules.NewGame(SimpleDeck(C.NoLeader), SimpleDeck(C.NoLeader), seed: 9);
        var copy = s.Clone();
        Rules.Apply(copy, new Mulligan(new[] { copy.Players[0].Hand[0].Uid }));
        Assert.Equal(Phase.Mulligan, s.Phase);
        Assert.False(s.Players[0].MulliganDone);
        Assert.Equal(10, s.Players[0].Hand.Count);

        // El generador se copia por valor: la copia sigue la misma secuencia que el original.
        var twin = s.Clone();
        Assert.Equal(s.Rng.NextULong(), twin.Rng.NextULong());
    }
}
