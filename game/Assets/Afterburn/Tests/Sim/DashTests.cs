using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    public sealed class DashTests
    {
        private const float SpeedTolerance = 0.01f;

        private static FlightTuning Flight => FlightWorld.Tuning.Flight;
        private static DashTuning Tuning => FlightWorld.Tuning.Dash;
        private static float MaxSpeed => Flight.MaxSpeed;
        private static float TickSeconds => 1f / FlightWorld.Tuning.TicksPerSecond;

        /// <summary>The most that thrust can change within the tick of the Dash itself.</summary>
        private static float OneTick => Flight.Acceleration * TickSeconds + SpeedTolerance;

        [Test]
        public void DashAddsTheTunedSpeedInTheSteeredDirection(
            [ValueSource(nameof(Directions))] Vector3 direction, [Values] bool atMaxSpeed, [Values(0f, 135f)] float yaw)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            using var world = new FlightWorld(rotation);
            if (atMaxSpeed)
                world.Run(Steer(Vector3.forward), 1.5f);
            var before = world.Ship.Velocity;
            world.Step(Dash(direction));
            Assert.That(Vector3.Distance(world.Ship.Velocity, before + rotation * direction * Tuning.Speed),
                Is.LessThan(OneTick));
        }

        [Test]
        public void DashGoesAlongTheNoseWithoutADirection([Values(-45f, 0f, 45f)] float noseUp, [Values] bool enginesOff)
        {
            var rotation = Quaternion.Euler(-noseUp, 60f, 0f);
            using var world = new FlightWorld(rotation);
            if (enginesOff)
                world.Step(new ShipInput(default, toggleEngines: true));
            world.Step(Dash(Vector3.zero));
            Assert.That(Vector3.Distance(world.Ship.Velocity, rotation * Vector3.forward * Tuning.Speed), Is.LessThan(OneTick));
        }

        // With nothing kept, a Dash is what it was before Al asked for its speed to stay. KeptSpeedTests has
        // the rest.
        [Test]
        public void DashIsFeltThenFadesSmoothlyToMaxSpeedWhenNothingIsKept(
            [ValueSource(nameof(Directions))] Vector3 direction, [Values] bool alongTheMovement, [Values] bool released)
        {
            // Any direction works to find one at a right angle, as long as it is not one of those tested.
            var flying = alongTheMovement ? direction : Vector3.Cross(direction, new Vector3(1f, 2f, 3f)).normalized;
            using var world = new FlightWorld(tuning: KeptSpeedTests.Keeping(0f));
            world.Run(Steer(flying), 1.5f);
            world.Step(Dash(direction));
            AssertFades(world, released ? ShipInput.None : Steer(direction));

            if (released)
                Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(SpeedTolerance), "It should hover.");
            else
                Assert.That(Vector3.Distance(world.Ship.Velocity, direction * MaxSpeed), Is.LessThan(MaxSpeed * 0.01f));
        }

        [Test]
        public void DashIsFeltFromAHoverWhenNothingIsKept([ValueSource(nameof(Directions))] Vector3 direction)
        {
            using var world = new FlightWorld(tuning: KeptSpeedTests.Keeping(0f));
            world.Step(Dash(direction));
            // Exactly the push after one tick of fading: thrust must not add to it in the same tick.
            Assert.That(world.Ship.Velocity.magnitude,
                Is.EqualTo(Tuning.Speed - Flight.DashFade * TickSeconds).Within(SpeedTolerance));
            AssertFades(world, Steer(direction));
            Assert.That(Vector3.Distance(world.Ship.Velocity, direction * MaxSpeed), Is.LessThan(MaxSpeed * 0.01f));
        }

        [Test]
        public void SteeringDoesNotShortenOrLengthenADashWhenNothingIsKept(
            [ValueSource(nameof(Directions))] Vector3 steering)
        {
            using var world = new FlightWorld(tuning: KeptSpeedTests.Keeping(0f));
            world.Run(Steer(Vector3.forward), 1.5f);
            world.Step(Dash(Vector3.forward));
            AssertFades(world, Steer(steering));
        }

        [Test]
        public void DashAgainstTheMovementTurnsTheShipAroundAtOnce([ValueSource(nameof(Directions))] Vector3 direction)
        {
            using var world = new FlightWorld();
            world.Run(Steer(-direction), 1.5f);
            world.Step(Dash(direction));
            Assert.That(Vector3.Dot(world.Ship.Velocity, direction), Is.GreaterThan(0f));
            world.Run(Steer(direction), 0.2f);
            Assert.That(Vector3.Dot(world.Ship.Velocity, direction), Is.GreaterThan(MaxSpeed * 0.9f));
        }

        [Test]
        public void DashOnCooldownChangesNothing([Values] bool enginesOff)
        {
            using var pressing = new FlightWorld();
            using var waiting = new FlightWorld();
            var right = new Numerics.Vector3(1f, 0f, 0f);
            for (var tick = 0; tick < FlightWorld.Ticks(Tuning.Cooldown); tick++)
            {
                var toggles = enginesOff && tick == 10;
                pressing.Step(new ShipInput(right, 0f, 0f, toggles, dash: true));
                waiting.Step(new ShipInput(right, 0f, 0f, toggles, dash: tick == 0));
                AssertSame(pressing, waiting);
            }

            // Ready again, but a press from before must not have been kept.
            Assert.That(pressing.Simulation.DashSecondsLeft(0), Is.EqualTo(0f));
            pressing.Step(Steer(Vector3.right));
            waiting.Step(Steer(Vector3.right));
            AssertSame(pressing, waiting);

            var before = pressing.Ship.Velocity;
            pressing.Step(Dash(Vector3.up));
            Assert.That(pressing.Ship.Velocity.y, Is.GreaterThan(before.y + Tuning.Speed - OneTick));
        }

        [Test]
        public void DashRelightsTheEngines()
        {
            using var world = Fall(1f);
            world.Step(Dash(Vector3.right));
            Assert.That(world.Ship.EnginesOn, Is.True);
            Assert.That(world.Ship.Velocity.x, Is.EqualTo(Tuning.Speed).Within(OneTick));
            world.Run(ShipInput.None, 6f);
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(SpeedTolerance), "It should hover.");
        }

        [Test]
        public void DashPressedWithTheEngineToggleLeavesTheEnginesOn([Values] bool enginesOff)
        {
            using var world = enginesOff ? Fall(0.5f) : new FlightWorld();
            world.Step(new ShipInput(new Numerics.Vector3(1f, 0f, 0f), toggleEngines: true, dash: true));
            Assert.That(world.Ship.EnginesOn, Is.True);
            Assert.That(world.Ship.Velocity.x, Is.GreaterThan(MaxSpeed));
        }

        [Test]
        public void DashWinsOverTheEngineToggleOfTheSameTick()
        {
            // A dive under thrust is not a fall, so it must stop as quickly as without the toggle.
            using var both = new FlightWorld();
            using var dashOnly = new FlightWorld();
            foreach (var world in new[] { both, dashOnly })
            {
                world.Run(Steer(Vector3.down), 1.5f);
                world.Step(new ShipInput(new Numerics.Vector3(1f, 0f, 0f), toggleEngines: world == both, dash: true));
                world.Run(ShipInput.None, 1f);
            }
            AssertSame(both, dashOnly);
        }

        [Test]
        public void EngineToggleWorksWhileTheDashIsOnCooldown()
        {
            using var world = new FlightWorld();
            world.Step(Dash(Vector3.forward));
            world.Step(new ShipInput(default, toggleEngines: true, dash: true));
            Assert.That(world.Ship.EnginesOn, Is.False);
        }

        [Test]
        public void RelightingWithADashStopsAFallNoFasterThanTheTunedRecovery(
            [Values(0.1f, 1f, 3f)] float secondsOfFall, [ValueSource(nameof(Directions))] Vector3 direction,
            [Values] bool relitJustBefore)
        {
            using var world = Fall(secondsOfFall);
            if (relitJustBefore)
                world.Step(new ShipInput(default, toggleEngines: true));
            // Only the push itself counts against the fall, so sideways it takes nothing away.
            var left = -world.Ship.Velocity.y - Mathf.Max(0f, direction.y) * Tuning.Speed;
            world.Step(Dash(direction));
            for (var ticks = 1; left - Flight.FallRecovery * TickSeconds * ticks > 0f; ticks++)
            {
                Assert.That(-world.Ship.Velocity.y,
                    Is.GreaterThanOrEqualTo(left - Flight.FallRecovery * TickSeconds * ticks - SpeedTolerance));
                world.Step(Steer(direction));
            }
            world.Run(ShipInput.None, 4f);
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(SpeedTolerance), "It should hover.");
        }

        [Test]
        public void SidewaysDashIsJustAsStrongDuringAFall()
        {
            using var hovering = new FlightWorld();
            using var falling = Fall(3f);
            hovering.Step(Dash(Vector3.right));
            falling.Step(Dash(Vector3.right));
            for (var tick = 0; tick < FlightWorld.Ticks(1f); tick++)
            {
                hovering.Step(Steer(Vector3.right));
                falling.Step(Steer(Vector3.right));
                Assert.That(falling.Ship.Velocity.x, Is.EqualTo(hovering.Ship.Velocity.x).Within(SpeedTolerance));
            }
        }

        [Test]
        public void DashNeverGoesThroughTheRoom(
            [ValueSource(nameof(Directions))] Vector3 direction, [Values] bool cutAfterwards)
        {
            using var world = new FlightWorld(inTestRoom: true);
            var room = new Bounds(world.Ship.Position, Vector3.zero);
            foreach (var surface in world.Room.GetComponentsInChildren<Renderer>().Where(part => part.name == "Surface"))
                room.Encapsulate(surface.bounds);
            // A very fast Ship may sink in for one tick, before physics pushes it out again.
            room.Expand(2f);

            var cooldown = FlightWorld.Ticks(Tuning.Cooldown);
            for (var tick = 0; tick < 5 * cooldown; tick++)
            {
                // Cutting right after a Dash keeps its speed, so the next one adds to it.
                var cuts = cutAfterwards && tick % cooldown == 1;
                world.Step(new ShipInput(direction.ToNumerics(), 0f, 0f, cuts, dash: tick % cooldown == 0));
                Assert.That(room.Contains(world.Ship.Position), $"It left the room at tick {tick}: {world.Ship.Position}.");
            }
        }

        [Test]
        public void SameDashesGiveTheSameState()
        {
            Assert.That(DashAboutTheRoom(), Is.EqualTo(DashAboutTheRoom()));
        }

        private static string DashAboutTheRoom()
        {
            using var world = new FlightWorld(inTestRoom: true);
            for (var tick = 0; tick < FlightWorld.Ticks(15f); tick++)
            {
                var steering = HoverFlightTests.Manoeuvre(tick);
                world.Step(new ShipInput(steering.Move, steering.Yaw, steering.Pitch,
                    tick % FlightWorld.Ticks(1.3f) == 0, tick % FlightWorld.Ticks(0.5f) == 0));
            }
            // "R" keeps every bit, so this compares exact values and not rounded ones.
            return string.Join(" ", world.Ship.Position.ToString("R"), world.Ship.Rotation.ToString("R"),
                world.Ship.Velocity.ToString("R"), world.Ship.AngularVelocity.ToString("R"));
        }

        /// <summary>Call right after a Dash: clearly above the maximum speed, then steadily back to it.</summary>
        private static void AssertFades(FlightWorld world, ShipInput steering)
        {
            var speed = world.Ship.Velocity.magnitude;
            Assert.That(speed, Is.GreaterThan(MaxSpeed * 1.4f));
            for (var tick = 1; tick <= FlightWorld.Ticks(2f); tick++)
            {
                world.Step(steering);
                var now = world.Ship.Velocity.magnitude;
                Assert.That(now, Is.LessThanOrEqualTo(Mathf.Max(speed, MaxSpeed) + SpeedTolerance), "Thrust added to it.");
                // Below, normal flight takes over.
                if (speed > MaxSpeed + Flight.DashFade * TickSeconds + SpeedTolerance)
                    Assert.That(speed - now, Is.LessThanOrEqualTo(Flight.DashFade * TickSeconds + SpeedTolerance), "It dropped.");
                if (tick == FlightWorld.Ticks(0.1f))
                    Assert.That(now, Is.GreaterThan(MaxSpeed * 1.2f), "It is over too soon to be felt.");
                if (tick == FlightWorld.Ticks(1f))
                    Assert.That(now, Is.LessThan(MaxSpeed * 1.01f), "It lasts too long.");
                speed = now;
            }
        }

        private static void AssertSame(FlightWorld one, FlightWorld other)
        {
            Assert.That(one.Ship.Position, Is.EqualTo(other.Ship.Position));
            Assert.That(one.Ship.Velocity, Is.EqualTo(other.Ship.Velocity));
            Assert.That(one.Ship.EnginesOn, Is.EqualTo(other.Ship.EnginesOn));
            Assert.That(one.Simulation.DashSecondsLeft(0), Is.EqualTo(other.Simulation.DashSecondsLeft(0)));
        }

        private static ShipInput Dash(Vector3 direction) => new ShipInput(direction.ToNumerics(), dash: true);

        private static ShipInput Steer(Vector3 direction) => new ShipInput(direction.ToNumerics());

        /// <summary>A Ship that has been falling for a while, with its Engines still off.</summary>
        private static FlightWorld Fall(float seconds)
        {
            var world = new FlightWorld();
            world.Step(new ShipInput(default, toggleEngines: true));
            world.Run(ShipInput.None, seconds);
            return world;
        }

        private static IEnumerable<Vector3> Directions() => HoverFlightTests.Directions();
    }
}
