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
        private readonly List<ShipInput> waiting = new List<ShipInput>();
        private ShipInput last;

        public int Count => waiting.Count;

        public void Add(in ShipInput input) => waiting.Add(input);

        /// <summary>The next input, or the last one again when none waits.</summary>
        public ShipInput Take()
        {
            if (waiting.Count == 0)
                return Repeat();
            last = waiting[0];
            waiting.RemoveAt(0);
            return last;
        }

        /// <summary>The last input again, without its presses, while the others wait one tick longer.</summary>
        public ShipInput Repeat() => last.WithoutPresses();

        public void Clear() => waiting.Clear();

        /// <summary>
        /// Makes the others come this many ticks earlier, without losing a press. With many presses it can be
        /// fewer ticks.
        /// </summary>
        public void Shorten(int ticks)
        {
            for (var place = 0; ticks > 0 && place + 1 < waiting.Count;)
            {
                // One tick cannot do both: the Engines would win or lose against the Dash or the flip.
                if (Moves(waiting[place]) && (Moves(waiting[place + 1]) || waiting[place + 1].ToggleEngines))
                {
                    place++;
                    continue;
                }
                waiting[place] = Together(waiting[place], waiting[place + 1]);
                waiting.RemoveAt(place + 1);
                ticks--;
            }
        }

        private static bool Moves(in ShipInput input) => input.Dash || input.Flip;

        /// <summary>
        /// One input for two ticks in a row, with the presses of both. It steers like the later one, unless only
        /// the first one holds a Dash or a flip, which goes where its own input steers. Pressing a switch twice
        /// leaves it as it was.
        /// </summary>
        public static ShipInput Together(in ShipInput first, in ShipInput second) =>
            Together(first, second, Moves(first) && !Moves(second) ? first : second);

        private static ShipInput Together(in ShipInput first, in ShipInput second, in ShipInput steering) => new ShipInput(
            steering.Move, steering.Yaw, steering.Pitch,
            first.ToggleEngines != second.ToggleEngines,
            first.Dash || second.Dash,
            first.NextModel || second.NextModel,
            first.PreviousModel || second.PreviousModel,
            first.ToggleSpeedLimit != second.ToggleSpeedLimit,
            steering.Keys, steering.Stick, steering.RightTrigger, steering.LeftTrigger,
            new Vector2(steering.HeldTurn.X, steering.HeldTurn.Y),
            second.ChosenModel ?? first.ChosenModel,
            second.Settings ?? first.Settings,
            first.Flip || second.Flip,
            first.DropCargo || second.DropCargo,
            first.ForceField || second.ForceField,
            first.Grapple || second.Grapple);
    }
}
