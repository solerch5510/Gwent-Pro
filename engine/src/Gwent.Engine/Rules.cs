using System;
using System.Collections.Generic;
using System.Linq;

namespace Gwent.Engine
{
    public sealed class InvalidMoveException : Exception
    {
        public InvalidMoveException(string message) : base(message) { }
    }

    /// <summary>
    /// Reglas del juego (docs/reglas-canonicas.md). No tiene estado: todo vive en <see cref="GameState"/>.
    /// </summary>
    public static class Rules
    {
        public const int StartingHand = 10;
        public const int MaxHand = 10;
        public const int MaxMulligan = 2;
        public const int RoundsToWin = 2;
        public const int CardsDrawnPerNewRound = 2;

        // ------------------------------------------------------------------ preparación

        /// <summary>Crea una partida: baraja, roba la mano inicial y entra en la fase de mulligan.</summary>
        public static GameState NewGame(Deck deck0, Deck deck1, ulong seed, int firstPlayer = 0)
        {
            if (firstPlayer != 0 && firstPlayer != 1) throw new ArgumentOutOfRangeException(nameof(firstPlayer));

            var s = new GameState(
                new PlayerState(0, deck0.Faction, deck0.Leader),
                new PlayerState(1, deck1.Faction, deck1.Leader),
                new Rng(seed));

            int uid = 1;
            var decks = new[] { deck0, deck1 };
            for (int p = 0; p < 2; p++)
            {
                foreach (var def in decks[p].Cards)
                {
                    s.Players[p].Deck.Add(new CardInstance(uid++, def, p));
                }
                s.Rng.Shuffle(s.Players[p].Deck);
                Draw(s.Players[p], StartingHand);
            }
            s.NextUid = uid;

            s.Current = firstPlayer;
            s.RoundStarter = firstPlayer;
            s.Phase = Phase.Mulligan;
            return s;
        }

        // ------------------------------------------------------------------ jugadas legales

        /// <summary>
        /// Jugadas legales del jugador actual. Las copias idénticas de una carta en la mano
        /// generan una sola jugada (son intercambiables), así el árbol de búsqueda es más pequeño.
        /// </summary>
        public static IReadOnlyList<Move> LegalMoves(GameState s)
        {
            var moves = new List<Move>();
            if (s.IsOver) return moves;

            var me = s.CurrentPlayer;
            var distinctHand = DistinctByDef(me.Hand);

            if (s.Phase == Phase.Mulligan)
            {
                moves.Add(Mulligan.Keep);
                foreach (var c in distinctHand) moves.Add(new Mulligan(new[] { c.Uid }));

                // Parejas: sin repetir combinaciones de cartas idénticas.
                var seenPairs = new HashSet<(string, string)>();
                for (int i = 0; i < me.Hand.Count; i++)
                {
                    for (int j = i + 1; j < me.Hand.Count; j++)
                    {
                        var a = me.Hand[i].Def.Id;
                        var b = me.Hand[j].Def.Id;
                        var key = string.CompareOrdinal(a, b) <= 0 ? (a, b) : (b, a);
                        if (seenPairs.Add(key)) moves.Add(new Mulligan(new[] { me.Hand[i].Uid, me.Hand[j].Uid }));
                    }
                }
                return moves;
            }

            moves.Add(Pass.Instance);
            foreach (var card in distinctHand)
            {
                switch (card.Def.Kind)
                {
                    case CardKind.Unit:
                    case CardKind.Weather:
                    case CardKind.Clear:
                        moves.Add(new PlayCard(card.Uid));
                        break;
                    case CardKind.Buff:
                        foreach (var row in me.Rows)
                        {
                            if (row.Buff == null) moves.Add(new PlayCard(card.Uid, row.Type));
                        }
                        break;
                    case CardKind.Decoy:
                        foreach (var target in me.BoardCards)
                        {
                            if (IsDecoyTarget(target)) moves.Add(new PlayCard(card.Uid, TargetUid: target.Uid));
                        }
                        break;
                }
            }
            return moves;
        }

        private static List<CardInstance> DistinctByDef(List<CardInstance> cards)
        {
            var seen = new HashSet<string>();
            var result = new List<CardInstance>();
            foreach (var c in cards)
            {
                if (seen.Add(c.Def.Id)) result.Add(c);
            }
            return result;
        }

        /// <summary>El señuelo solo puede devolver a la mano unidades de plata.</summary>
        private static bool IsDecoyTarget(CardInstance c) => c.Def.IsUnit && !c.Def.IsGold;

        // ------------------------------------------------------------------ aplicar jugadas

        /// <summary>Aplica una jugada al estado (lo modifica). Lanza <see cref="InvalidMoveException"/> si no es legal.</summary>
        public static void Apply(GameState s, Move move)
        {
            if (s.IsOver) throw new InvalidMoveException("La partida ya terminó.");

            switch (move)
            {
                case Mulligan m when s.Phase == Phase.Mulligan:
                    DoMulligan(s, m);
                    break;
                case Pass _ when s.Phase == Phase.Playing:
                    s.CurrentPlayer.Passed = true;
                    AdvanceTurn(s);
                    break;
                case PlayCard p when s.Phase == Phase.Playing:
                    DoPlayCard(s, p);
                    break;
                default:
                    throw new InvalidMoveException($"La jugada '{move}' no es válida en la fase {s.Phase}.");
            }
        }

        private static void DoMulligan(GameState s, Mulligan m)
        {
            var me = s.CurrentPlayer;
            if (m.Uids.Count > MaxMulligan) throw new InvalidMoveException($"Solo se pueden cambiar hasta {MaxMulligan} cartas.");
            if (m.Uids.Distinct().Count() != m.Uids.Count) throw new InvalidMoveException("Carta repetida en el mulligan.");

            var returned = new List<CardInstance>();
            foreach (var uid in m.Uids)
            {
                var card = me.Hand.FirstOrDefault(c => c.Uid == uid)
                           ?? throw new InvalidMoveException($"La carta #{uid} no está en la mano.");
                returned.Add(card);
            }

            foreach (var c in returned) me.Hand.Remove(c);
            Draw(me, returned.Count);          // primero se roba...
            me.Deck.AddRange(returned);        // ...y luego las devueltas se barajan dentro del mazo
            s.Rng.Shuffle(me.Deck);
            me.MulliganDone = true;

            var other = s.Opponent(me.Index);
            if (!other.MulliganDone)
            {
                s.Current = other.Index;
            }
            else
            {
                s.Phase = Phase.Playing;
                s.Current = s.RoundStarter;
            }
        }

        private static void DoPlayCard(GameState s, PlayCard move)
        {
            var me = s.CurrentPlayer;
            var card = me.Hand.FirstOrDefault(c => c.Uid == move.Uid)
                       ?? throw new InvalidMoveException($"La carta #{move.Uid} no está en la mano.");

            switch (card.Def.Kind)
            {
                case CardKind.Unit:
                    var rowType = card.Def.Row ?? throw new InvalidMoveException($"'{card.Def.Name}' no tiene fila.");
                    me.Hand.Remove(card);
                    me.Row(rowType).Cards.Add(card);
                    ResolveAbility(s, me, card);
                    break;

                case CardKind.Weather:
                    me.Hand.Remove(card);
                    s.Weather.Add(card);
                    break;

                case CardKind.Clear:
                    // Decisión D4: el despeje solo quita climas.
                    me.Hand.Remove(card);
                    foreach (var w in s.Weather) s.Players[w.Owner].Graveyard.Add(w);
                    s.Weather.Clear();
                    me.Graveyard.Add(card);
                    break;

                case CardKind.Buff:
                    var buffRow = move.Row ?? throw new InvalidMoveException("El Buff necesita una fila.");
                    if (me.Row(buffRow).Buff != null) throw new InvalidMoveException($"La fila {buffRow} ya tiene Buff.");
                    me.Hand.Remove(card);
                    me.Row(buffRow).Buff = card;
                    break;

                case CardKind.Decoy:
                    var targetUid = move.TargetUid ?? throw new InvalidMoveException("El señuelo necesita un objetivo.");
                    var row = me.Rows.FirstOrDefault(r => r.Cards.Any(c => c.Uid == targetUid))
                              ?? throw new InvalidMoveException($"La carta #{targetUid} no está en tu tablero.");
                    int index = row.Cards.FindIndex(c => c.Uid == targetUid);
                    var target = row.Cards[index];
                    if (!IsDecoyTarget(target)) throw new InvalidMoveException($"El señuelo no puede usarse sobre '{target.Def.Name}'.");
                    me.Hand.Remove(card);
                    row.Cards[index] = card;
                    target.ResetModifiers();
                    me.Hand.Add(target);
                    break;

                default:
                    throw new InvalidMoveException($"'{card.Def.Name}' no se puede jugar.");
            }

            // Quedarse sin cartas al jugar equivale a pasar.
            if (me.Hand.Count == 0) me.Passed = true;
            AdvanceTurn(s);
        }

        /// <summary>Pasa el turno al rival si no ha pasado; si los dos han pasado, termina la ronda.</summary>
        private static void AdvanceTurn(GameState s)
        {
            var me = s.CurrentPlayer;
            var opp = s.Opponent(me.Index);
            if (me.Passed && opp.Passed)
            {
                EndRound(s);
            }
            else if (!opp.Passed)
            {
                s.Current = opp.Index;
            }
            // si el rival ya pasó y yo no, sigo jugando yo
        }

        // ------------------------------------------------------------------ efectos

        private static void ResolveAbility(GameState s, PlayerState me, CardInstance played)
        {
            var opp = s.Opponent(me.Index);
            switch (played.Def.Ability)
            {
                case Ability.KillWeakestEnemy:
                {
                    var target = SelectBy(s, TargetableUnits(opp), weakest: true);
                    if (target != null) RemoveFromBoard(s, target);
                    break;
                }
                case Ability.KillStrongest:
                {
                    var candidates = TargetableUnits(opp).Concat(TargetableUnits(me)).Where(c => c != played);
                    var target = SelectBy(s, candidates, weakest: false);
                    if (target != null) RemoveFromBoard(s, target);
                    break;
                }
                case Ability.Draw1:
                    Draw(me, 1);
                    break;
                case Ability.KillSmallestRow:
                {
                    // Filas no vacías, primero las del rival (desempate).
                    var rows = opp.Rows.Concat(me.Rows).Where(r => r.Cards.Count > 0).ToList();
                    if (rows.Count == 0) break;
                    int min = rows.Min(r => r.Cards.Count);
                    var row = rows.First(r => r.Cards.Count == min);
                    foreach (var c in row.Cards.Where(c => !c.Def.IsGold).ToList()) RemoveFromBoard(s, c);
                    break;
                }
                case Ability.Average:
                {
                    var units = TargetableUnits(me).Concat(TargetableUnits(opp)).ToList();
                    if (units.Count == 0) break;
                    int average = units.Sum(c => Power(s, c)) / units.Count;
                    foreach (var c in units)
                    {
                        c.SetPower = average;
                        c.Delta = 0;
                    }
                    break;
                }
                case Ability.Minus5Strongest:
                {
                    var candidates = TargetableUnits(opp).Concat(TargetableUnits(me)).Where(c => c != played);
                    var target = SelectBy(s, candidates, weakest: false);
                    if (target != null) target.Delta -= 5;
                    break;
                }
                case Ability.None:
                case Ability.SameCardMultiplier: // pasivo: se tiene en cuenta en Power()
                case Ability.Dsl:                // decisión D6: llegará con la migración del DSL
                    break;
            }
        }

        /// <summary>Unidades de plata en el tablero de un jugador (las de oro son inmunes).</summary>
        private static IEnumerable<CardInstance> TargetableUnits(PlayerState p) =>
            p.BoardCards.Where(c => c.Def.IsUnit && !c.Def.IsGold);

        /// <summary>La de menor (o mayor) poder; en caso de empate, la primera en el orden dado.</summary>
        private static CardInstance? SelectBy(GameState s, IEnumerable<CardInstance> candidates, bool weakest)
        {
            CardInstance? best = null;
            int bestPower = 0;
            foreach (var c in candidates)
            {
                int p = Power(s, c);
                if (best == null || (weakest ? p < bestPower : p > bestPower))
                {
                    best = c;
                    bestPower = p;
                }
            }
            return best;
        }

        private static void RemoveFromBoard(GameState s, CardInstance card)
        {
            foreach (var p in s.Players)
            {
                foreach (var row in p.Rows)
                {
                    if (row.Cards.Remove(card))
                    {
                        card.ResetModifiers();
                        s.Players[card.Owner].Graveyard.Add(card);
                        return;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ fin de ronda

        private static void EndRound(GameState s)
        {
            int score0 = Score(s, 0);
            int score1 = Score(s, 1);
            bool won0, won1;
            if (score0 != score1)
            {
                won0 = score0 > score1;
                won1 = !won0;
            }
            else
            {
                bool tie0 = s.Players[0].Leader.LeaderAbility == LeaderAbility.WinsTies;
                bool tie1 = s.Players[1].Leader.LeaderAbility == LeaderAbility.WinsTies;
                // Si solo uno tiene el desempate, gana; si no, los dos se apuntan la ronda (decisión D7).
                won0 = tie0 || !tie1;
                won1 = tie1 || !tie0;
            }

            s.History.Add(new RoundResult(s.Round, score0, score1, won0, won1));
            if (won0) s.Players[0].RoundsWon++;
            if (won1) s.Players[1].RoundsWon++;

            foreach (var p in s.Players) ClearBoard(s, p);
            foreach (var w in s.Weather) s.Players[w.Owner].Graveyard.Add(w);
            s.Weather.Clear();

            bool over0 = s.Players[0].RoundsWon >= RoundsToWin;
            bool over1 = s.Players[1].RoundsWon >= RoundsToWin;
            if (over0 || over1)
            {
                s.Phase = Phase.GameOver;
                s.Winner = over0 && over1 ? (int?)null : over0 ? 0 : 1;
                return;
            }

            s.Round++;
            foreach (var p in s.Players)
            {
                p.Passed = false;
                Draw(p, CardsDrawnPerNewRound);
            }

            int starter = won0 && !won1 ? 0
                        : won1 && !won0 ? 1
                        : 1 - s.RoundStarter;
            s.RoundStarter = starter;
            s.Current = starter;
        }

        private static void ClearBoard(GameState s, PlayerState p)
        {
            CardInstance? keep = null;
            if (p.Leader.LeaderAbility == LeaderAbility.KeepsRandomUnit)
            {
                var units = p.BoardCards.Where(c => c.Def.IsUnit).ToList();
                if (units.Count > 0) keep = units[s.Rng.Next(units.Count)];
            }

            foreach (var row in p.Rows)
            {
                foreach (var c in row.Cards)
                {
                    c.ResetModifiers();
                    if (c != keep) s.Players[c.Owner].Graveyard.Add(c);
                }
                row.Cards.Clear();
                if (keep != null && keep.Def.Row == row.Type) row.Cards.Add(keep);

                if (row.Buff != null)
                {
                    s.Players[row.Buff.Owner].Graveyard.Add(row.Buff);
                    row.Buff = null;
                }
            }
        }

        // ------------------------------------------------------------------ poder y puntuación

        /// <summary>Poder actual de una carta del tablero (docs/reglas-canonicas.md §4). Fuera del tablero vale 0.</summary>
        public static int Power(GameState s, CardInstance card)
        {
            foreach (var p in s.Players)
            {
                foreach (var row in p.Rows)
                {
                    if (row.Cards.Contains(card)) return Power(s, row, card);
                }
            }
            return 0;
        }

        private static int Power(GameState s, Row row, CardInstance c)
        {
            if (!c.Def.IsUnit) return 0;                  // señuelo
            if (c.Def.IsGold) return c.Def.BasePower;     // inmune

            // El clima no anula la carta: cambia su base a 1, y los multiplicadores se aplican encima
            // (con buff: 1 × 2 = 2). Así se comportaba el juego en Unity (decisión D10).
            int value = s.IsWeatherActive(row.Type) ? 1 : (c.SetPower ?? c.Def.BasePower);
            if (c.Def.Ability == Ability.SameCardMultiplier)
            {
                value *= row.Cards.Count(x => x.Def.Id == c.Def.Id);
            }
            if (row.Buff != null) value *= 2;
            return Math.Max(0, value + c.Delta);
        }

        public static int Score(GameState s, int player)
        {
            int total = 0;
            foreach (var row in s.Players[player].Rows)
            {
                foreach (var c in row.Cards) total += Power(s, row, c);
            }
            return total;
        }

        // ------------------------------------------------------------------ utilidades

        /// <summary>Roba hasta <paramref name="count"/> cartas sin pasar de <see cref="MaxHand"/>. Con el mazo vacío no hace nada.</summary>
        private static void Draw(PlayerState p, int count)
        {
            for (int i = 0; i < count && p.Hand.Count < MaxHand && p.Deck.Count > 0; i++)
            {
                p.Hand.Add(p.Deck[0]);
                p.Deck.RemoveAt(0);
            }
        }
    }
}
