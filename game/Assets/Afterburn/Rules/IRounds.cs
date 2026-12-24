using System.Collections.Generic;
using System.Numerics;

namespace Afterburn.Rules
{
    public enum RoundPhase
    {
        /// <summary>The Cargo is hidden, carried or dropped.</summary>
        Hunt,

        /// <summary>Somebody has delivered it, and the next Round comes soon.</summary>
        Delivered,

        /// <summary>A team has won enough Rounds. Nothing comes after it.</summary>
        MatchOver,
    }

    /// <summary>The Cargo, the score and the Hulls of a match, to read. Only MatchSimulation.Step changes them.</summary>
    public interface IRounds
    {
        RoundPhase Phase { get; }

        /// <summary>Whether somebody has picked up the Cargo in this Round. Until then nothing may show where it is.</summary>
        bool Found { get; }

        /// <summary>The player who holds the Cargo, or null.</summary>
        int? Carrier { get; }

        Vector3 Cargo { get; }

        /// <summary>Where the Cargo of this Round must go.</summary>
        Vector3 PointB { get; }

        /// <summary>The Rounds that each team has won.</summary>
        IReadOnlyList<int> Score { get; }

        /// <summary>The team that delivered last, or null before the first time.</summary>
        int? LastWinner { get; }

        /// <summary>Until the next Round. 0 unless the Cargo is delivered.</summary>
        int PauseTicksLeft { get; }

        /// <summary>From 1 for a full one down to 0.</summary>
        float Hull(int player);

        bool IsDestroyed(int player);

        /// <summary>Until a destroyed player returns.</summary>
        int ReturnTicksLeft(int player);

        /// <summary>
        /// How often this player has come back to their start. When it changes, the Ship is suddenly somewhere else.
        /// </summary>
        int Returns(int player);
    }
}
