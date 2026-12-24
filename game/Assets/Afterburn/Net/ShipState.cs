using Afterburn.Sim;
using UnityEngine;

namespace Afterburn.Net
{
    /// <summary>
    /// What a player sees of one Ship at one moment. The host reads it from the simulation, and every other PC
    /// gets it in a snapshot, so all of them show a Ship in the same way.
    /// </summary>
    public struct ShipState
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Velocity;

        /// <summary>In radians per second, around the axes of the world.</summary>
        public Vector3 AngularVelocity;
        public bool EnginesOn;

        /// <summary>From 0 to 1.</summary>
        public float Thrust;
        public bool Drifting;

        /// <summary>0 when the Dash is ready.</summary>
        public float DashSecondsLeft;
        public bool Supersonic;
        public bool Flipping;

        /// <summary>Only what its body knows, so without the Dash and what comes from the rules.</summary>
        public static ShipState Of(ShipBody ship) => new ShipState
        {
            Position = ship.Position,
            Rotation = ship.Rotation,
            Velocity = ship.Velocity,
            AngularVelocity = ship.AngularVelocity,
            EnginesOn = ship.EnginesOn,
            Thrust = ship.Thrust,
            Drifting = ship.Drifting,
        };

        public static ShipState Of(MatchSimulation simulation, int player)
        {
            var state = Of(simulation.Ships[player]);
            state.DashSecondsLeft = simulation.DashSecondsLeft(player);
            state.Supersonic = simulation.IsSupersonic(player);
            state.Flipping = simulation.IsFlipping(player);
            return state;
        }

        /// <summary>
        /// Between two moments. What is only on or off stays as it was until the later one.
        /// </summary>
        /// <param name="blend">0 is the earlier one, 1 the later one.</param>
        public static ShipState Between(in ShipState earlier, in ShipState later, float blend)
        {
            if (blend >= 1f)
                return later;
            var state = earlier;
            state.Position = Vector3.Lerp(earlier.Position, later.Position, blend);
            state.Rotation = Quaternion.Slerp(earlier.Rotation, later.Rotation, blend);
            state.Velocity = Vector3.Lerp(earlier.Velocity, later.Velocity, blend);
            state.AngularVelocity = Vector3.Lerp(earlier.AngularVelocity, later.AngularVelocity, blend);
            state.Thrust = Mathf.Lerp(earlier.Thrust, later.Thrust, blend);
            return state;
        }
    }
}
