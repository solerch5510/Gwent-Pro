using System.Collections.Generic;
using System.Linq;

namespace Gwent.Engine
{
    /// <summary>Una jugada. Se obtienen con <see cref="Rules.LegalMoves"/> y se aplican con <see cref="Rules.Apply"/>.</summary>
    public abstract record Move;

    /// <summary>
    /// Jugar la carta <paramref name="Uid"/> de la mano.
    /// <paramref name="Row"/>: fila elegida (solo para el Buff).
    /// <paramref name="TargetUid"/>: unidad propia que se devuelve a la mano (solo para el Señuelo).
    /// </summary>
    public sealed record PlayCard(int Uid, RowType? Row = null, int? TargetUid = null) : Move
    {
        public override string ToString() =>
            $"Jugar #{Uid}" + (Row is { } r ? $" en {r}" : "") + (TargetUid is { } t ? $" sobre #{t}" : "");
    }

    /// <summary>Pasar: no se vuelve a jugar en esta ronda.</summary>
    public sealed record Pass : Move
    {
        public static readonly Pass Instance = new Pass();
        public override string ToString() => "Pasar";
    }

    /// <summary>Cambiar de 0 a 2 cartas de la mano inicial (decisión D5).</summary>
    public sealed record Mulligan(IReadOnlyList<int> Uids) : Move
    {
        public static readonly Mulligan Keep = new Mulligan(new int[0]);

        // Los records comparan listas por referencia; aquí queremos comparar su contenido.
        public bool Equals(Mulligan? other) => other is not null && Uids.SequenceEqual(other.Uids);
        public override int GetHashCode() => Uids.Aggregate(17, (h, u) => h * 31 + u);
        public override string ToString() => Uids.Count == 0 ? "Mulligan: quedarse la mano" : $"Mulligan: cambiar {string.Join(", ", Uids.Select(u => "#" + u))}";
    }
}
