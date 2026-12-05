using Gwent.Engine;

namespace Gwent.Bots
{
    /// <summary>Un jugador automático. Solo ve la partida a través de <see cref="PlayerView"/>.</summary>
    public interface IBot
    {
        string Name { get; }

        /// <summary>Elige una de las jugadas de <see cref="PlayerView.LegalMoves"/>. Solo se llama cuando es su turno.</summary>
        Move Choose(PlayerView view);
    }
}
