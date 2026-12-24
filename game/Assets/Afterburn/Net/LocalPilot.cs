using Afterburn.Rules;

namespace Afterburn.Net
{
    /// <summary>
    /// The player on the host's PC. Their inputs wait as long as those of a remote player, so that hosting is no
    /// advantage.
    /// </summary>
    public sealed class LocalPilot
    {
        private readonly InputQueue inputs = new InputQueue();

        /// <summary>In ticks.</summary>
        public int Delay { get; private set; }

        /// <summary>Call once for every tick.</summary>
        /// <param name="wantedDelay">In ticks. A change of less than one tick does nothing, or it would flicker.</param>
        public ShipInput Take(in ShipInput input, float wantedDelay)
        {
            // One tick at a time, so that nobody notices.
            if (wantedDelay >= Delay + 1f)
                Delay++;
            else if (wantedDelay <= Delay - 1f)
                Delay--;
            inputs.Add(input);
            if (inputs.Count <= Delay)
                return inputs.Repeat();
            inputs.Shorten(inputs.Count - 1 - Delay);
            return inputs.Take();
        }
    }
}
