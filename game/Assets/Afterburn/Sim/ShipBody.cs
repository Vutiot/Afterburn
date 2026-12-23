using UnityEngine;

namespace Afterburn.Sim
{
    /// <summary>
    /// The only access to a Ship's physics. Every push goes through here, as an acceleration;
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

        /// <summary>
        /// Collisions spin the Ship less, while steering is unchanged because it is applied as an acceleration.
        /// </summary>
        internal void ResistSpin(float resistance)
        {
            // Restores the shape's own value first, so calling this twice does not add up.
            Body.ResetInertiaTensor();
            Body.inertiaTensor *= resistance;
        }

        /// <summary>In world space, in metres per second squared, for the next tick only.</summary>
        internal void Accelerate(Vector3 acceleration) =>
            Body.AddForce(acceleration, ForceMode.Acceleration);

        /// <summary>In world space, in radians per second squared, for the next tick only.</summary>
        internal void AccelerateTurn(Vector3 acceleration) =>
            Body.AddTorque(acceleration, ForceMode.Acceleration);
    }
}
