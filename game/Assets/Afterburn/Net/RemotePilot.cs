using System;
using Afterburn.Rules;

namespace Afterburn.Net
{
    /// <summary>
    /// A player on another PC, as the host knows them. It turns messages that come late, twice or never into one
    /// input for each tick.
    /// </summary>
    public sealed class RemotePilot
    {
        // How much of a new measure of the delay counts. It is about the last second.
        private const float DelayBlend = 0.01f;

        private readonly InputQueue inputs = new InputQueue();
        private readonly int spareInputs;
        private readonly int ticksPerSecond;
        private int fewestWaiting = int.MaxValue;
        private int ticksWatched;
        private long shownTick;
        private float delay;

        public RemotePilot(int spareInputs, int ticksPerSecond)
        {
            this.spareInputs = spareInputs;
            this.ticksPerSecond = ticksPerSecond;
        }

        /// <summary>The number of the newest input that arrived. The other PC stops repeating it. 0 before the first.</summary>
        public long Newest { get; private set; }

        /// <summary>
        /// In ticks: how old the picture is that the player sees when what they do about it happens in the game.
        /// </summary>
        public float Delay => delay;

        public void Receive(InputMessage message)
        {
            // Unreliable messages may overtake each other, and an old one says nothing new.
            shownTick = Math.Max(shownTick, message.ShownTick);
            foreach (var (number, input) in message.Older)
                Add(number, input);
            for (var i = 0; i < message.Inputs.Count; i++)
                Add(message.First + i, message.Inputs[i]);
            // Nobody can make the host remember more than one second, not even with a press in every tick.
            inputs.Shorten(inputs.Count - ticksPerSecond);
            while (inputs.Count > ticksPerSecond)
                inputs.Take();
        }

        private void Add(long number, in ShipInput input)
        {
            if (number <= Newest)
                return;
            inputs.Add(input);
            Newest = number;
        }

        /// <summary>Forgets what the player did while the game did not run yet.</summary>
        public void Begin() => inputs.Clear();

        /// <summary>Call once for every tick.</summary>
        /// <param name="tick">Of the simulation, before this step.</param>
        public ShipInput Take(long tick)
        {
            DropDelay();
            if (inputs.Count > 0)
            {
                // The newest input was made for the newest picture, and it still waits for all the others.
                var measured = Math.Clamp(tick + inputs.Count - 1 - shownTick, 0L, ticksPerSecond);
                delay = delay == 0f ? measured : delay + (measured - delay) * DelayBlend;
            }
            return inputs.Take();
        }

        /// <summary>
        /// After a pause of the network, inputs arrive all at once and would then wait in every tick. When some were
        /// never needed for half a second, the queue gets shorter by those.
        /// </summary>
        private void DropDelay()
        {
            fewestWaiting = Math.Min(fewestWaiting, inputs.Count);
            if (++ticksWatched < ticksPerSecond / 2)
                return;
            // The one for this tick is not a spare one.
            inputs.Shorten(fewestWaiting - 1 - spareInputs);
            fewestWaiting = int.MaxValue;
            ticksWatched = 0;
        }
    }
}
