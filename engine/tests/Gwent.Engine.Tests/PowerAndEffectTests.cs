using Gwent.Engine;

namespace Gwent.Engine.Tests;

public class PowerAndEffectTests
{
    // ------------------------------------------------------------ clima, despeje, buff

    [Fact]
    public void Weather_SetsSilverUnitsOnBothSidesToOne_GoldIsImmune()
    {
        var b = new Board();
        var mine = b.OnBoard(0, C.Knight);
        var theirs = b.OnBoard(1, C.Knight);
        var hero = b.OnBoard(1, C.Hero);
        var archer = b.OnBoard(1, C.Archer);
        var frost = b.Hand(0, C.Frost);
        b.Hand(0, C.Knight);

        b.Play(frost);

        Assert.Equal(1, b.Power(mine));
        Assert.Equal(1, b.Power(theirs));
        Assert.Equal(7, b.Power(hero));
        Assert.Equal(3, b.Power(archer)); // otra fila
    }

    [Fact]
    public void Weather_SetsTheBaseToOne_ButBuffStillDoubles_AndClearRestoresIt()
    {
        // El ejemplo de Ernesto: carta A de poder 3 en una fila con buff.
        //   con buff y clima → 1 × 2 = 2;   despeje → 3 × 2 = 6
        var b = new Board();
        var a = b.OnBoard(0, C.Archer);                                      // A: poder base 3 (fila Range)
        b.State.Players[0].Row(RowType.Range).Buff = new CardInstance(1, C.Horn, 0);
        var fog = b.Hand(1, C.Fog);                                          // clima de la fila Range
        var sun = b.Hand(0, C.Sun);
        b.Hand(0, C.Knight);
        b.Hand(1, C.Knight);
        b.State.Current = 1;

        Assert.Equal(6, b.Power(a));   // solo buff: 3 × 2

        b.Play(fog);
        Assert.Equal(2, b.Power(a));   // clima + buff: 1 × 2

        b.Play(sun);
        Assert.Equal(6, b.Power(a));   // despeje: vuelve a 3 × 2
    }

    [Fact]
    public void Weather_SameCardMultiplierStillAppliesOnTopOfOne()
    {
        // Como SameCardEffect en Unity: con clima, cada copia vale 1 × (número de copias).
        var b = new Board();
        var t = b.OnBoard(0, C.Twin);
        b.OnBoard(0, C.Twin);
        b.State.Weather.Add(new CardInstance(1, C.Frost, 1));
        Assert.Equal(2, b.Power(t));
    }

    [Fact]
    public void Clear_RemovesOnlyWeather_BuffStays()
    {
        var b = new Board();
        var knight = b.OnBoard(0, C.Knight);
        b.State.Players[0].Row(RowType.Melee).Buff = new CardInstance(1, C.Horn, 0);
        var frost = b.Hand(1, C.Frost);
        var sun = b.Hand(0, C.Sun);
        b.Hand(0, C.Knight);
        b.Hand(1, C.Knight);
        b.State.Current = 1;

        b.Play(frost);
        Assert.Equal(2, b.Power(knight)); // clima: base 1, y el buff la duplica

        b.Play(sun);
        Assert.Equal(10, b.Power(knight)); // despeje: solo quita el clima (decisión D4)
        Assert.Empty(b.State.Weather);
        Assert.Contains(b.State.Players[1].Graveyard, c => c.Def == C.Frost); // al cementerio de su dueño
        Assert.Contains(b.State.Players[0].Graveyard, c => c.Def == C.Sun);
    }

    [Fact]
    public void Buff_DoublesSilverUnitsInThatRowOnly_IncludingLaterOnes()
    {
        var b = new Board();
        var knight = b.OnBoard(0, C.Knight);
        var hero = b.OnBoard(0, C.Hero);
        var archer = b.OnBoard(0, C.Archer);
        var horn = b.Hand(0, C.Horn);
        var later = b.Hand(0, C.Weak);
        b.Hand(0, C.Archer); // para no quedarse sin cartas (eso pasaría automáticamente y cerraría la ronda)
        b.Hand(1, C.Knight);
        b.Hand(1, C.Knight);

        b.Play(horn, RowType.Melee);
        Assert.Equal(10, b.Power(knight));
        Assert.Equal(7, b.Power(hero));
        Assert.Equal(3, b.Power(archer));

        b.Pass();
        b.Play(later);
        Assert.Equal(2, b.Power(later));
    }

    [Fact]
    public void Buff_CannotBePlayedTwiceOnTheSameRow()
    {
        var b = new Board();
        b.State.Players[0].Row(RowType.Melee).Buff = new CardInstance(1, C.Horn, 0);
        b.Hand(0, C.Horn);
        var moves = Rules.LegalMoves(b.State).OfType<PlayCard>().ToList();
        Assert.DoesNotContain(moves, m => m.Row == RowType.Melee);
        Assert.Equal(2, moves.Count);
    }

    [Fact]
    public void SameCard_MultipliesByCopiesInTheSameRow()
    {
        var b = new Board();
        var t1 = b.OnBoard(0, C.Twin);
        var t2 = b.OnBoard(0, C.Twin);
        b.OnBoard(0, C.Twin);
        Assert.Equal(6, b.Power(t1));
        Assert.Equal(18, b.Score(0));

        b.State.Players[0].Row(RowType.Melee).Buff = new CardInstance(1, C.Horn, 0);
        Assert.Equal(12, b.Power(t2));
    }

    // ------------------------------------------------------------ efectos de unidad

    [Fact]
    public void KillWeakestEnemy_TargetsTheOpponentEvenIfMyCardIsWeaker()
    {
        // Bug 1 del original: si lo jugaba J1, eliminaba una carta propia.
        var b = new Board();
        var myWeak = b.OnBoard(0, C.Weak);
        var theirWeakest = b.OnBoard(1, C.Archer);
        b.OnBoard(1, C.Knight);
        b.OnBoard(1, C.Hero); // oro: inmune aunque fuera la más débil
        var sniper = b.Hand(0, C.Sniper);
        b.Hand(0, C.Knight);

        b.Play(sniper);

        Assert.Contains(theirWeakest, b.State.Players[1].Graveyard);
        Assert.Contains(myWeak, b.State.Players[0].Row(RowType.Melee).Cards);
    }

    [Fact]
    public void KillWeakest_TieGoesToTheFirstCardInRowOrder()
    {
        var b = new Board();
        var first = b.OnBoard(1, C.Archer);   // Range
        var second = b.OnBoard(1, C.Archer);  // Range, llegó después
        var sniper = b.Hand(0, C.Sniper);
        b.Hand(0, C.Knight);

        b.Play(sniper);

        Assert.Contains(first, b.State.Players[1].Graveyard);
        Assert.DoesNotContain(second, b.State.Players[1].Graveyard);
    }

    [Fact]
    public void KillStrongest_CanHitMyOwnCard_ButNeverGold()
    {
        var b = new Board();
        var myStrong = b.OnBoard(0, C.Catapult); // 6
        b.OnBoard(1, C.Knight);                  // 5
        b.OnBoard(1, C.Hero);                    // 7, oro
        var assassin = b.Hand(0, C.Assassin);
        b.Hand(0, C.Knight);

        b.Play(assassin);

        Assert.Contains(myStrong, b.State.Players[0].Graveyard);
    }

    [Fact]
    public void Draw1_DrawsOneCard_AndDoesNothingWithAnEmptyDeck()
    {
        var b = new Board();
        var scout = b.Hand(0, C.Scout);
        var scout2 = b.Hand(0, C.Scout);
        b.Deck(0, C.Knight);
        b.Hand(1, C.Knight);
        b.Hand(1, C.Knight);

        b.Play(scout);
        Assert.Equal(2, b.State.Players[0].Hand.Count);

        b.Pass();
        b.Play(scout2); // mazo vacío: no falla (bug 7)
        Assert.Single(b.State.Players[0].Hand);
    }

    [Fact]
    public void KillSmallestRow_PrefersTheOpponentsRowOnTies_AndSparesGold()
    {
        var b = new Board();
        var myArcher = b.OnBoard(0, C.Archer);   // mi fila Range: 1 carta
        var theirArcher = b.OnBoard(1, C.Archer); // su fila Range: 1 carta
        b.OnBoard(1, C.Knight);
        b.OnBoard(1, C.Knight);
        var exec = b.Hand(0, C.Executioner);      // va a mi Melee (1 carta tras jugarla)
        b.Hand(0, C.Knight);

        b.Play(exec);

        Assert.Contains(theirArcher, b.State.Players[1].Graveyard);
        Assert.Contains(myArcher, b.State.Players[0].Row(RowType.Range).Cards);
        Assert.Contains(exec, b.State.Players[0].Row(RowType.Melee).Cards); // su propia fila: es de oro
    }

    [Fact]
    public void Average_UsesCurrentPowersIncludingThePlayedCard_AndSkipsGold()
    {
        var b = new Board();
        var k = b.OnBoard(0, C.Knight);    // 5
        var c = b.OnBoard(1, C.Catapult);  // 6
        var hero = b.OnBoard(1, C.Hero);   // 7, oro
        var avg = b.Hand(0, C.Averager);   // 3
        b.Hand(0, C.Knight);

        b.Play(avg);

        // (5 + 6 + 3) / 3 = 4
        Assert.Equal(4, b.Power(k));
        Assert.Equal(4, b.Power(c));
        Assert.Equal(4, b.Power(avg));
        Assert.Equal(7, b.Power(hero));
    }

    [Fact]
    public void Minus5_HitsTheStrongestSilver_AndNeverGoesBelowZero()
    {
        var b = new Board();
        var k = b.OnBoard(1, C.Knight);
        var curse = b.Hand(0, C.Curse);
        b.Hand(0, C.Knight);

        b.Play(curse);

        Assert.Equal(0, b.Power(k));
    }

    [Fact]
    public void Decoy_ReturnsTheUnitToHandWithModifiersCleared()
    {
        var b = new Board();
        var k = b.OnBoard(0, C.Knight);
        k.SetPower = 1;
        var hero = b.OnBoard(0, C.Hero);
        var decoy = b.Hand(0, C.Decoy);
        b.Hand(0, C.Knight);

        var targets = Rules.LegalMoves(b.State).OfType<PlayCard>().Where(m => m.Uid == decoy.Uid).ToList();
        Assert.Single(targets); // el héroe de oro no es un objetivo válido

        b.Play(decoy, target: k);

        Assert.Contains(k, b.State.Players[0].Hand);
        Assert.Null(k.SetPower);
        Assert.Contains(decoy, b.State.Players[0].Row(RowType.Melee).Cards);
        Assert.Equal(0, b.Power(decoy));
    }
}
