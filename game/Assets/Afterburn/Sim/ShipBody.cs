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

        private Rigidbody Body => body != null ? body : body = GetComponent<Rigidbody>();

        public Vector3 Position => Body.position;
        public Quaternion Rotation => Body.rotation;
        public Vector3 Velocity => Body.linearVelocity;
        public Vector3 AngularVelocity => Body.angularVelocity;

        /// <summary>With its Engines off, a Ship keeps its momentum and falls.</summary>
        public bool EnginesOn { get; private set; } = true;

        /// <summary>The downward speed that relit Engines still have to stop, in metres per second.</summary>
        internal float FallSpeed { get; set; }

        /// <summary>
        /// Collisions spin the Ship less, while steering is unchanged because it is applied as an acceleration.
        /// </summary>
        internal void ResistSpin(float resistance)
        {
            // Restores the shape's own value first, so calling this twice does not add up.
            Body.ResetInertiaTensor();
            Body.inertiaTensor *= resistance;
        }

        internal void SwitchEngines(bool on)
        {
            if (on && !EnginesOn)
                FallSpeed = Mathf.Max(0f, -Velocity.y);
            EnginesOn = on;
        }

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
