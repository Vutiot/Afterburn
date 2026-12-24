using System;
using System.Collections.Generic;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    public sealed class HoverFlightTests
    {
        private const float SpeedTolerance = 0.01f;

        private static readonly Numerics.Vector3 Forward = new Numerics.Vector3(0f, 0f, 1f);

        [Test]
        public void HoveringShipStaysStillWithNoInput()
        {
            using var world = new FlightWorld();
            world.Run(ShipInput.None, 5f, () =>
                Assert.That(world.Ship.Position.magnitude, Is.LessThan(0.01f)));
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(SpeedTolerance));
        }

        [Test]
        public void MovingShipBrakesToAStableHover([ValueSource(nameof(Directions))] Vector3 direction)
        {
            using var world = new FlightWorld();
            world.Run(new ShipInput(direction.ToNumerics(), 1f, 1f), 2f);
            world.Run(ShipInput.None, 5f);
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(SpeedTolerance));
            Assert.That(world.Ship.AngularVelocity.magnitude, Is.LessThan(SpeedTolerance));

            var hoverHeight = world.Ship.Position.y;
            world.Run(ShipInput.None, 5f);
            Assert.That(world.Ship.Position.y, Is.EqualTo(hoverHeight).Within(0.01f));
        }

        [Test]
        public void ShipMovesTheWayItIsSteeredWithoutExceedingMaxSpeed(
            [ValueSource(nameof(Directions))] Vector3 direction, [Values(0f, 135f)] float yaw)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var maxSpeed = FlightWorld.Tuning.Flight.MaxSpeed;
            using var world = new FlightWorld(rotation);

            world.Run(new ShipInput(direction.ToNumerics()), 5f, () =>
                Assert.That(world.Ship.Velocity.magnitude, Is.LessThanOrEqualTo(maxSpeed + SpeedTolerance)));

            Assert.That(Vector3.Angle(world.Ship.Position, rotation * direction), Is.LessThan(1f));
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(maxSpeed * 0.95f));
        }

        // The next four tests hold the response Al asked for after the first flight. If Al tunes
        // flight to answer more slowly on purpose, change these times too.
        [Test]
        public void ShipIsAlmostAtMaxSpeedAtOnce([ValueSource(nameof(Directions))] Vector3 direction)
        {
            using var world = new FlightWorld();
            world.Run(new ShipInput(direction.ToNumerics()), 0.2f);
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(FlightWorld.Tuning.Flight.MaxSpeed * 0.9f));
        }

        [Test]
        public void ShipStopsQuicklyFromMaxSpeed()
        {
            using var world = new FlightWorld();
            world.Run(new ShipInput(Forward), 2f);
            world.Run(ShipInput.None, 0.45f);
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(FlightWorld.Tuning.Flight.MaxSpeed * 0.02f));
        }

        [Test]
        public void ShipChangesDirectionQuicklyAtMaxSpeed([Values(90f, 180f)] float angle)
        {
            var newDirection = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            using var world = new FlightWorld();
            world.Run(new ShipInput(Forward), 2f);
            world.Run(new ShipInput(newDirection.ToNumerics()), 0.4f);
            Assert.That(Vector3.Dot(world.Ship.Velocity, newDirection),
                Is.GreaterThan(FlightWorld.Tuning.Flight.MaxSpeed * 0.9f));
        }

        [Test]
        public void TurningStartsAndStopsSharply([Values(-1f, 1f)] float yaw)
        {
            var fullSpeed = FlightWorld.Tuning.Flight.YawSpeed * Mathf.Deg2Rad;
            using var world = new FlightWorld();
            world.Run(new ShipInput(default, yaw), 0.1f);
            Assert.That(world.Ship.AngularVelocity.y * yaw, Is.GreaterThan(fullSpeed * 0.95f));
            world.Run(ShipInput.None, 0.1f);
            Assert.That(world.Ship.AngularVelocity.magnitude, Is.LessThan(fullSpeed * 0.05f));
        }

        [Test]
        public void MaxSpeedHoldsWhileTurningAndChangingDirection()
        {
            var maxSpeed = FlightWorld.Tuning.Flight.MaxSpeed;
            using var world = new FlightWorld();
            for (var tick = 0; tick < FlightWorld.Ticks(20f); tick++)
            {
                world.Step(Manoeuvre(tick));
                Assert.That(world.Ship.Velocity.magnitude, Is.LessThanOrEqualTo(maxSpeed + SpeedTolerance));
            }
        }

        [Test]
        public void ForwardFollowsTheNose([Values(-45f, 45f)] float noseUp)
        {
            var rotation = Quaternion.Euler(-noseUp, 0f, 0f);
            using var world = new FlightWorld(rotation);
            world.Run(new ShipInput(Forward), 1f);
            Assert.That(Vector3.Angle(world.Ship.Position, rotation * Vector3.forward), Is.LessThan(1f));
        }

        [Test]
        public void UpFollowsTheWorldEvenWhenTheNoseIsTilted([Values(-1f, 1f)] float vertical)
        {
            using var world = new FlightWorld(Quaternion.Euler(-45f, 30f, 0f));
            world.Run(new ShipInput(new Numerics.Vector3(0f, vertical, 0f)), 1f);
            Assert.That(Vector3.Angle(world.Ship.Position, Vector3.up * vertical), Is.LessThan(1f));
        }

        [Test]
        public void CrashingWithATiltedNoseDoesNotTurnTheShipAround([Values(-45f, 0f, 45f)] float noseUp)
        {
            using var world = new FlightWorld(Quaternion.Euler(-noseUp, 0f, 0f), inTestRoom: true);
            // Forward follows the nose, so climb or descend just enough to fly level into the wall.
            var level = -Mathf.Sin(noseUp * Mathf.Deg2Rad);
            var forward = new ShipInput(new Numerics.Vector3(0f, level, 1f));
            var hit = false;
            for (var tick = FlightWorld.Ticks(12f); tick > 0 && !hit; tick--)
            {
                var speed = world.Ship.Velocity.magnitude;
                world.Step(forward);
                hit = world.Ship.Velocity.magnitude < speed - 5f;
            }
            Assert.That(hit, "The Ship never hit anything.");

            world.Run(ShipInput.None, 4f);
            Assert.That((world.Ship.Rotation * Vector3.forward).z, Is.GreaterThan(0f), "It turned around.");
            Assert.That((world.Ship.Rotation * Vector3.up).y, Is.GreaterThan(0f), "It ended upside down.");
            Assert.That(world.Ship.AngularVelocity.magnitude, Is.LessThan(SpeedTolerance));
        }

        [Test]
        public void YawTurnsRightAndLeftAtTheTunedSpeed([Values(-1f, 1f)] float yaw)
        {
            using var world = new FlightWorld();
            world.Run(new ShipInput(default, yaw), 1f);
            var expected = yaw * FlightWorld.Tuning.Flight.YawSpeed * Mathf.Deg2Rad;
            Assert.That(world.Ship.AngularVelocity.y, Is.EqualTo(expected).Within(0.05f));
        }

        [Test]
        public void PitchTurnsAtTheTunedSpeed([Values(-1f, 1f)] float pitch)
        {
            using var world = new FlightWorld();
            world.Run(new ShipInput(default, 0f, pitch), 0.2f);
            var expected = -pitch * FlightWorld.Tuning.Flight.PitchSpeed * Mathf.Deg2Rad;
            Assert.That(world.Ship.AngularVelocity.x, Is.EqualTo(expected).Within(0.1f));
        }

        [Test]
        public void PitchPointsTheNoseUpAndDownAndStopsAtTheLimit([Values(-1f, 1f)] float pitch)
        {
            using var world = new FlightWorld();
            world.Run(new ShipInput(default, 0f, pitch), 0.25f);
            Assert.That((world.Ship.Rotation * Vector3.forward).y * pitch, Is.GreaterThan(0f));

            world.Run(new ShipInput(default, 0f, pitch), 5f);
            Assert.That(NoseAngle(world.Ship) * pitch, Is.EqualTo(FlightWorld.Tuning.Flight.MaxPitch).Within(1f));
        }

        [Test]
        public void TiltedShipLevelsItself([Values(-120f, 60f)] float roll)
        {
            using var world = new FlightWorld(Quaternion.Euler(0f, 0f, roll));
            world.Run(ShipInput.None, 3f);
            Assert.That(Vector3.Angle(world.Ship.Rotation * Vector3.up, Vector3.up), Is.LessThan(1f));
        }

        [Test]
        public void SameStartAndInputsGiveTheSameState()
        {
            Assert.That(FlyInTheRoom(), Is.EqualTo(FlyInTheRoom()));
        }

        [Test]
        public void StepNeedsOneInputPerShip()
        {
            using var world = new FlightWorld();
            Assert.Throws<ArgumentException>(() => world.Simulation.Step(Array.Empty<ShipInput>()));
        }

        [Test]
        public void ShipNeverLeavesTheTestRoom([ValueSource(nameof(Directions))] Vector3 direction)
        {
            using var world = new FlightWorld(inTestRoom: true);
            var inside = new Bounds(world.Ship.Position, Vector3.zero);
            foreach (var wall in world.Room.GetComponentsInChildren<Collider>())
                inside.Encapsulate(wall.bounds);

            world.Run(new ShipInput(direction.ToNumerics()), 10f, () =>
                Assert.That(inside.Contains(world.Ship.Position), "The Ship left the room."));
            // It did reach a wall, and the wall stopped it.
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(FlightWorld.Tuning.Flight.MaxSpeed * 0.9f));
        }

        private static List<string> FlyInTheRoom()
        {
            using var world = new FlightWorld(inTestRoom: true);
            var states = new List<string>();
            for (var tick = 0; tick < FlightWorld.Ticks(20f); tick++)
            {
                world.Step(Manoeuvre(tick));
                var ship = world.Ship;
                // "R" keeps every bit, so this compares exact values and not rounded ones.
                states.Add(string.Join(" ", ship.Position.ToString("R"), ship.Rotation.ToString("R"),
                    ship.Velocity.ToString("R"), ship.AngularVelocity.ToString("R")));
            }
            return states;
        }

        /// <summary>A long flight that turns, climbs, reverses and hits walls, the same every time.</summary>
        internal static ShipInput Manoeuvre(int tick)
        {
            var phase = tick / (float)FlightWorld.Tuning.TicksPerSecond;
            return new ShipInput(
                new Numerics.Vector3(Mathf.Sin(phase * 0.7f), Mathf.Sin(phase * 1.3f), Mathf.Cos(phase * 0.4f)),
                Mathf.Sin(phase * 0.9f), Mathf.Cos(phase * 1.7f));
        }

        private static float NoseAngle(ShipBody ship) =>
            Mathf.Asin((ship.Rotation * Vector3.forward).y) * Mathf.Rad2Deg;

        internal static IEnumerable<Vector3> Directions()
        {
            yield return Vector3.forward;
            yield return Vector3.back;
            yield return Vector3.left;
            yield return Vector3.right;
            yield return Vector3.up;
            yield return Vector3.down;
            yield return new Vector3(1f, 1f, 1f).normalized;
        }

        /// <summary>
        /// To a wall, to the floor and into a corner of the test room. NothingGoesThroughTheRoom is faster than any
        /// other test, and tries all the directions.
        /// </summary>
        internal static IEnumerable<Vector3> FewDirections()
        {
            yield return Vector3.forward;
            yield return Vector3.down;
            yield return new Vector3(1f, 1f, 1f).normalized;
        }
    }
}
