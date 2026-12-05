using System.Collections.Generic;
using System.Linq;

namespace Gwent.Engine
{
    public enum Phase { Mulligan, Playing, GameOver }

    /// <summary>Una fila de un jugador: sus unidades (y señuelos) en orden de llegada, más el Buff si lo hay.</summary>
    public sealed class Row
    {
        public RowType Type { get; }
        public List<CardInstance> Cards { get; } = new List<CardInstance>();
        public CardInstance? Buff { get; internal set; }

        public Row(RowType type) => Type = type;

        internal Row Clone()
        {
            var r = new Row(Type) { Buff = Buff?.Clone() };
            foreach (var c in Cards) r.Cards.Add(c.Clone());
            return r;
        }
    }

    public sealed class PlayerState
    {
        public int Index { get; }
        public Faction Faction { get; }
        public CardDef Leader { get; }
        /// <summary>El índice 0 es la carta de arriba del mazo.</summary>
        public List<CardInstance> Deck { get; } = new List<CardInstance>();
        public List<CardInstance> Hand { get; } = new List<CardInstance>();
        public List<CardInstance> Graveyard { get; } = new List<CardInstance>();
        public Row[] Rows { get; } = { new Row(RowType.Melee), new Row(RowType.Range), new Row(RowType.Siege) };
        public bool Passed { get; internal set; }
        public int RoundsWon { get; internal set; }
        /// <summary>Ya hizo su mulligan.</summary>
        public bool MulliganDone { get; internal set; }

        public PlayerState(int index, Faction faction, CardDef leader)
        {
            Index = index;
            Faction = faction;
            Leader = leader;
        }

        public Row Row(RowType type) => Rows[(int)type];

        /// <summary>Todas las cartas en el tablero de este jugador, en orden Melee → Range → Siege.</summary>
        public IEnumerable<CardInstance> BoardCards => Rows.SelectMany(r => r.Cards);

        internal PlayerState Clone()
        {
            var p = new PlayerState(Index, Faction, Leader) { Passed = Passed, RoundsWon = RoundsWon, MulliganDone = MulliganDone };
            p.Deck.AddRange(Deck.Select(c => c.Clone()));
            p.Hand.AddRange(Hand.Select(c => c.Clone()));
            p.Graveyard.AddRange(Graveyard.Select(c => c.Clone()));
            for (int i = 0; i < 3; i++) p.Rows[i] = Rows[i].Clone();
            return p;
        }
    }

    /// <summary>Resultado de una ronda terminada.</summary>
    public sealed record RoundResult(int Round, int Score0, int Score1, bool Player0Won, bool Player1Won);

    /// <summary>
    /// Todo el estado de una partida. No contiene lógica de reglas (está en <see cref="Rules"/>),
    /// así se puede clonar barato para buscar jugadas (MCTS).
    /// </summary>
    public sealed class GameState
    {
        public PlayerState[] Players { get; }
        /// <summary>Jugador al que le toca decidir (0 o 1).</summary>
        public int Current { get; internal set; }
        /// <summary>Quién empezó la ronda actual.</summary>
        public int RoundStarter { get; internal set; }
        public int Round { get; internal set; } = 1;
        public Phase Phase { get; internal set; } = Phase.Mulligan;
        /// <summary>Cartas de clima en juego (compartidas por los dos jugadores).</summary>
        public List<CardInstance> Weather { get; } = new List<CardInstance>();
        public List<RoundResult> History { get; } = new List<RoundResult>();
        /// <summary>Ganador al terminar la partida: 0, 1, o null si fue empate (o aún no terminó).</summary>
        public int? Winner { get; internal set; }
        public Rng Rng;
        internal int NextUid;

        public GameState(PlayerState p0, PlayerState p1, Rng rng)
        {
            Players = new[] { p0, p1 };
            Rng = rng;
        }

        public bool IsOver => Phase == Phase.GameOver;
        public PlayerState CurrentPlayer => Players[Current];
        public PlayerState Opponent(int player) => Players[1 - player];

        public bool IsWeatherActive(RowType row) => Weather.Any(w => w.Def.Row == row);

        /// <summary>Busca una carta por Uid en cualquier zona.</summary>
        public CardInstance? Find(int uid)
        {
            foreach (var p in Players)
            {
                foreach (var c in p.Hand) if (c.Uid == uid) return c;
                foreach (var c in p.BoardCards) if (c.Uid == uid) return c;
                foreach (var r in p.Rows) if (r.Buff?.Uid == uid) return r.Buff;
                foreach (var c in p.Deck) if (c.Uid == uid) return c;
                foreach (var c in p.Graveyard) if (c.Uid == uid) return c;
            }
            foreach (var c in Weather) if (c.Uid == uid) return c;
            return null;
        }

        /// <summary>Copia profunda, incluido el generador aleatorio.</summary>
        public GameState Clone()
        {
            var s = new GameState(Players[0].Clone(), Players[1].Clone(), Rng)
            {
                Current = Current,
                RoundStarter = RoundStarter,
                Round = Round,
                Phase = Phase,
                Winner = Winner,
                NextUid = NextUid,
            };
            s.Weather.AddRange(Weather.Select(c => c.Clone()));
            s.History.AddRange(History);
            return s;
        }
    }
}
