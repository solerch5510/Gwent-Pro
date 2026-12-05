using System.Collections.Generic;
using System.Linq;

namespace Gwent.Engine
{
    /// <summary>
    /// Lo que un jugador puede ver de la partida: su mano, el tablero, los cementerios y cuántas
    /// cartas le quedan al rival, pero no la mano del rival ni el orden de los mazos.
    /// Los bots solo reciben esto, así no pueden hacer trampa.
    /// </summary>
    public sealed class PlayerView
    {
        private readonly GameState _state;

        public PlayerView(GameState state, int me)
        {
            _state = state;
            Me = me;
        }

        public int Me { get; }
        public int OpponentIndex => 1 - Me;
        public Phase Phase => _state.Phase;
        public int Round => _state.Round;
        public bool IsMyTurn => _state.Current == Me && !_state.IsOver;

        public IReadOnlyList<CardInstance> MyHand => _state.Players[Me].Hand;
        public int HandCount(int player) => _state.Players[player].Hand.Count;
        public int DeckCount(int player) => _state.Players[player].Deck.Count;
        public IReadOnlyList<CardInstance> Graveyard(int player) => _state.Players[player].Graveyard;
        public IReadOnlyList<Row> Rows(int player) => _state.Players[player].Rows;
        public IReadOnlyList<CardInstance> Weather => _state.Weather;
        public CardDef Leader(int player) => _state.Players[player].Leader;
        public Faction Faction(int player) => _state.Players[player].Faction;
        public bool Passed(int player) => _state.Players[player].Passed;
        public int RoundsWon(int player) => _state.Players[player].RoundsWon;
        public IReadOnlyList<RoundResult> History => _state.History;

        public int Score(int player) => Rules.Score(_state, player);
        public int Power(CardInstance card) => Rules.Power(_state, card);

        /// <summary>Jugadas legales (vacío si no es mi turno).</summary>
        public IReadOnlyList<Move> LegalMoves() => IsMyTurn ? Rules.LegalMoves(_state) : new Move[0];

        /// <summary>
        /// Simula una jugada <b>propia</b> sobre una copia del estado y devuelve la vista resultante.
        /// Sirve a los bots que evalúan "¿cómo queda el tablero si juego esto?".
        /// Ojo: la copia incluye la información oculta, así que úsala solo para mirar lo que es visible.
        /// </summary>
        public PlayerView Preview(Move move)
        {
            var copy = _state.Clone();
            Rules.Apply(copy, move);
            return new PlayerView(copy, Me);
        }

        /// <summary>Cartas visibles en el tablero de un jugador.</summary>
        public IEnumerable<CardInstance> BoardCards(int player) => _state.Players[player].BoardCards;

        public bool IsOver => _state.IsOver;
        public int? Winner => _state.Winner;
    }
}
