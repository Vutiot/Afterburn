using System;

namespace Afterburn.Rules
{
    /// <summary>How the players fight over the Cargo, and what wins a match.</summary>
    [Serializable]
    public sealed class RoundTuning
    {
        /// <summary>From the middle of a Ship to the middle of the Cargo, in metres.</summary>
        public float PickUpDistance;

        /// <summary>From the Carrier to Point B, in metres. The players see a ball of this size.</summary>
        public float DeliveryDistance;

        /// <summary>For how long a player who drops the Cargo on purpose cannot take it again.</summary>
        public float DropSeconds;

        /// <summary>The first team with this many wins the match.</summary>
        public int RoundsToWin;

        /// <summary>From a delivery to the next Round.</summary>
        public float PauseSeconds;

        /// <summary>Explains the first value that would break the game, or returns null.</summary>
        public string FindProblem()
        {
            if (!(PickUpDistance > 0f && float.IsFinite(PickUpDistance)))
                return "The Round's PickUpDistance must be above 0.";
            if (!(DeliveryDistance > 0f && float.IsFinite(DeliveryDistance)))
                return "The Round's DeliveryDistance must be above 0.";
            if (!(DropSeconds >= 0f && DropSeconds <= 60f && PauseSeconds >= 0f && PauseSeconds <= 60f))
                return "The Round's DropSeconds and PauseSeconds must be from 0 to 60.";
            if (!(RoundsToWin >= 1 && RoundsToWin <= byte.MaxValue))
                return $"The Round's RoundsToWin must be from 1 to {byte.MaxValue}.";
            return null;
        }
    }
}
