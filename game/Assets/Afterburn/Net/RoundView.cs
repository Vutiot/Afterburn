using System;
using System.Linq;
using Afterburn.Rules;
using Afterburn.Sim;
using UnityEngine;

namespace Afterburn.Net
{
    /// <summary>
    /// What a player sees of the Cargo and the score at one moment. Like ShipState, it is the same on every PC.
    /// </summary>
    public sealed class RoundView
    {
        public RoundPhase Phase;

        /// <summary>
        /// Before somebody has picked up the Cargo, a display must not tell where it is, nor where it must go: that
        /// is always far from it.
        /// </summary>
        public bool Found;

        /// <summary>The player who holds the Cargo, or null.</summary>
        public int? Carrier;
        public Vector3 Cargo;
        public Vector3 PointB;

        /// <summary>The Rounds that each team has won.</summary>
        public int[] Score = Array.Empty<int>();

        /// <summary>The team that delivered last, or null.</summary>
        public int? LastWinner;

        /// <summary>Until the next Round.</summary>
        public float PauseSecondsLeft;

        /// <summary>Null for a free flight.</summary>
        public static RoundView Of(MatchSimulation simulation) => simulation.Rounds is IRounds rounds ? new RoundView
        {
            Phase = rounds.Phase,
            Found = rounds.Found,
            Carrier = rounds.Carrier,
            Cargo = rounds.Cargo.ToUnity(),
            PointB = rounds.PointB.ToUnity(),
            Score = rounds.Score.ToArray(),
            LastWinner = rounds.LastWinner,
            PauseSecondsLeft = rounds.PauseTicksLeft * simulation.TickSeconds,
        } : null;
    }
}
