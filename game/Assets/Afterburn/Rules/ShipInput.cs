using System;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// What one player asks of their Ship for one tick. Controllers, tests, the network and
    /// future bots all produce this, and nothing else steers a Ship.
    /// </summary>
    public readonly struct ShipInput : IEquatable<ShipInput>
    {
        public static readonly ShipInput None = default;

        /// <summary>X is right, Y is world up, Z is forward. Its length is at most 1.</summary>
        public readonly Vector3 Move;

        /// <summary>From -1 (left) to 1 (right).</summary>
        public readonly float Yaw;

        /// <summary>From -1 (nose down) to 1 (nose up).</summary>
        public readonly float Pitch;

        /// <summary>Cuts the Engines, or relights them. True only in the tick of the press, not while held.</summary>
        public readonly bool ToggleEngines;

        /// <summary>Like ToggleEngines, true only in the tick of the press.</summary>
        public readonly bool Dash;

        public ShipInput(
            Vector3 move, float yaw = 0f, float pitch = 0f, bool toggleEngines = false, bool dash = false)
        {
            var safe = new Vector3(Finite(move.X), Finite(move.Y), Finite(move.Z));
            // Limiting each axis first keeps the length computable for any finite value.
            safe = Vector3.Clamp(safe, -Vector3.One, Vector3.One);
            Move = safe.LengthSquared() > 1f ? Vector3.Normalize(safe) : safe;
            Yaw = Math.Clamp(Finite(yaw), -1f, 1f);
            Pitch = Math.Clamp(Finite(pitch), -1f, 1f);
            ToggleEngines = toggleEngines;
            Dash = dash;
        }

        /// <summary>The same steering with no button pressed, to repeat an input without repeating a press.</summary>
        public ShipInput WithoutPresses() => new ShipInput(Move, Yaw, Pitch);

        public bool Equals(ShipInput other) =>
            Move == other.Move && Yaw == other.Yaw && Pitch == other.Pitch
            && ToggleEngines == other.ToggleEngines && Dash == other.Dash;

        public override bool Equals(object obj) => obj is ShipInput other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Move, Yaw, Pitch, ToggleEngines, Dash);

        private static float Finite(float value) => float.IsFinite(value) ? value : 0f;
    }
}
