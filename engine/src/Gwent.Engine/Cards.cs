using System;
using System.Collections.Generic;

namespace Gwent.Engine
{
    public enum Faction { Paladins, Monsters }

    public enum CardKind { Unit, Weather, Clear, Buff, Decoy, Leader }

    public enum Rarity { Silver, Gold }

    /// <summary>Las tres filas de cada jugador. El valor entero es el índice en <see cref="PlayerState.Rows"/>.</summary>
    public enum RowType { Melee = 0, Range = 1, Siege = 2 }

    /// <summary>Efecto que se aplica al jugar una unidad (ver docs/reglas-canonicas.md §5).</summary>
    public enum Ability
    {
        None,
        KillWeakestEnemy,
        KillStrongest,
        Draw1,
        KillSmallestRow,
        Average,
        SameCardMultiplier,
        Minus5Strongest,
        /// <summary>Efecto definido con el DSL. Aún no se aplica (decisión D6).</summary>
        Dsl,
    }

    public enum LeaderAbility { None, WinsTies, KeepsRandomUnit }

    /// <summary>Datos inmutables de una carta: lo que viene de cards.json.</summary>
    public sealed record CardDef(
        string Id,
        string Name,
        Faction Faction,
        CardKind Kind,
        Rarity Rarity = Rarity.Silver,
        RowType? Row = null,
        int BasePower = 0,
        Ability Ability = Ability.None,
        LeaderAbility LeaderAbility = LeaderAbility.None,
        string Description = "")
    {
        public bool IsUnit => Kind == CardKind.Unit;
        public bool IsGold => Rarity == Rarity.Gold;
        public override string ToString() => Name;
    }

    /// <summary>Un mazo listo para jugar: líder + lista de cartas (con repeticiones).</summary>
    public sealed class Deck
    {
        public Faction Faction { get; }
        public CardDef Leader { get; }
        public IReadOnlyList<CardDef> Cards { get; }

        public Deck(Faction faction, CardDef leader, IReadOnlyList<CardDef> cards)
        {
            if (leader.Kind != CardKind.Leader) throw new ArgumentException("El líder debe ser una carta de tipo Leader.", nameof(leader));
            foreach (var c in cards)
            {
                if (c.Kind == CardKind.Leader) throw new ArgumentException($"'{c.Name}' es un líder y no puede ir en el mazo.", nameof(cards));
            }
            Faction = faction;
            Leader = leader;
            Cards = cards;
        }
    }

    /// <summary>
    /// Una carta concreta durante la partida. Las copias de una misma carta tienen <see cref="Uid"/> distinto.
    /// Solo guarda los modificadores permanentes; el poder se calcula en <see cref="Rules.Power(GameState, CardInstance)"/> (decisión D3).
    /// </summary>
    public sealed class CardInstance
    {
        public int Uid { get; }
        public CardDef Def { get; }
        /// <summary>Jugador dueño (0 o 1).</summary>
        public int Owner { get; }
        /// <summary>Valor fijado por el efecto Promedio; sustituye al poder base.</summary>
        public int? SetPower { get; internal set; }
        /// <summary>Suma fija (por ejemplo, el −5).</summary>
        public int Delta { get; internal set; }

        public CardInstance(int uid, CardDef def, int owner)
        {
            Uid = uid;
            Def = def;
            Owner = owner;
        }

        internal void ResetModifiers()
        {
            SetPower = null;
            Delta = 0;
        }

        internal CardInstance Clone() => new CardInstance(Uid, Def, Owner) { SetPower = SetPower, Delta = Delta };

        public override string ToString() => $"{Def.Name}#{Uid}";
    }
}
