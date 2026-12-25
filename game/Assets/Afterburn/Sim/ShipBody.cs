using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Sim
{
    /// <summary>
    /// The only access to a Ship's physics. Every push goes through here;
    /// nothing writes velocity or position, except to undo a step through a wall and to begin again at a start.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ShipBody : MonoBehaviour
    {
        // In metres. Rounding must not put a Ship behind the wall that it slides along.
        private const float WallMargin = 0.001f;

        private readonly RaycastHit[] hits = new RaycastHit[8];
        private Rigidbody body;
        private float spinResistance;

        // Since the last step. The speed of the body only has them after the next one, and after any impact in it.
        private Vector3 push;
        private Vector3 acceleration;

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

        /// <summary>Makes physics tell about everything this Ship touches.</summary>
        /// <returns>The body that it names then.</returns>
        internal Component ReportContacts()
        {
            foreach (var shape in GetComponents<Collider>())
                shape.providesContacts = true;
            return Body;
        }

        /// <summary>A destroyed Ship stays where it is, and nothing can touch it.</summary>
        internal void Destroy()
        {
            Body.detectCollisions = false;
            Stop();
        }

        /// <summary>Begins again, without any speed and with the Engines on.</summary>
        internal void Place(Pose start)
        {
            Body.detectCollisions = true;
            Body.position = start.position;
            Body.rotation = start.rotation;
            Stop();
            EnginesOn = true;
        }

        private void Stop()
        {
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
        }

        /// <summary>Whether no part of the arena is between two places.</summary>
        internal bool HasWay(PhysicsScene physics, Vector3 from, Vector3 to) => !FindWall(physics, from, to - from, out _);

        /// <summary>A sudden push, in world space, as the speed it adds in metres per second.</summary>
        internal void Push(Vector3 speed)
        {
            push += speed;
            Body.AddForce(speed, ForceMode.VelocityChange);
        }

        /// <summary>
        /// The velocity with which the next physics step begins: a Dash next to a wall hits it in the same step.
        /// </summary>
        internal Vector3 SpeedOfNextStep(float seconds) => Velocity + push + acceleration * seconds;

        /// <summary>
        /// Call after every physics step. The surfaces of an arena are thin, and a Ship that turns while it is
        /// pressed against one can slip through its edge, slowly, where continuous collision does not look. Only
        /// the part of its step along the wall then counts, or along both walls of a crevice. A step that crosses
        /// nothing stays as it is.
        /// </summary>
        /// <param name="before">The position before the step, which is always inside the arena.</param>
        internal void UndoStepThroughWall(PhysicsScene physics, Vector3 before)
        {
            push = acceleration = Vector3.zero;
            var step = Position - before;
            if (!FindWall(physics, before, step, out var wall))
                return;
            // Without this, a Ship that keeps pushing against the wall would stay where it is.
            var along = Vector3.ProjectOnPlane(step, wall) + wall * WallMargin;
            if (FindWall(physics, before, along, out var second))
            {
                // Between two walls, only the way along both is left.
                along = Vector3.Project(along, Vector3.Cross(wall, second)) + (wall + second) * WallMargin;
                if (FindWall(physics, before, along, out _))
                    along = Vector3.zero;
                StopTowards(second);
            }
            Body.position = before + along;
            StopTowards(wall);
            // In a narrow crevice, each wall only turns the Ship towards the other one.
            if (Vector3.Dot(wall, second) < 0f)
                Body.linearVelocity = Vector3.Project(Velocity, Vector3.Cross(wall, second));
        }

        /// <summary>A push would only count in the next step, after the game has read the speed.</summary>
        private void StopTowards(Vector3 wall) =>
            Body.linearVelocity -= wall * Mathf.Min(0f, Vector3.Dot(Velocity, wall));

        /// <summary>A cloud is on the layer that this leaves out.</summary>
        private bool FindWall(PhysicsScene physics, Vector3 from, Vector3 step, out Vector3 normal)
        {
            var count = physics.Raycast(
                from, step.normalized, hits, step.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                // Only the arena has no body. A Ship finds itself too, when it moves by more than its height.
                if (hits[i].rigidbody != null)
                    continue;
                normal = hits[i].normal;
                return true;
            }
            normal = default;
            return false;
        }

        /// <summary>In world space, in metres per second squared, for the next tick only.</summary>
        internal void Accelerate(Vector3 acceleration)
        {
            this.acceleration += acceleration;
            Body.AddForce(acceleration, ForceMode.Acceleration);
        }

        /// <summary>In world space, in radians per second squared, for the next tick only.</summary>
        internal void AccelerateTurn(Vector3 acceleration) =>
            Body.AddTorque(acceleration, ForceMode.Acceleration);
    }
}
