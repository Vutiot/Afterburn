using System;
using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    /// <summary>The full turn that Al wants to keep, and everything that can happen during it.</summary>
    public sealed class RocketFlipTests
    {
        private const float SpeedTolerance = 0.01f;

        private static readonly Vector3 Travel = new Vector3(20f, 10f, 60f);
        private static readonly ShipInput Press = new ShipInput(default, flip: true);
        private static readonly ShipInput Toggle = new ShipInput(default, toggleEngines: true);

        private static RocketTuning Tuning => FlightWorld.Tuning.Rocket;
        private static float TickSeconds => 1f / FlightWorld.Tuning.TicksPerSecond;

        [Test]
        public void FlipTurnsOnceAndEndsInTheSameRotationAtTheSameSpeed(
            [ValueSource(nameof(Ways))] Vector2 way, [Values] bool withKeys,
            [ValueSource(nameof(Rotations))] Quaternion rotation)
        {
            using var world = Flying(rotation);
            var turned = 0f;
            world.Step(Chosen(way, withKeys));
            for (var ticks = 1; world.Simulation.IsFlipping(0); ticks++)
            {
                turned += world.Ship.AngularVelocity.magnitude * Mathf.Rad2Deg * TickSeconds;
                Assert.That(Vector3.Distance(world.Ship.Velocity, Travel), Is.LessThan(SpeedTolerance));
                if (ticks == FlightWorld.Ticks(Tuning.FlipSeconds / 4f))
                    AssertTurnsTo(way, Quaternion.Inverse(rotation) * world.Ship.Rotation);
                world.Step(ShipInput.None);
                Assert.That(ticks, Is.LessThanOrEqualTo(FlightWorld.Ticks(Tuning.FlipSeconds)));
            }
            turned += world.Ship.AngularVelocity.magnitude * Mathf.Rad2Deg * TickSeconds;
            Assert.That(turned, Is.EqualTo(360f).Within(2f));
            Assert.That(Quaternion.Angle(world.Ship.Rotation, rotation), Is.LessThan(0.1f));
            world.Run(ShipInput.None, 0.2f);
            Assert.That(Quaternion.Angle(world.Ship.Rotation, rotation), Is.LessThan(0.1f), "It turned on.");
        }

        /// <summary>As seen from the Ship: the nose goes to the front or to the back over the Ship, or a wing goes down.</summary>
        private static void AssertTurnsTo(Vector2 way, Quaternion turned)
        {
            var (nose, wing) = (turned * Vector3.forward, turned * Vector3.right);
            if (way.x == 0f)
            {
                Assert.That(nose.y * (way.y < 0f ? 1f : -1f), Is.GreaterThan(0.3f));
                Assert.That(Vector3.Angle(wing, Vector3.right), Is.LessThan(1f));
                return;
            }
            Assert.That(wing.y * way.x, Is.LessThan(-0.3f));
            Assert.That(Vector3.Angle(nose, Vector3.forward), Is.LessThan(1f));
        }

        [Test]
        public void ManyFlipsInARowDoNotAddUp([ValueSource(nameof(Ways))] Vector2 way)
        {
            var rotation = Quaternion.Euler(-20f, 130f, 0f);
            using var world = Flying(rotation);
            for (var flip = 0; flip < 10; flip++)
            {
                world.Step(Chosen(way, false));
                world.Run(ShipInput.None, Tuning.FlipCooldown);
            }
            Assert.That(Quaternion.Angle(world.Ship.Rotation, rotation), Is.LessThan(0.1f));
        }

        /// <summary>
        /// The stick that chooses the side also rolls the Ship, from the moment the thumb starts to move until the press.
        /// </summary>
        [Test]
        public void StickThatChoosesTheSideDoesNotTiltTheShip(
            [Values(-1f, 1f)] float side, [Values(0f, 0.1f, 0.2f)] float held, [Values(100f, 200f)] float sensitivity,
            [Values(0f, 0.5f)] float yaw)
        {
            using var world = Flying();
            var before = PressWithAThumb(world, side, held, sensitivity, yaw);
            var level = Quaternion.LookRotation(before * Vector3.forward);
            Assert.That(Quaternion.Angle(before, level), Is.GreaterThan(3f), "The stick rolls the Ship.");
            Assert.That(Quaternion.Angle(world.Ship.Rotation, level), Is.LessThan(1f));
        }

        [Test]
        public void FlipKeepsARollThatThePlayerMadeOnPurpose(
            [Values(-1f, 1f)] float side, [Values(100f, 200f)] float sensitivity)
        {
            using var world = Flying();
            var before = PressWithAThumb(world, side, 0.4f, sensitivity, 0f);
            Assert.That(Quaternion.Angle(world.Ship.Rotation, before), Is.LessThan(1f));
        }

        /// <summary>No thumb pushes a stick exactly forward, and the little roll of that must not count.</summary>
        [Test]
        public void StickThatWasNotExactlyForwardDoesNotTiltTheShip([Values(-0.1f, 0.03f, 0.1f)] float aside)
        {
            using var world = Flying();
            world.Run(new ShipInput(default, stick: new Numerics.Vector2(aside, 0.95f)), 0.5f);
            var before = world.Ship.Rotation;
            PressWithAThumb(world, 1f, 0.1f, 100f, 0f);
            Assert.That(Quaternion.Angle(world.Ship.Rotation, before), Is.LessThan(1f));
        }

        /// <summary>Nobody presses to the tick, so none may decide between the whole roll and nothing.</summary>
        [Test]
        public void NoSingleTickDecidesHowMuchRollAFlipTakesBack()
        {
            var tilt = 0f;
            for (var held = FlightWorld.Ticks(0.15f); held <= FlightWorld.Ticks(0.4f); held++)
            {
                using var world = Flying();
                PressWithAThumb(world, 1f, held * TickSeconds, 100f, 0f);
                Assert.That(world.Ship.AngularVelocity.magnitude, Is.LessThan(0.05f), "It turned on.");
                var now = Quaternion.Angle(world.Ship.Rotation, Quaternion.identity);
                Assert.That(now, Is.EqualTo(tilt).Within(8f), $"Held for {held} ticks.");
                tilt = now;
            }
            Assert.That(tilt, Is.GreaterThan(80f), "It was on purpose in the end.");
        }

        [Test]
        public void KeyThatChoosesTheSideDoesNotTiltTheShip([Values(-1f, 1f)] float side)
        {
            using var world = Flying();
            var key = new Numerics.Vector3(side, 0f, 1f);
            world.Run(new ShipInput(key), 0.15f);
            world.Step(new ShipInput(key, flip: true));
            world.Run(ShipInput.None, Tuning.FlipSeconds);
            Assert.That(Quaternion.Angle(world.Ship.Rotation, Quaternion.identity), Is.LessThan(1f));
        }

        /// <summary>
        /// The thumb takes 0.1 s to the edge of the stick, holds it there, and goes back once the player sees the flip.
        /// </summary>
        /// <returns>The rotation at the press. The world stops at the end of the flip.</returns>
        private static Quaternion PressWithAThumb(FlightWorld world, float side, float held, float sensitivity, float yaw)
        {
            const float thumb = 0.1f;
            world.Step(new ShipInput(default, settings: FlightSettings.None
                .With(FlightModel.Rocket, FlightSetting.TurnSensitivity, sensitivity)));
            for (var tick = 1; tick <= FlightWorld.Ticks(thumb + held); tick++)
                world.Step(With(Mathf.Min(1f, tick * TickSeconds / thumb)));
            var before = world.Ship.Rotation;
            world.Step(With(1f, true));
            for (var tick = 1; world.Simulation.IsFlipping(0); tick++)
                world.Step(With(Mathf.Clamp01(1f - (tick * TickSeconds - 0.2f) / thumb)));
            return before;

            ShipInput With(float stick, bool flip = false) =>
                new ShipInput(default, yaw, stick: new Numerics.Vector2(side * stick, 0f), flip: flip);
        }

        [Test]
        public void FlipKeepsItsTimeWhenTheTuningChanges([Values(0.3f, 0.9f, 2f)] float seconds)
        {
            var tuning = FlightWorld.TuningWith(changed => changed.Rocket.FlipCooldown = 2f);
            using var world = new FlightWorld(model: FlightModel.Rocket, tuning: tuning);
            world.Step(Press);
            world.Run(ShipInput.None, 0.2f);
            tuning.Rocket.FlipSeconds = seconds;
            tuning.Changes++;
            world.Run(ShipInput.None, Tuning.FlipSeconds - 0.2f);
            Assert.That(world.Simulation.IsFlipping(0), Is.False);
            Assert.That(Quaternion.Angle(world.Ship.Rotation, Quaternion.identity), Is.LessThan(0.1f));
            world.Run(ShipInput.None, 0.2f);
            Assert.That(Quaternion.Angle(world.Ship.Rotation, Quaternion.identity), Is.LessThan(0.1f), "It turned on.");
        }

        /// <summary>Between two rocks, for instance. The rest of the turn is lost.</summary>
        [Test]
        public void ShipThatIsStuckDoesNotSpinOnAfterItsFlip([ValueSource(nameof(Ways))] Vector2 way)
        {
            using var world = Flying();
            world.Step(Chosen(way, false));
            world.Run(ShipInput.None, Tuning.FlipSeconds / 3f);
            var stuck = world.Ship.Rotation;
            while (world.Simulation.IsFlipping(0))
            {
                world.Ship.GetComponent<Rigidbody>().rotation = stuck;
                world.Step(ShipInput.None);
            }
            world.Run(ShipInput.None, 0.5f);
            Assert.That(Quaternion.Angle(world.Ship.Rotation, stuck), Is.LessThan(1f));
        }

        [Test]
        public void PressDuringAFlipOrItsCooldownDoesNothing()
        {
            using var once = Flying();
            using var twice = Flying();
            foreach (var world in new[] { once, twice })
                world.Step(Press);
            for (var tick = 1; tick < FlightWorld.Ticks(Tuning.FlipCooldown); tick++)
            {
                once.Step(ShipInput.None);
                twice.Step(new ShipInput(default, stick: Numerics.Vector2.Zero, flip: true));
                Assert.That(twice.Ship.Rotation, Is.EqualTo(once.Ship.Rotation), $"Tick {tick}.");
            }
            Assert.That(twice.Simulation.IsFlipping(0), Is.False);
            twice.Step(Press);
            Assert.That(twice.Simulation.IsFlipping(0), Is.True);
        }

        [Test]
        public void FlipNeedsTheEnginesAndTheRefusedPressCostsNothing()
        {
            using var world = Flying();
            world.Step(Toggle);
            world.Step(Press);
            Assert.That(world.Simulation.IsFlipping(0), Is.False);
            world.Step(new ShipInput(default, toggleEngines: true, flip: true));
            Assert.That(world.Simulation.IsFlipping(0), Is.True);
        }

        [Test]
        public void ShipWithCutEnginesFallsAndStillEndsItsFlip()
        {
            using var world = Flying();
            world.Step(Press);
            world.Run(ShipInput.None, Tuning.FlipSeconds / 2f);
            var velocity = world.Ship.Velocity;
            world.Step(Toggle);
            var fallen = TickSeconds;
            for (; world.Simulation.IsFlipping(0); fallen += TickSeconds)
                world.Step(ShipInput.None);
            Assert.That(world.Ship.EnginesOn, Is.False);
            Assert.That(Vector3.Distance(
                world.Ship.Velocity, velocity + Vector3.down * (FlightWorld.Tuning.Flight.Gravity * fallen)),
                Is.LessThan(SpeedTolerance));
            Assert.That(Quaternion.Angle(world.Ship.Rotation, Quaternion.identity), Is.LessThan(1f));
        }

        /// <summary>The view stays where the flip began, so left is left of that, wherever the Ship points now.</summary>
        [Test]
        public void DashDuringAFlipGoesWhereThePlayerSeesIt([ValueSource(nameof(Ways))] Vector2 way)
        {
            var rotation = Quaternion.Euler(-20f, 130f, 0f);
            using var world = Flying(rotation);
            world.Step(Press);
            world.Run(ShipInput.None, Tuning.FlipSeconds * 0.4f);
            world.Step(new ShipInput(default, dash: true, stick: new Numerics.Vector2(way.x, way.y)));
            var direction = way == Vector2.zero ? Vector3.forward : new Vector3(way.x, 0f, way.y);
            var after = Travel + rotation * direction * FlightWorld.Tuning.Dash.Speed;
            Assert.That(world.Simulation.IsFlipping(0), Is.True);
            while (world.Simulation.IsFlipping(0))
            {
                Assert.That(Vector3.Distance(world.Ship.Velocity, after), Is.LessThan(SpeedTolerance));
                world.Step(ShipInput.None);
            }
            Assert.That(Quaternion.Angle(world.Ship.Rotation, rotation), Is.LessThan(1f));
        }

        [Test]
        public void FlipKeepsTheSpeedOfADash()
        {
            using var world = Flying();
            var pushing = new ShipInput(default, rightTrigger: 1f);
            world.Step(new ShipInput(default, rightTrigger: 1f, dash: true));
            world.Run(pushing, 0.5f);
            var speed = world.Ship.Velocity.magnitude;
            world.Step(new ShipInput(default, rightTrigger: 1f, flip: true));
            world.Run(pushing, 2f, () => Assert.That(world.Simulation.IsSupersonic(0), Is.True));
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(speed).Within(3f).Percent);
        }

        [Test]
        public void AnotherFlightModelEndsAFlipAndTheShipBecomesLevel(
            [Values(FlightModel.Hover, FlightModel.SixAxis, FlightModel.GripDrift)] FlightModel to,
            [ValueSource(nameof(Ways))] Vector2 way, [Values(0.1f, 0.3f, 0.5f)] float seconds)
        {
            using var world = Flying();
            world.Step(Chosen(way, false));
            world.Run(ShipInput.None, seconds);
            Assert.That(world.Simulation.IsFlipping(0), Is.True);
            var (velocity, rotation) = (world.Ship.Velocity, world.Ship.Rotation);
            world.SwitchTo(to);
            Assert.That(world.Simulation.IsFlipping(0), Is.False);
            Assert.That(Vector3.Distance(world.Ship.Velocity, velocity), Is.LessThan(6f));
            Assert.That(Quaternion.Angle(world.Ship.Rotation, rotation), Is.LessThan(9f), "It turns on for one tick.");

            world.Run(ShipInput.None, 3f);
            Assert.That(FlightTasks.OffLevel(world.Ship), Is.LessThan(1f));
            Assert.That(world.Ship.AngularVelocity.magnitude, Is.LessThan(0.05f));

            // Coming back does not go on with it.
            world.SwitchTo(FlightModel.Rocket);
            Assert.That(world.Simulation.IsFlipping(0), Is.False);
        }

        [Test]
        public void OtherFlightModelsHaveNoFlip(
            [Values(FlightModel.Hover, FlightModel.SixAxis, FlightModel.GripDrift)] FlightModel model)
        {
            using var pressing = new FlightWorld(model: model);
            using var flying = new FlightWorld(model: model);
            for (var tick = 0; tick < FlightWorld.Ticks(2f); tick++)
            {
                pressing.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), 0.3f, flip: tick % 10 == 0));
                flying.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), 0.3f));
                Assert.That(pressing.Simulation.IsFlipping(0), Is.False);
                Assert.That(pressing.Ship.Rotation, Is.EqualTo(flying.Ship.Rotation));
                Assert.That(pressing.Ship.Velocity, Is.EqualTo(flying.Ship.Velocity));
            }
        }

        /// <summary>The wall pushes the Ship away, and the flip leads back to where it began all the same.</summary>
        [Test]
        public void FlipThatHitsAWallStillEndsWhereItBegan(
            [ValueSource(nameof(Ways))] Vector2 way, [Values(0f, 30f, 90f)] float towards,
            [Values(20f, 80f, 215f)] float speed)
        {
            using var world = new FlightWorld(inTestRoom: true, model: FlightModel.Rocket);
            var room = FlightModelTests.InnerSpace(world.Room);
            var rotation = Quaternion.Euler(0f, towards, 0f);
            // Next to the wall on its right, which it reaches early in the flip.
            var beside = new Vector3(room.max.x - 5f - speed * 0.1f * Mathf.Sin(towards * Mathf.Deg2Rad), room.center.y, 0f);
            world.Throw(beside, rotation, rotation * Vector3.forward * speed);
            var before = world.Ship.Velocity.magnitude;
            world.Step(Chosen(way, false));
            while (world.Simulation.IsFlipping(0))
            {
                world.Step(ShipInput.None);
                Assert.That(room.Contains(world.Ship.Position), $"It left the room: {world.Ship.Position}.");
            }
            TestContext.WriteLine($"Speed {before:F1} > {world.Ship.Velocity.magnitude:F1}, "
                + $"off by {Quaternion.Angle(world.Ship.Rotation, rotation):F1} degrees, x {world.Ship.Position.x - room.max.x:F1}");
            Assert.That(Quaternion.Angle(world.Ship.Rotation, rotation), Is.LessThan(0.5f));
            // A slow one kicks itself off the wall with its nose, which moves this fast in a flip.
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(Mathf.Max(before + 1f, 40f)), "The wall threw it away.");
        }

        [Test]
        public void FlipsNeverGoThroughTheRoom([ValueSource(nameof(Ways))] Vector2 way, [Values] bool unlimited)
        {
            using var world = new FlightWorld(
                Quaternion.Euler(20f, 30f, 0f), inTestRoom: true, model: FlightModel.Rocket,
                tuning: unlimited ? FlightModelTests.Unlimited() : null);
            var room = FlightModelTests.InnerSpace(world.Room);
            for (var tick = 0; tick < FlightWorld.Ticks(30f); tick++)
            {
                world.Step(new ShipInput(
                    default, 0.2f, dash: tick % 260 == 0, stick: new Numerics.Vector2(way.x, way.y), rightTrigger: 1f, flip: true));
                Assert.That(room.Contains(world.Ship.Position), $"It left the room at tick {tick}: {world.Ship.Position}.");
            }
        }

        [Test]
        public void SameFlipsGiveTheSameState()
        {
            Assert.That(Flight(), Is.EqualTo(Flight()));

            (Vector3, Quaternion, Vector3, Vector3)[] Flight()
            {
                using var world = new FlightWorld(inTestRoom: true, model: FlightModel.Rocket);
                return Enumerable.Range(0, FlightWorld.Ticks(20f)).Select(tick =>
                {
                    var steering = FlightModelTests.Manoeuvre(tick);
                    world.Step(new ShipInput(
                        steering.Move, steering.Yaw, steering.Pitch, tick % 310 == 200, tick % 260 == 30,
                        stick: steering.Stick, rightTrigger: steering.RightTrigger, leftTrigger: steering.LeftTrigger,
                        flip: tick % 45 == 0));
                    return (world.Ship.Position, world.Ship.Rotation, world.Ship.Velocity, world.Ship.AngularVelocity);
                }).ToArray();
            }
        }

        private static FlightWorld Flying(Quaternion? rotation = null)
        {
            var world = new FlightWorld(model: FlightModel.Rocket);
            world.Throw(Vector3.zero, rotation ?? Quaternion.identity, Travel);
            return world;
        }

        private static ShipInput Chosen(Vector2 way, bool withKeys) => withKeys
            ? new ShipInput(new Numerics.Vector3(way.x, 0f, way.y), flip: true)
            : new ShipInput(default, stick: new Numerics.Vector2(way.x, way.y), flip: true);

        /// <summary>The last one is a stick in the middle.</summary>
        private static IEnumerable<Vector2> Ways() =>
            new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right, Vector2.zero };

        private static IEnumerable<Quaternion> Rotations() => new[]
        {
            Quaternion.identity, Quaternion.Euler(-90f, 0f, 0f), Quaternion.Euler(0f, 60f, 180f), Quaternion.Euler(35f, 100f, -70f),
        };
    }
}
