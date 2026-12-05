using Gwent.Engine;

namespace Gwent.Bots
{
    /// <summary>
    /// Elige una jugada legal al azar. Es la referencia mínima: cualquier bot con un poco de cabeza debería ganarle.
    /// Tiene su propio generador para no alterar la aleatoriedad de la partida.
    /// </summary>
    public sealed class RandomBot : IBot
    {
        private Rng _rng;

        public RandomBot(ulong seed) => _rng = new Rng(seed);

        public string Name => "Random";

        public Move Choose(PlayerView view)
        {
            var moves = view.LegalMoves();
            return moves[_rng.Next(moves.Count)];
        }
    }
}
