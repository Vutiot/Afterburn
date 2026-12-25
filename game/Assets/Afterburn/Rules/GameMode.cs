using System;
using System.Collections.Generic;
using System.Linq;

namespace Afterburn.Rules
{
    /// <summary>
    /// How many teams play, and how many players are on each. The host picks one before the match. Players are dealt
    /// to the teams in turn, so the host is always in team 0 and the first guest in team 1.
    /// </summary>
    public sealed class GameMode
    {
        /// <summary>Two teams of one. This is the mode of a session that never chose another.</summary>
        public static readonly GameMode Duel = new GameMode("1v1", 2, 2);

        public static readonly IReadOnlyList<GameMode> All = new[]
        {
            Duel,
            new GameMode("1v1v1", 3, 3),
            new GameMode("1v1v1v1", 4, 4),
            new GameMode("2v2", 2, 4),
            new GameMode("2v2v2", 3, 6),
        };

        /// <param name="players">At least one for every team.</param>
        public GameMode(string name, int teams, int players)
        {
            if (teams < 2 || players < teams)
                throw new ArgumentException("A mode needs at least two teams, and a player in each.");
            (Name, Teams, Players) = (name, teams, players);
        }

        /// <summary>A mode of two teams for this many players, for a session that only knows how many to wait for.</summary>
        public static GameMode OfPlayers(int players) => players == Duel.Players ? Duel : new GameMode($"{players} players", 2, players);

        public string Name { get; }

        public int Teams { get; }

        public int Players { get; }

        /// <summary>The team of each player, from 0.</summary>
        public int[] TeamOfEach() => Enumerable.Range(0, Players).Select(player => player % Teams).ToArray();

        /// <summary>The mode after this one, and the first one after the last.</summary>
        public static GameMode Next(GameMode mode)
        {
            var place = All.ToList().FindIndex(other => other.Name == mode?.Name);
            return All[(place + 1) % All.Count];
        }
    }
}
