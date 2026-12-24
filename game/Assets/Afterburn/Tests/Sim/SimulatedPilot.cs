using System.Collections.Generic;
using Afterburn.Rules;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    /// <summary>
    /// Flies a Ship the way a player does: with sticks, triggers and buttons only, and from a picture that is
    /// already a moment old. It knows nothing that a player cannot see: where the Ship is, where its nose points,
    /// how fast it turns, and the marker that shows where it goes.
    /// </summary>
    internal sealed class SimulatedPilot
    {
        /// <summary>From something on the screen to the thumb that answers it.</summary>
        public const float ReactionSeconds = 0.2f;

        /// <summary>From the middle to the edge of a stick.</summary>
        private const float ThumbSeconds = 0.1f;

        /// <summary>What a player learns about a flight model by flying it.</summary>
        public struct Habits
        {
            /// <summary>How far the stick goes for each radian that the nose is off.</summary>
            public float Eagerness;

            /// <summary>How far it goes back for each radian per second that the Ship already turns.</summary>
            public float Restraint;

            /// <summary>How much the nose leads against a drift, per second.</summary>
            public float Lead;

            /// <summary>What full thrust gives, per second squared.</summary>
            public float Thrust;

            /// <summary>How far to pull the trigger for the same push as at first: 1, or less with more thrust.</summary>
            public float Trigger;

            /// <summary>Whether the left stick rolls the Ship. In the other models it steers.</summary>
            public bool Rolls;

            /// <summary>How far to pull the trigger for the lightest brake.</summary>
            public float BrakeFrom;
        }

        private readonly struct Picture
        {
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;
            public readonly Vector3 Velocity;
            public readonly Vector3 Turning;

            public Picture(ShipBody ship) =>
                (Position, Rotation, Velocity, Turning) = (ship.Position, ship.Rotation, ship.Velocity, ship.AngularVelocity);
        }

        private readonly FlightWorld world;
        private readonly Habits habits;
        private readonly Queue<Picture> onTheWay = new Queue<Picture>();
        private Vector2 turnStick;
        private Vector2 leftStick;

        public SimulatedPilot(FlightWorld world, Habits habits)
        {
            this.world = world;
            this.habits = habits;
            Look();
        }

        /// <summary>The Ship as the player sees it now, a moment ago.</summary>
        private Picture Seen => onTheWay.Peek();
        public Vector3 Position => Seen.Position;
        public Vector3 Velocity => Seen.Velocity;
        public Vector3 Nose => Seen.Rotation * Vector3.forward;

        /// <summary>One tick towards this movement.</summary>
        /// <param name="way">The direction, with a length of 1.</param>
        /// <param name="fullBrake">
        /// How much too fast is worth the whole brake. With little the Ship nearly stands still before the player sees
        /// that it is slow enough.
        /// </param>
        public void Fly(Vector3 way, float speed, float fullBrake = 10f)
        {
            var error = way * speed - Velocity;
            // The nose points a little against a drift.
            var push = way * habits.Thrust + Vector3.ProjectOnPlane(error, way) * habits.Lead;
            var thrust = (Vector3.Dot(error, Nose) / 10f + (speed > 0f ? 0.3f : 0f)) * habits.Trigger;
            var brake = (Velocity.magnitude - speed) / fullBrake;
            Step(Aim(push.normalized), new Vector2(Roll(), 0f), brake > 0.1f ? 0f : thrust, brake);
        }

        /// <summary>One tick with the nose towards this direction, and no other wish.</summary>
        public void Point(Vector3 direction, float thrust, bool dash = false) =>
            Step(Aim(direction.normalized), new Vector2(Roll(), 0f), thrust, 0f, dash);

        /// <summary>One tick with these sticks. The thumbs take a moment to get there.</summary>
        public void Step(
            Vector2 turn, Vector2 left, float thrust, float brake, bool dash = false, bool flip = false)
        {
            var most = 1f / (ThumbSeconds * FlightWorld.Tuning.TicksPerSecond);
            turnStick = Vector2.MoveTowards(turnStick, Vector2.ClampMagnitude(turn, 1f), most);
            leftStick = Vector2.MoveTowards(leftStick, Vector2.ClampMagnitude(left, 1f), most);
            world.Step(new ShipInput(
                default, turnStick.x, turnStick.y, dash: dash, flip: flip,
                stick: new Numerics.Vector2(leftStick.x, leftStick.y),
                rightTrigger: Mathf.Clamp01(thrust),
                leftTrigger: brake > 0.1f ? Mathf.Lerp(habits.BrakeFrom, 1f, Mathf.Clamp01(brake)) : 0f));
            Look();
        }

        /// <summary>The right stick, to turn the nose the shortest way.</summary>
        private Vector2 Aim(Vector3 direction)
        {
            var away = Quaternion.Inverse(Seen.Rotation) * direction;
            var axis = Vector3.Cross(Vector3.forward, away);
            axis = axis.magnitude > 1e-3f ? axis.normalized : Vector3.up;
            var angle = Vector3.Angle(Vector3.forward, away) * Mathf.Deg2Rad;
            var turning = Quaternion.Inverse(Seen.Rotation) * Seen.Turning;
            return new Vector2(
                axis.y * angle * habits.Eagerness - turning.y * habits.Restraint,
                -axis.x * angle * habits.Eagerness + turning.x * habits.Restraint);
        }

        /// <summary>The left stick, to level the wings. There is nothing to see of it with the nose straight up.</summary>
        private float Roll()
        {
            var (right, up) = (Seen.Rotation * Vector3.right, Seen.Rotation * Vector3.up);
            if (!habits.Rolls || Mathf.Abs(Nose.y) > 0.9f)
                return 0f;
            var turning = Vector3.Dot(Seen.Turning, Nose);
            // Rolling is quicker than turning the nose, so the thumb is more careful.
            return (Mathf.Atan2(right.y, up.y) * habits.Eagerness + turning * habits.Restraint) / 2f;
        }

        private void Look()
        {
            onTheWay.Enqueue(new Picture(world.Ship));
            while (onTheWay.Count > FlightWorld.Ticks(ReactionSeconds) + 1)
                onTheWay.Dequeue();
        }
    }
}
