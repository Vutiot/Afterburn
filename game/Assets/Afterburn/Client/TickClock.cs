using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// Turns the time of frames into ticks. Depending on the frame rate, a frame has no tick, one or several.
    /// </summary>
    public sealed class TickClock
    {
        private readonly float tickSeconds;
        private float unspentSeconds;

        public TickClock(float tickSeconds) => this.tickSeconds = tickSeconds;

        /// <summary>How much of the next tick has already passed, from 0 to 1.</summary>
        public float Blend => Mathf.Clamp01(unspentSeconds / tickSeconds);

        /// <summary>The ticks that fit in a frame. Time left over counts for the next frame.</summary>
        public int Take(float seconds)
        {
            unspentSeconds += seconds;
            var ticks = Mathf.Max(0, Mathf.FloorToInt(unspentSeconds / tickSeconds));
            unspentSeconds -= ticks * tickSeconds;
            return ticks;
        }
    }
}
