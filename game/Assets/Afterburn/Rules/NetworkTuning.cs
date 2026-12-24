using System;

namespace Afterburn.Rules
{
    /// <summary>
    /// How two PCs play together. A player who joins flies with the values of the host, like for everything else.
    /// </summary>
    [Serializable]
    public sealed class NetworkTuning
    {
        /// <summary>The UDP port of the host. The firewall of its PC must let it through.</summary>
        public int Port;

        /// <summary>With the host. The match starts when they are all there.</summary>
        public int Players;

        /// <summary>
        /// How far behind the newest snapshot a joining player sees the game, in seconds. Too short, movement
        /// stutters as soon as a snapshot is late.
        /// </summary>
        public float SnapshotDelay;

        /// <summary>
        /// Inputs of a remote player that the host keeps waiting, in ticks, so that a late message is not noticed.
        /// </summary>
        public int SpareInputs;

        /// <summary>
        /// The host's own inputs wait as long as those of the slowest remote player, but never longer than this, in
        /// seconds. 0 gives the host its advantage back.
        /// </summary>
        public float MostHostDelay;

        /// <summary>Without any sign from the other PC for this long, the match is over.</summary>
        public float GiveUpSeconds;

        /// <summary>Metres between players who start at the same place.</summary>
        public float StartSpacing;

        /// <summary>
        /// Shows where the other players are, through walls. Provisional: without the Cargo there is no other way
        /// to find each other in a large arena.
        /// </summary>
        public bool ShowsPlayers;

        /// <summary>Explains the first value that would break the match, or returns null.</summary>
        public string FindProblem()
        {
            if (!(Port > 0 && Port <= ushort.MaxValue))
                return $"The Network's Port must be from 1 to {ushort.MaxValue}.";
            if (!(Players >= 2 && Players <= byte.MaxValue))
                return $"The Network's Players must be from 2 to {byte.MaxValue}.";
            if (!(SnapshotDelay >= 0f && SnapshotDelay <= 1f && MostHostDelay >= 0f && MostHostDelay <= 1f))
                return "The Network's SnapshotDelay and MostHostDelay must be from 0 to 1.";
            if (SpareInputs < 0)
                return "The Network's SpareInputs must be at least 0.";
            if (!(GiveUpSeconds >= 1f && GiveUpSeconds <= 60f))
                return "The Network's GiveUpSeconds must be from 1 to 60.";
            if (!(StartSpacing > 0f && float.IsFinite(StartSpacing)))
                return "The Network's StartSpacing must be above 0.";
            return null;
        }
    }
}
