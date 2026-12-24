using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Sim
{
    /// <summary>
    /// The only access to a Ship's physics. Every push goes through here;
    /// nothing writes velocity or position.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ShipBody : MonoBehaviour
    {
        private Rigidbody body;
        private float spinResistance;

        private Rigidbody Body => body != null ? body : body = GetComponent<Rigidbody>();

        public Vector3 Position => Body.position;
        public Quaternion Rotation => Body.rotation;
        public Vector3 Velocity => Body.linearVelocity;
        public Vector3 AngularVelocity => Body.angularVelocity;

        /// <summary>With its Engines off, a Ship keeps its momentum and falls.</summary>
        public bool EnginesOn { get; private set; } = true;

        /// <summary>How hard the Engines push, from 0 to 1, to show it.</summary>
        public float Thrust => EnginesOn ? Memory.Thrust : 0f;

        /// <summary>Whether the active flight model lets the Ship drift now, to show it.</summary>
        public bool Drifting => EnginesOn && Memory.Drifting;

        /// <summary>What the active flight model remembers about this Ship.</summary>
        internal FlightMemory Memory { get; set; }

        /// <summary>
        /// Collisions spin the Ship less, while steering is unchanged because it is applied as an acceleration.
        /// </summary>
        internal void ResistSpin(float resistance)
        {
            if (resistance == spinResistance)
                return;
            spinResistance = resistance;
            // Restores the shape's own value first, so calling this twice does not add up.
            Body.ResetInertiaTensor();
            Body.inertiaTensor *= resistance;
        }

        internal void SwitchEngines(bool on) => EnginesOn = on;

        /// <summary>A sudden push, in world space, as the speed it adds in metres per second.</summary>
        internal void Push(Vector3 speed) => Body.AddForce(speed, ForceMode.VelocityChange);

        /// <summary>In world space, in metres per second squared, for the next tick only.</summary>
        internal void Accelerate(Vector3 acceleration) =>
            Body.AddForce(acceleration, ForceMode.Acceleration);

        /// <summary>In world space, in radians per second squared, for the next tick only.</summary>
        internal void AccelerateTurn(Vector3 acceleration) =>
            Body.AddTorque(acceleration, ForceMode.Acceleration);
    }
}
