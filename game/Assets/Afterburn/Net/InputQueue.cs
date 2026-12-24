using System.Collections.Generic;
using System.Numerics;
using Afterburn.Rules;

namespace Afterburn.Net
{
    /// <summary>
    /// The inputs of one player that wait for their tick. Whatever the network does, every press comes out exactly
    /// once: waiting longer repeats the steering without the presses, and waiting less puts two inputs together.
    /// </summary>
    public sealed class InputQueue
    {
        private readonly Queue<ShipInput> waiting = new Queue<ShipInput>();
        private ShipInput last;

        public int Count => waiting.Count;

        public void Add(in ShipInput input) => waiting.Enqueue(input);

        /// <summary>The next input, or the last one again when none waits.</summary>
        public ShipInput Take()
        {
            if (waiting.Count == 0)
                return Repeat();
            last = waiting.Dequeue();
            return last;
        }

        /// <summary>The last input again, without its presses, while the others wait one tick longer.</summary>
        public ShipInput Repeat() => last.WithoutPresses();

        public void Clear() => waiting.Clear();

        /// <summary>Makes all the others come this many ticks earlier, without losing a press.</summary>
        public void Shorten(int ticks)
        {
            for (; ticks > 0 && waiting.Count >= 2; ticks--)
            {
                var together = Together(waiting.Dequeue(), waiting.Dequeue());
                // A queue has no way in at its front, so the others go around once.
                var others = waiting.Count;
                waiting.Enqueue(together);
                for (; others > 0; others--)
                    waiting.Enqueue(waiting.Dequeue());
            }
        }

        /// <summary>
        /// One input for two ticks in a row: it steers like the later one, with the presses of both. Pressing a
        /// switch twice leaves it as it was.
        /// </summary>
        public static ShipInput Together(in ShipInput first, in ShipInput second) => new ShipInput(
            second.Move, second.Yaw, second.Pitch,
            first.ToggleEngines != second.ToggleEngines,
            first.Dash || second.Dash,
            first.NextModel || second.NextModel,
            first.PreviousModel || second.PreviousModel,
            first.ToggleSpeedLimit != second.ToggleSpeedLimit,
            second.Keys, second.Stick, second.RightTrigger, second.LeftTrigger,
            new Vector2(second.HeldTurn.X, second.HeldTurn.Y),
            second.ChosenModel ?? first.ChosenModel,
            second.Settings ?? first.Settings,
            first.Flip || second.Flip);
    }
}
