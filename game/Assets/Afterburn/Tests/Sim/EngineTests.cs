using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    public sealed class EngineTests
    {
        private const float SpeedTolerance = 0.01f;

        private static readonly ShipInput Toggle = new ShipInput(default, toggleEngines: true);

        private static FlightTuning Tuning => FlightWorld.Tuning.Flight;
        private static float TickSeconds => 1f / FlightWorld.Tuning.TicksPerSecond;

        [Test]
        public void EnginesStartOnAndEachPressSwitchesThem()
        {
            using var world = new FlightWorld();
            Assert.That(world.Ship.EnginesOn, Is.True);
            world.Step(Toggle);
            Assert.That(world.Ship.EnginesOn, Is.False);
            world.Step(ShipInput.None);
            Assert.That(world.Ship.EnginesOn, Is.False);
            world.Step(Toggle);
            Assert.That(world.Ship.EnginesOn, Is.True);
        }

        [Test]
        public void CutShipKeepsItsMomentumAndFallsAtTheTunedGravity([ValueSource(nameof(Directions))] Vector3 direction)
        {
            using var world = new FlightWorld();
            world.Run(new ShipInput(direction.ToNumerics()), 1f);
            var start = world.Ship.Velocity;

            world.Step(Toggle);
            var fallen = TickSeconds;
            world.Run(ShipInput.None, 2f, () =>
            {
                fallen += TickSeconds;
                var expected = start + Vector3.down * (Tuning.Gravity * fallen);
                Assert.That(Vector3.Distance(world.Ship.Velocity, expected), Is.LessThan(SpeedTolerance));
            });
        }

        [Test]
        public void MaxSpeedDoesNotLimitAFall()
        {
            using var world = new FlightWorld();
            world.Step(Toggle);
            world.Run(ShipInput.None, 2f * Tuning.MaxSpeed / Tuning.Gravity);
            Assert.That(-world.Ship.Velocity.y, Is.GreaterThan(Tuning.MaxSpeed * 1.9f));
        }

        [Test]
        public void FallingShipTurnsButGetsNoThrust([ValueSource(nameof(Directions))] Vector3 direction)
        {
            using var world = new FlightWorld();
            world.Step(Toggle);
            world.Run(new ShipInput(direction.ToNumerics(), 1f, 1f), 1f);

            var expected = Vector3.down * (Tuning.Gravity * (1f + TickSeconds));
            Assert.That(Vector3.Distance(world.Ship.Velocity, expected), Is.LessThan(SpeedTolerance));
            Assert.That(world.Ship.AngularVelocity.y, Is.GreaterThan(Tuning.YawSpeed * Mathf.Deg2Rad * 0.9f));
            Assert.That((world.Ship.Rotation * Vector3.forward).y, Is.GreaterThan(0.5f));
        }

        [Test]
        public void RelitShipHasFullThrustOnTheNextTick()
        {
            var right = new Numerics.Vector3(1f, 0f, 0f);
            using var hovering = new FlightWorld();
            hovering.Step(new ShipInput(right));

            using var falling = Fall(1f);
            falling.Step(new ShipInput(right, toggleEngines: true));
            Assert.That(falling.Ship.Velocity.x, Is.GreaterThan(1f));
            Assert.That(falling.Ship.Velocity.y, Is.LessThan(-Tuning.Gravity * 0.9f), "The fall was cancelled.");
            Assert.That(falling.Ship.Velocity.x, Is.EqualTo(hovering.Ship.Velocity.x).Within(SpeedTolerance));
        }

        [Test]
        public void RelightStopsAFallOnlyAtTheTunedRecovery(
            [Values(0.1f, 1f, 3f)] float secondsOfFall, [Values(-1f, 0f, 1f)] float vertical)
        {
            using var world = Fall(secondsOfFall);
            var fall = -world.Ship.Velocity.y;
            var height = world.Ship.Position.y;
            var relight = new ShipInput(new Numerics.Vector3(0f, vertical, 0f), toggleEngines: true);
            world.Step(relight);

            for (var ticks = 1; fall - Tuning.FallRecovery * TickSeconds * ticks > 0f; ticks++)
            {
                Assert.That(-world.Ship.Velocity.y,
                    Is.GreaterThanOrEqualTo(fall - Tuning.FallRecovery * TickSeconds * ticks - SpeedTolerance));
                world.Step(relight.WithoutPresses());
            }
            // The constant-braking distance, less the last tick, which the loop above leaves out.
            Assert.That(height - world.Ship.Position.y,
                Is.GreaterThan(fall * fall / (2f * Tuning.FallRecovery) - fall * TickSeconds));
            // It must not take longer either, unless the player dives: the timing has to be learnable.
            if (vertical >= 0f)
                Assert.That(-world.Ship.Velocity.y, Is.LessThan(Tuning.FallRecovery * TickSeconds * 2f));
        }

        [Test]
        public void DivingFirstDoesNotStopAFallSooner()
        {
            using var direct = Fall(2f);
            using var diving = Fall(2f);
            direct.Step(Toggle);
            diving.Step(new ShipInput(new Numerics.Vector3(0f, -1f, 0f), toggleEngines: true));
            diving.Run(new ShipInput(new Numerics.Vector3(0f, -1f, 0f)), 0.3f);
            direct.Run(ShipInput.None, 0.3f);
            for (var ticks = FlightWorld.Ticks(3f); ticks > 0; ticks--)
            {
                direct.Step(ShipInput.None);
                diving.Step(ShipInput.None);
                Assert.That(diving.Ship.Velocity.y, Is.LessThanOrEqualTo(direct.Ship.Velocity.y + SpeedTolerance));
            }
        }

        [Test]
        public void SteeringSidewaysStaysSharpWhileAFallIsStopped([Values(0f, 1f)] float vertical)
        {
            var input = new ShipInput(new Numerics.Vector3(1f, vertical, 0f));
            using var hovering = new FlightWorld();
            hovering.Run(input, 0.2f);

            using var falling = Fall(3f);
            falling.Step(Toggle);
            falling.Run(input, 0.2f);
            Assert.That(falling.Ship.Velocity.y, Is.LessThan(-Tuning.MaxSpeed), "The fall was already over.");
            Assert.That(falling.Ship.Velocity.x, Is.GreaterThan(hovering.Ship.Velocity.x * 0.99f));
        }

        [Test]
        public void ThrustNeverExceedsMaxSpeedWhileAFallIsStopped()
        {
            using var world = Fall(3f);
            world.Step(Toggle);
            for (var tick = 0; tick < FlightWorld.Ticks(4f); tick++)
            {
                var fallBefore = Mathf.Max(0f, -world.Ship.Velocity.y);
                world.Step(HoverFlightTests.Manoeuvre(tick * 3));
                var sideways = new Vector2(world.Ship.Velocity.x, world.Ship.Velocity.z).magnitude;
                Assert.That(sideways, Is.LessThanOrEqualTo(Tuning.MaxSpeed + SpeedTolerance));
                Assert.That(-world.Ship.Velocity.y,
                    Is.LessThanOrEqualTo(Mathf.Max(fallBefore, Tuning.MaxSpeed) + SpeedTolerance));
            }
        }

        [Test]
        public void RelitShipEndsInAStableHover()
        {
            using var world = Fall(2f);
            world.Step(Toggle);
            world.Run(ShipInput.None, 7f);
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(SpeedTolerance));
            var height = world.Ship.Position.y;
            world.Run(ShipInput.None, 5f);
            Assert.That(world.Ship.Position.y, Is.EqualTo(height).Within(0.01f));
        }

        [Test]
        public void ShipCanTakeOffAgainAfterLyingOnTheFloor()
        {
            using var world = new FlightWorld(inTestRoom: true);
            world.Step(Toggle);
            world.Run(new ShipInput(new Numerics.Vector3(1f, 0f, 1f), 0.5f, 1f), 10f);
            var floorHeight = world.Ship.Position.y;
            Assert.That(floorHeight, Is.InRange(0f, 5f));

            world.Step(Toggle);
            world.Run(new ShipInput(new Numerics.Vector3(0f, 1f, 0f)), 1f);
            Assert.That(world.Ship.Position.y, Is.GreaterThan(floorHeight + Tuning.MaxSpeed * 0.5f));
        }

        [Test]
        public void ShipClimbsAtOnceAfterTheFloorStoppedAFall()
        {
            using var world = new FlightWorld(inTestRoom: true);
            world.Step(Toggle);
            world.Run(ShipInput.None, 2.9f);
            world.Step(Toggle);
            // Relit too late: the floor stops the fall, and the Engines have nothing left to stop.
            for (var ticks = FlightWorld.Ticks(2f); ticks > 0 && world.Ship.Velocity.y < -1f; ticks--)
                world.Step(ShipInput.None);
            Assert.That(world.Ship.Position.y, Is.LessThan(5f), "It did not reach the floor.");
            world.Run(new ShipInput(new Numerics.Vector3(0f, 1f, 0f)), 0.2f);
            Assert.That(world.Ship.Velocity.y, Is.GreaterThan(Tuning.MaxSpeed * 0.9f));
        }

        [Test]
        public void RoomIsTallEnoughToFallThreeSecondsFromTheStart()
        {
            using var world = new FlightWorld(inTestRoom: true);
            world.Step(Toggle);
            world.Run(ShipInput.None, 3f);
            Assert.That(-world.Ship.Velocity.y, Is.EqualTo(Tuning.Gravity * 3f).Within(Tuning.Gravity * 0.02f));
        }

        // A dive from the ceiling reaches about twice the maximum speed; this goes well beyond it.
        [Test]
        public void FallNeverGoesThroughTheRoom(
            [Values(100f, 250f, 600f)] float speed, [ValueSource(nameof(Falls))] Vector3 direction,
            [Values(0f, 60f)] float noseDown)
        {
            using var world = new FlightWorld(inTestRoom: true);
            // A very fast Ship may sink in for one tick, before physics pushes it out again.
            const float sinking = 1f;
            var walls = world.Room.GetComponentsInChildren<Collider>().Select(wall => Grown(wall.bounds, -sinking)).ToArray();
            var room = InnerSpace(world.Room);
            world.Step(Toggle);
            world.Throw(world.Ship.Position, Quaternion.Euler(noseDown, 30f, 0f), direction.normalized * speed);

            var input = new ShipInput(direction.ToNumerics(), 1f, -0.5f);
            for (var tick = 1; tick <= FlightWorld.Ticks(8f); tick++)
            {
                // Relighting and cutting again on the way, and while touching the floor or a wall.
                var toggles = tick % FlightWorld.Ticks(0.75f) == 0;
                world.Step(toggles ? new ShipInput(direction.ToNumerics(), 1f, -0.5f, toggleEngines: true) : input);
                Assert.That(Grown(room, sinking).Contains(world.Ship.Position),
                    $"It left the room at tick {tick}: {world.Ship.Position}.");
                Assert.That(walls.Any(wall => wall.Contains(world.Ship.Position)), Is.False, "It is inside a wall.");
            }
            Assert.That(room.Contains(world.Ship.Position), "It stayed inside a wall.");
        }

        [Test]
        public void SameCutsAndRelightsGiveTheSameState()
        {
            Assert.That(FallAboutTheRoom(), Is.EqualTo(FallAboutTheRoom()));
        }

        private static string FallAboutTheRoom()
        {
            using var world = new FlightWorld(inTestRoom: true);
            for (var tick = 0; tick < FlightWorld.Ticks(15f); tick++)
            {
                var steering = HoverFlightTests.Manoeuvre(tick);
                world.Step(new ShipInput(steering.Move, steering.Yaw, steering.Pitch, tick % FlightWorld.Ticks(0.7f) == 0));
            }
            // "R" keeps every bit, so this compares exact values and not rounded ones.
            return string.Join(" ", world.Ship.Position.ToString("R"), world.Ship.Rotation.ToString("R"),
                world.Ship.Velocity.ToString("R"), world.Ship.AngularVelocity.ToString("R"));
        }

        /// <summary>A Ship that has been falling for a while, with its Engines still off.</summary>
        private static FlightWorld Fall(float seconds)
        {
            var world = new FlightWorld();
            world.Step(Toggle);
            world.Run(ShipInput.None, seconds);
            Assert.That(-world.Ship.Velocity.y, Is.GreaterThan(Tuning.Gravity * seconds * 0.99f), "It is not falling.");
            return world;
        }

        /// <summary>From the visible side of one wall to the visible side of the opposite one.</summary>
        internal static Bounds InnerSpace(GameObject room)
        {
            var surfaces = room.GetComponentsInChildren<MeshFilter>().Where(mesh => mesh.name == "Surface")
                .Select(mesh => mesh.GetComponent<Renderer>().bounds).ToArray();
            var space = surfaces[0];
            foreach (var surface in surfaces)
                space.Encapsulate(surface);
            return space;
        }

        private static Bounds Grown(Bounds bounds, float margin)
        {
            bounds.Expand(2f * margin);
            return bounds;
        }

        private static IEnumerable<Vector3> Directions() => HoverFlightTests.Directions();

        private static IEnumerable<Vector3> Falls()
        {
            yield return Vector3.down;
            yield return new Vector3(0f, -1f, 1f);
            yield return new Vector3(1f, -0.3f, 0f);
            yield return new Vector3(1f, -1f, 1f);
        }
    }
}
