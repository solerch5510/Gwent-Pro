using System;
using Gwent.Engine;

namespace Gwent.Bots
{
    public sealed record MatchResult(int? Winner, int Rounds, int Moves, int Score0Total, int Score1Total);

    /// <summary>Juega una partida completa entre dos bots.</summary>
    public static class MatchRunner
    {
        /// <summary>Límite de seguridad: una partida normal tiene menos de 100 jugadas.</summary>
        public const int MaxMoves = 1000;

        /// <param name="onMove">Opcional: se llama antes de aplicar cada jugada (para registrar la partida).</param>
        public static MatchResult Play(IBot bot0, IBot bot1, Deck deck0, Deck deck1, ulong seed,
                                       Action<GameState, Move>? onMove = null)
        {
            var state = Rules.NewGame(deck0, deck1, seed);
            var bots = new[] { bot0, bot1 };
            int moves = 0;

            while (!state.IsOver)
            {
                if (++moves > MaxMoves) throw new InvalidOperationException($"La partida (semilla {seed}) no termina tras {MaxMoves} jugadas.");
                int current = state.Current;
                var move = bots[current].Choose(new PlayerView(state, current));
                onMove?.Invoke(state, move);
                Rules.Apply(state, move);
            }

            int s0 = 0, s1 = 0;
            foreach (var r in state.History)
            {
                s0 += r.Score0;
                s1 += r.Score1;
            }
            return new MatchResult(state.Winner, state.History.Count, moves, s0, s1);
        }
    }
}
