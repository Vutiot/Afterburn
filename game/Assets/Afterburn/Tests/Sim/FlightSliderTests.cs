using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    /// <summary>
    /// What each slider does to a real flight, in each flight model that a player can choose. A slider that is not
    /// touched does nothing, which all the other tests of flight show.
    /// </summary>
    public sealed class FlightSliderTests
    {
        private const float SpeedTolerance = 0.01f;

        private static readonly ShipInput Push = new ShipInput(new Numerics.Vector3(0f, 0f, 1f));
        private static readonly ShipInput Toggle = new ShipInput(default, toggleEngines: true);

        private static IEnumerable<FlightModel> Models => FlightModels.Offered;

        private static float TickSeconds => 1f / FlightWorld.Tuning.TicksPerSecond;

        /// <summary>As far as a stick or two keys can go.</summary>
        private static readonly Vector2 FullTurnOfAMouse = Vector2.one;
        private static readonly Vector2[] FullTurns = { Vector2.right, Vector2.up, Vector2.one.normalized, FullTurnOfAMouse };

        [Test]
        public void ForceOfTheDashIsTheSpeedItAdds(
            [ValueSource(nameof(Models))] FlightModel model, [Values(40f, 135f, 220f)] float force)
        {
            using var world = Flying(model, FlightSetting.DashSpeed, force);
            world.Step(new ShipInput(new Numerics.Vector3(1f, 0f, 0f), dash: true));
            // Thrust may add its own within that tick.
            Assert.That(world.Ship.Velocity.x, Is.EqualTo(force).Within(FlightWorld.Tuning.Flight.Acceleration * TickSeconds + 0.1f));
        }

        [Test]
        public void CruiseSpeedIsReachedAndNeverPassed(
            [ValueSource(nameof(Models))] FlightModel model, [Values(50f, 80f, 150f)] float cruise)
        {
            using var world = Flying(model, FlightSetting.CruiseSpeed, cruise);
            world.Run(Push, 5f, () => Assert.That(world.Ship.Velocity.magnitude, Is.LessThanOrEqualTo(cruise + SpeedTolerance)));
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(cruise).Within(cruise * 0.02f));
        }

        [TestCase(FlightModel.Hover, 150f)]
        [TestCase(FlightModel.Hover, 1200f)]
        [TestCase(FlightModel.Rocket, 130f)]
        [TestCase(FlightModel.Rocket, 350f)]
        [TestCase(FlightModel.GripDrift, 100f)]
        [TestCase(FlightModel.GripDrift, 350f)]
        public void AccelerationIsTheSpeedGainedPerSecond(FlightModel model, float acceleration)
        {
            using var world = Flying(model, FlightSetting.Acceleration, acceleration);
            const int ticks = 2;
            world.Run(Push, ticks * TickSeconds);
            Assert.That(world.Ship.Velocity.z / (ticks * TickSeconds), Is.EqualTo(acceleration).Within(acceleration * 0.02f));
        }

        [Test]
        public void TurnsAreFasterByTheSameFactorAtEveryMoment(
            [ValueSource(nameof(Models))] FlightModel model, [Values(50f, 150f, 200f)] float percent)
        {
            using var usual = new FlightWorld(model: model);
            using var world = Flying(model, FlightSetting.TurnSensitivity, percent);
            for (var tick = 0; tick < FlightWorld.Ticks(0.4f); tick++)
            {
                foreach (var ship in new[] { usual, world })
                    ship.Step(new ShipInput(default, 1f));
                Assert.That(world.Ship.AngularVelocity.y, Is.EqualTo(usual.Ship.AngularVelocity.y * percent / 100f).Within(0.02f));
            }
            Assert.That(usual.Ship.AngularVelocity.y, Is.GreaterThan(1f));

            // The mouse turns the Ship by an angle and not at a speed. Both have to change alike.
            var speeds = FlightModels.Of(model).TurnSpeed(0f, world.Simulation.Tuning) / FlightModels.Of(model).TurnSpeed(0f, FlightWorld.Tuning);
            Assert.That(speeds.X * 100f, Is.EqualTo(percent).Within(0.01f));
            Assert.That(speeds.Y * 100f, Is.EqualTo(percent).Within(0.01f));
            Assert.That(world.Simulation.Tuning.Controls.MouseDegreesPerPixel,
                Is.EqualTo(FlightWorld.Tuning.Controls.MouseDegreesPerPixel * percent / 100f).Within(1e-5f));
        }

        [TestCase(50f)]
        [TestCase(200f)]
        public void DriftSlidesLongerByTheSameFactor(float percent)
        {
            const float seconds = 0.4f;
            var usual = AngleAfterADrift(100f, seconds);
            Assert.That(AngleAfterADrift(percent, seconds * percent / 100f), Is.EqualTo(usual).Within(0.5f));

            // How far the Ship still slides to the side of its nose, from 60 degrees at the start.
            static float AngleAfterADrift(float percent, float seconds)
            {
                using var world = Flying(FlightModel.GripDrift, FlightSetting.DriftSensitivity, percent);
                world.Throw(Vector3.zero, Quaternion.identity, Quaternion.Euler(0f, 60f, 0f) * Vector3.forward * 60f);
                world.Run(new ShipInput(default, leftTrigger: 0.4f), seconds);
                return Vector3.Angle(world.Ship.Rotation * Vector3.forward, world.Ship.Velocity);
            }
        }

        [TestCase(25f)]
        [TestCase(100f)]
        [TestCase(250f)]
        public void DriftGivesTheNoseMoreTurningByTheSameFactor(float percent)
        {
            var gripping = TurnSpeed(0f);
            var usual = FlightWorld.Tuning.GripDrift.DriftTurn - 1f;
            Assert.That(TurnSpeed(0.4f) / gripping - 1f, Is.EqualTo(usual * percent / 100f).Within(0.01f));

            float TurnSpeed(float trigger)
            {
                using var world = Flying(FlightModel.GripDrift, FlightSetting.DriftSensitivity, percent);
                world.Run(new ShipInput(default, 1f, leftTrigger: trigger), 1f);
                return world.Ship.AngularVelocity.y;
            }
        }

        [Test]
        public void GravityIsTheSpeedGainedPerSecondWithoutEngines(
            [ValueSource(nameof(Models))] FlightModel model, [Values(10f, 45f, 100f)] float gravity)
        {
            using var world = Flying(model, FlightSetting.Gravity, gravity);
            world.Step(Toggle);
            world.Run(ShipInput.None, 1f - TickSeconds);
            Assert.That(-world.Ship.Velocity.y, Is.EqualTo(gravity).Within(0.05f));
        }

        [TestCase(FlightModel.Rocket)]
        [TestCase(FlightModel.GripDrift)]
        public void HighestCruiseSpeedIsReachedWithTheLeastAcceleration(FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            world.Step(new ShipInput(default, settings: FlightSettings.None
                .With(model, FlightSetting.CruiseSpeed, float.MaxValue)
                .With(model, FlightSetting.Acceleration, float.MinValue)));
            world.Run(Push, 6f);
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(150f).Within(1.5f));
        }

        [Test]
        public void SpeedOfADashIsKeptAsFarAsAsked([ValueSource(nameof(Models))] FlightModel model)
        {
            var before = 0f;
            foreach (var percent in new[] { 0f, 50f, 100f })
            {
                using var world = Flying(model, FlightSetting.DashKept, percent);
                world.Run(Push, 2f);
                world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), dash: true));
                var peak = world.Ship.Velocity.magnitude;
                world.Run(Push, 0.6f);
                Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(before + 5f), $"{percent} %");
                before = world.Ship.Velocity.magnitude;
                world.Run(Push, 1.4f);
                if (percent == 0f)
                    Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(80f).Within(1f));
                if (percent == 100f)
                    Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(peak * 0.97f));
            }
        }

        [Test]
        public void SlidersOfOneModelLeaveTheOthersExactlyAsTheyWere(
            [ValueSource(nameof(Models))] FlightModel adjusted, [ValueSource(nameof(Models))] FlightModel flown)
        {
            using var usual = new FlightWorld(inTestRoom: true, model: flown);
            using var world = new FlightWorld(inTestRoom: true, model: flown);
            var settings = Corner(adjusted, 0b0101010);
            var same = true;
            for (var tick = 0; tick < FlightWorld.Ticks(10f); tick++)
            {
                usual.Step(Manoeuvre(tick));
                world.Step(Manoeuvre(tick, tick == 0 ? settings : null));
                same &= world.Ship.Velocity == usual.Ship.Velocity && world.Ship.Rotation == usual.Ship.Rotation;
            }
            Assert.That(same, Is.EqualTo(adjusted != flown));
        }

        [Test]
        public void EachModelBringsItsOwnValuesAndTheOriginalsStay([ValueSource(nameof(Models))] FlightModel adjusted)
        {
            var asset = JsonUtility.ToJson(FlightWorld.Tuning);
            var settings = Corner(adjusted, 0b1010101);
            using var world = new FlightWorld(model: adjusted);
            var tuning = world.Simulation.Tuning;
            Assert.That(JsonUtility.ToJson(tuning), Is.EqualTo(asset));
            world.Step(new ShipInput(default, settings: settings));
            Assert.That(world.Simulation.Settings, Is.EqualTo(settings));
            foreach (var model in FlightModels.Offered.Append(adjusted))
            {
                world.SwitchTo(model);
                var expected = FlightWorld.TuningWith(copy => settings.ApplyTo(copy, model));
                Assert.That(JsonUtility.ToJson(tuning), Is.EqualTo(JsonUtility.ToJson(expected)));
                Assert.That(JsonUtility.ToJson(expected) == asset, Is.EqualTo(model != adjusted));
            }
            world.Step(new ShipInput(default, settings: settings.Without(adjusted)));
            Assert.That(JsonUtility.ToJson(tuning), Is.EqualTo(asset));
            Assert.That(world.Simulation.Tuning, Is.SameAs(tuning));
            Assert.That(JsonUtility.ToJson(FlightWorld.Tuning), Is.EqualTo(asset), "The asset has changed.");
        }

        [Test]
        public void EveryCombinationIsAValidTuning([ValueSource(nameof(Models))] FlightModel model)
        {
            foreach (var corner in Corners)
            {
                var tuning = FlightWorld.TuningWith(copy => Corner(model, corner).ApplyTo(copy, model));
                Assert.That(tuning.FindProblem(), Is.Null, $"Corner {corner}.");
                var cruise = FlightModels.Of(model).Tuning(tuning).MaxSpeed;
                Assert.That(tuning.SpeedLimit, Is.GreaterThanOrEqualTo(cruise + tuning.Dash.Speed), "It would cut a Dash.");
                Assert.That(cruise, Is.InRange(tuning.GripDrift.BestTurnSpeed, tuning.Supersonic.Until));
            }
        }

        // All 128 combinations of ends passed as well, but take two minutes.
        [Test]
        public void AnyThreeSlidersAtTheirEndsCanBeFlown([ValueSource(nameof(Models))] FlightModel model)
        {
            foreach (var corner in CornersOfAnyThree)
            {
                using var world = new FlightWorld(inTestRoom: true, model: model);
                var room = FlightModelTests.InnerSpace(world.Room);
                world.Step(new ShipInput(default, settings: Corner(model, corner)));
                for (var tick = 0; tick < FlightWorld.Ticks(8f); tick++)
                {
                    world.Step(Manoeuvre(tick));
                    AssertInside(world, room, $"Corner {corner}, tick {tick}.");
                }

                if (!world.Ship.EnginesOn)
                    world.Step(Toggle);
                world.Throw(room.center, Quaternion.Euler(-80f, 0f, 0f), Vector3.zero);
                world.Run(Push, 1f);
                Assert.That(world.Ship.Velocity.y, Is.GreaterThan(25f), $"Corner {corner} cannot climb.");

                var leastTurning = float.PositiveInfinity;
                world.Run(ShipInput.None, 6f, () =>
                {
                    AssertInside(world, room, $"Corner {corner}, released.");
                    leastTurning = Mathf.Min(leastTurning, world.Ship.AngularVelocity.magnitude);
                });
                Assert.That(leastTurning, Is.LessThan(0.05f), $"Corner {corner} never stops turning.");
            }
        }

        /// <summary>The fastest that the sliders allow, with and without the speed limit.</summary>
        [Test]
        public void NobodyLeavesTheRoomAtTheHighestSpeed(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(FewDirections))] Vector3 direction,
            [Values] bool limited, [Values(0f, 0.15f)] float yaw)
        {
            using var world = new FlightWorld(Quaternion.LookRotation(direction), inTestRoom: true, model: model);
            var room = FlightModelTests.InnerSpace(world.Room);
            world.Step(new ShipInput(default, toggleSpeedLimit: !limited, settings: Corner(model, ~0)));
            var highest = 0f;
            for (var tick = 0; tick < FlightWorld.Ticks(10f); tick++)
            {
                world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), yaw, dash: true));
                AssertInside(world, room, $"Tick {tick}.");
                highest = Mathf.Max(highest, world.Ship.Velocity.magnitude);
            }
            TestContext.WriteLine($"Highest speed {highest:0} m/s");
            Assert.That(highest, Is.GreaterThan(200f));
            if (limited)
                Assert.That(highest, Is.LessThanOrEqualTo(world.Simulation.Tuning.SpeedLimit + SpeedTolerance));
        }

        [Test]
        public void SpeedLimitFollowsAStrongerDashAndComesBack([ValueSource(nameof(Models))] FlightModel model)
        {
            var limit = FlightWorld.Tuning.SpeedLimit;
            using var world = Flying(model, FlightSetting.DashSpeed, 220f);
            Assert.That(world.Simulation.Tuning.SpeedLimit, Is.EqualTo(300f));
            world.Run(Push, 2f);
            world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), dash: true));
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(300f).Within(1f), "The limit cut the Dash.");

            // It must not stop the Ship at once when it comes back.
            var speed = world.Ship.Velocity.magnitude;
            world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), settings: FlightSettings.None));
            Assert.That(world.Simulation.Tuning.SpeedLimit, Is.EqualTo(limit));
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(speed).Within(3f));
            world.Run(Push, 3f);
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThanOrEqualTo(limit + SpeedTolerance));
        }

        [Test]
        public void MovingASliderNeverMovesTheShip(
            [ValueSource(nameof(Sliders))] (FlightModel model, FlightSetting setting) moved, [Values] bool enginesOn)
        {
            var (model, setting) = moved;
            var slider = FlightSliders.Of(model, setting);
            using var world = new FlightWorld(model: model);
            var steering = new ShipInput(new Numerics.Vector3(0f, 0f, 1f), 0.5f, 0.2f);
            world.Run(steering, 1f);
            world.Step(new ShipInput(new Numerics.Vector3(1f, 0f, 1f), dash: true));
            if (!enginesOn)
                world.Step(Toggle);

            for (var move = 0; move < 6; move++)
            {
                var value = move % 2 == 0 ? slider.Most : slider.Least;
                var (position, velocity) = (world.Ship.Position, world.Ship.Velocity);
                var turning = world.Ship.AngularVelocity;
                world.Step(new ShipInput(
                    steering.Move, steering.Yaw, steering.Pitch,
                    settings: FlightSettings.None.With(model, setting, value)));
                // One tick of the strongest forces and no more.
                Assert.That(Vector3.Distance(world.Ship.Velocity, velocity), Is.LessThan(12f));
                Assert.That(Vector3.Distance(world.Ship.Position, position + velocity * TickSeconds), Is.LessThan(0.12f));
                Assert.That(Vector3.Distance(world.Ship.AngularVelocity, turning), Is.LessThan(2.5f));
                world.Run(steering, 0.1f);
            }
        }

        [Test]
        public void LowerCruiseSpeedSlowsDownEvenAShipThatPushes([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            world.Run(Push, 3f);
            world.Step(new ShipInput(Push.Move, settings: FlightSettings.None.With(model, FlightSetting.CruiseSpeed, 50f)));
            var speed = world.Ship.Velocity.magnitude;
            world.Run(Push, 1f, () =>
            {
                // The brakes of the flight model do it, and Hover has the strongest.
                Assert.That(speed - world.Ship.Velocity.magnitude, Is.InRange(-SpeedTolerance, 2f), "It jumped.");
                speed = world.Ship.Velocity.magnitude;
            });
            Assert.That(speed, Is.EqualTo(50f).Within(0.5f));

            // A Dash still stays, as before.
            world.Step(new ShipInput(Push.Move, dash: true));
            var peak = world.Ship.Velocity.magnitude;
            Assert.That(peak, Is.EqualTo(50f + FlightWorld.Tuning.Dash.Speed).Within(1f));
            world.Run(Push, 2f);
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(peak * 0.95f));
        }

        /// <summary>What is left of a Dash then is as fast as cruising was, and must not count as its speed.</summary>
        [Test]
        public void LowerCruiseSpeedAlsoCountsAfterADashThatIsOver([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            world.Run(Push, 2f);
            world.Step(new ShipInput(Push.Move, dash: true));
            // Letting go, and pushing again as soon as it is only cruising.
            for (var tick = 0; world.Ship.Velocity.magnitude > 80f; tick++)
            {
                Assert.That(tick, Is.LessThan(FlightWorld.Ticks(10f)), "The Dash never ends.");
                world.Step(ShipInput.None);
            }
            world.Run(Push, 0.5f);
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThanOrEqualTo(79f));
            world.Step(new ShipInput(Push.Move, settings: FlightSettings.None.With(model, FlightSetting.CruiseSpeed, 50f)));
            world.Run(Push, 1.5f);
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(50f).Within(0.5f));
        }

        [Test]
        public void LowerCruiseSpeedTakesNoMoreThanItsPartFromADash([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            world.Run(Push, 2f);
            world.Step(new ShipInput(Push.Move, dash: true));
            var peak = world.Ship.Velocity.magnitude;
            world.Step(new ShipInput(Push.Move, settings: FlightSettings.None.With(model, FlightSetting.CruiseSpeed, 60f)));
            world.Run(Push, 1f);
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(peak - 20f).Within(3f));
        }

        [Test]
        public void CruiseSpeedUpAndBackTakesNothingFromADash([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            var peak = PeakOfADash(world);
            foreach (var cruise in new[] { 150f, 80f, 120f, 80f })
            {
                world.Step(new ShipInput(
                    Push.Move, settings: FlightSettings.None.With(model, FlightSetting.CruiseSpeed, cruise)));
                world.Run(Push, 0.1f);
            }
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(peak * 0.97f));

            // Below the speed where the Dash began it costs its part, but only once.
            foreach (var cruise in new[] { 60f, 80f, 60f })
            {
                world.Step(new ShipInput(
                    Push.Move, settings: FlightSettings.None.With(model, FlightSetting.CruiseSpeed, cruise)));
                world.Run(Push, 0.3f);
            }
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(peak - 20f).Within(5f));
        }

        [Test]
        public void ModelsWithOtherCruiseSpeedsTakeNothingFromADash()
        {
            using var world = new FlightWorld(model: FlightModel.GripDrift);
            world.Step(new ShipInput(
                default, settings: FlightSettings.None.With(FlightModel.Hover, FlightSetting.CruiseSpeed, 150f)));
            var peak = PeakOfADash(world);
            for (var change = 0; change < 2 * FlightModels.Offered.Count; change++)
            {
                world.Step(new ShipInput(Push.Move, nextModel: true));
                world.Run(Push, 0.05f);
            }
            Assert.That(world.Simulation.Model, Is.EqualTo(FlightModel.GripDrift));
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(peak * 0.95f));
        }

        [Test]
        public void CruisingFasterAfterADashIsNotItsSpeed([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            PeakOfADash(world);
            world.Step(new ShipInput(
                default, settings: FlightSettings.None.With(model, FlightSetting.CruiseSpeed, 150f)));
            for (var tick = 0; world.Ship.Velocity.magnitude > 150f; tick++)
            {
                Assert.That(tick, Is.LessThan(FlightWorld.Ticks(10f)), "The Dash never ends.");
                world.Step(ShipInput.None);
            }
            world.Run(Push, 0.5f);
            world.Step(new ShipInput(Push.Move, settings: FlightSettings.None));
            world.Run(Push, 2f);
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(80f).Within(0.5f));
        }

        /// <summary>A stronger turn must not become a brake.</summary>
        [Test]
        public void FullTurnKeepsTheSpeedOfGripDriftAtAnySensitivity(
            [Values(80f, 110f, 150f)] float cruise, [Values(50f, 100f, 125f, 150f, 175f, 200f)] float percent)
        {
            using var world = Cruising(FlightModel.GripDrift, cruise, percent);
            world.Run(new ShipInput(Push.Move, 1f), 4f);
            TestContext.WriteLine($"{world.Ship.Velocity.magnitude:0.0} m/s");
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(cruise * 0.95f));
        }

        /// <summary>
        /// It may slide further than GripDrift, but a player who pushes and turns goes on. The nose must never
        /// overtake the movement so far that the thrust brakes. A mouse, unlike a stick, turns fully around both axes
        /// at once. That is too much for a weak thrust or a high cruise speed, and only 70 m/s are sure to stay.
        /// </summary>
        [Test]
        public void FullTurnKeepsTheSpeedOfRocketAtAnySensitivity(
            [ValueSource(nameof(FullTurns))] Vector2 turn, [Values(50f, 80f, 110f, 150f)] float cruise,
            [Values(130f, 170f)] float acceleration)
        {
            var least = turn == FullTurnOfAMouse ? Mathf.Min(cruise * 0.9f, 70f) : cruise * 0.9f;
            foreach (var percent in new[] { 50f, 100f, 125f, 150f, 175f, 200f })
            {
                using var world = Cruising(FlightModel.Rocket, cruise, percent, acceleration);
                var slowest = float.PositiveInfinity;
                world.Run(new ShipInput(Push.Move, turn.x, turn.y), 6f,
                    () => slowest = Mathf.Min(slowest, world.Ship.Velocity.magnitude));
                TestContext.WriteLine($"{percent} %: {slowest:0} m/s");
                Assert.That(slowest, Is.GreaterThan(least), $"{percent} %");
            }
        }

        /// <summary>Its nose does not turn, so a slider for turns has nothing to say about it.</summary>
        [Test]
        public void DashToTheSideIsTheSameAtAnyTurnSensitivity(
            [ValueSource(nameof(Models))] FlightModel model, [Values(50f, 80f, 110f, 150f)] float cruise)
        {
            var original = After(100f);
            foreach (var percent in new[] { 50f, 125f, 150f, 175f, 200f })
            {
                var (aside, speed) = After(percent);
                TestContext.WriteLine($"{percent} %: {aside:0.0} m of {original.Aside:0.0}, {speed:0} m/s of {original.Speed:0}");
                Assert.That(aside, Is.EqualTo(original.Aside).Within(5f).Percent);
                Assert.That(speed, Is.EqualTo(original.Speed).Within(5f).Percent);
            }

            (float Aside, float Speed) After(float percent)
            {
                using var world = Cruising(model, cruise, percent);
                var start = world.Ship.Position.x;
                // The key would turn the nose of GripDrift as well.
                var yaw = model == FlightModel.GripDrift ? -1f : 0f;
                world.Step(new ShipInput(new Numerics.Vector3(1f, 0f, 0f), yaw, dash: true));
                world.Run(Push, 1f);
                return (world.Ship.Position.x - start, world.Ship.Velocity.magnitude);
            }
        }

        /// <summary>In the same time the movement turns further, most of all in Rocket, where it follows late.</summary>
        [Test]
        public void FasterTurnDoesNotUseUpADash(
            [ValueSource(nameof(Models))] FlightModel model, [Values(50f, 80f, 110f, 150f)] float cruise)
        {
            var original = After(100f);
            foreach (var percent in new[] { 125f, 150f, 175f, 200f })
            {
                var speed = After(percent);
                TestContext.WriteLine($"{percent} %: {speed:0} m/s of {original:0}");
                Assert.That(speed, Is.GreaterThan(original * (model == FlightModel.Rocket ? 0.8f : 0.85f)));
            }

            float After(float percent)
            {
                using var world = Cruising(model, cruise, percent);
                world.Step(new ShipInput(Push.Move, dash: true));
                world.Run(new ShipInput(Push.Move, 1f), 1f);
                return world.Ship.Velocity.magnitude;
            }
        }

        /// <summary>The slider only changes what the stick could not ask for before.</summary>
        [Test]
        public void GripDriftTurnsLikeTheOriginalWithLessOfTheStick([Values(125f, 150f, 200f)] float percent)
        {
            using var usual = Cruising(FlightModel.GripDrift, 80f, 100f);
            using var world = Cruising(FlightModel.GripDrift, 80f, percent);
            usual.Step(new ShipInput(Push.Move, dash: true));
            world.Step(new ShipInput(Push.Move, dash: true));
            usual.Run(new ShipInput(Push.Move, 1f), 2f);
            world.Run(new ShipInput(Push.Move, 100f / percent), 2f);
            Assert.That(Vector3.Distance(world.Ship.Position, usual.Ship.Position), Is.LessThan(0.5f));
        }

        [Test]
        public void WeakGravityLeavesTheSpeedLimitItsBrake([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = Flying(model, FlightSetting.Gravity, 10f);
            world.Step(Toggle);
            world.Throw(Vector3.zero, Quaternion.identity, Vector3.forward * 400f);
            world.Run(ShipInput.None, 2f);
            Assert.That(world.Ship.Velocity.magnitude,
                Is.EqualTo(400f - 2f * FlightWorld.Tuning.Flight.Gravity).Within(1f));
        }

        [Test]
        public void OnlyTheSlidersOfSpeedRaiseTheSpeedLimit(
            [ValueSource(nameof(Sliders))] (FlightModel model, FlightSetting setting) moved)
        {
            var (model, setting) = moved;
            var tuning = FlightWorld.TuningWith(changed => changed.SpeedLimit = 100f);
            FlightSettings.None.With(model, setting, float.MaxValue).ApplyTo(tuning, model);
            Assert.That(tuning.SpeedLimit, Is.EqualTo(setting switch
            {
                FlightSetting.DashSpeed => 80f + 220f,
                FlightSetting.CruiseSpeed => 150f + 135f,
                _ => 100f,
            }));
        }

        [Test]
        public void SpeedOfAStrongerDashIsKeptWithAHigherCruiseSpeed([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            var settings = FlightSettings.None.With(model, FlightSetting.CruiseSpeed, 150f).With(model, FlightSetting.DashSpeed, 220f);
            world.Step(new ShipInput(Push.Move, settings: settings));
            world.Run(Push, 5f);
            world.Step(new ShipInput(Push.Move, dash: true));
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(370f).Within(4f));
            world.Run(Push, 2f);
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(350f));
        }

        [Test]
        public void ModelWithALowerCruiseSpeedSlowsDownAShipThatPushes()
        {
            using var world = Flying(FlightModel.Hover, FlightSetting.CruiseSpeed, 150f);
            world.Run(Push, 3f);
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(150f).Within(0.5f));
            world.Step(new ShipInput(Push.Move, chosenModel: FlightModel.GripDrift));
            world.Run(Push, 1.5f);
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(80f).Within(0.5f));
        }

        [Test]
        public void SameRequestsAtTheSameTicksGiveTheSameFlight()
        {
            Assert.That(FlyAndAdjust(200), Is.EqualTo(FlyAndAdjust(200)));
            Assert.That(FlyAndAdjust(200), Is.Not.EqualTo(FlyAndAdjust(201)));
        }

        /// <summary>The ends of the sliders fit the originals of today, but those can change.</summary>
        [Test]
        public void SettingsThatNewOriginalsDoNotAllowAreLeftOut()
        {
            const FlightModel model = FlightModel.GripDrift;
            var tuning = FlightWorld.TuningWith(changed => changed.GripDrift.BestTurnSpeed = 60f);
            using var world = new FlightWorld(tuning: tuning, model: model);
            var fitting = FlightSettings.None
                .With(model, FlightSetting.DashSpeed, 200f).With(model, FlightSetting.Gravity, 20f);
            var tooSlow = FlightSettings.None.With(model, FlightSetting.CruiseSpeed, 50f);
            LogAssert.Expect(LogType.Warning, new Regex("leaves out the CruiseSpeed for GripDrift.*BestTurnSpeed"));
            world.Step(new ShipInput(Push.Move, settings: fitting.With(model, FlightSetting.CruiseSpeed, 50f)));
            Assert.That(world.Simulation.LeftOut, Is.EqualTo(tooSlow));
            fitting.ApplyTo(tuning, model);
            Assert.That(JsonUtility.ToJson(world.Simulation.Tuning), Is.EqualTo(JsonUtility.ToJson(tuning)));
            world.Run(Push, 3f);
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(80f).Within(0.5f));

            // Only the flight model in use counts.
            world.SwitchTo(FlightModel.Hover);
            Assert.That(world.Simulation.LeftOut, Is.EqualTo(FlightSettings.None));
        }

        private static string FlyAndAdjust(int ticksBetween)
        {
            using var world = new FlightWorld(inTestRoom: true);
            var random = new System.Random(5);
            var settings = FlightSettings.None;
            for (var tick = 0; tick < FlightWorld.Ticks(20f); tick++)
            {
                FlightSettings asked = null;
                if (tick % ticksBetween == 0)
                {
                    var model = FlightModels.Offered[random.Next(3)];
                    asked = settings = settings.With(model, (FlightSetting)random.Next(7), random.Next(300));
                }
                var steering = Manoeuvre(tick, asked);
                world.Step(new ShipInput(
                    steering.Move, steering.Yaw, steering.Pitch, steering.ToggleEngines, steering.Dash,
                    nextModel: tick % 500 == 499, stick: steering.Stick, rightTrigger: steering.RightTrigger,
                    leftTrigger: steering.LeftTrigger, settings: asked));
            }
            // "R" keeps every bit, so this compares exact values and not rounded ones.
            return string.Join(" ", world.Ship.Position.ToString("R"), world.Ship.Rotation.ToString("R"),
                world.Ship.Velocity.ToString("R"), world.Ship.AngularVelocity.ToString("R"));
        }

        /// <summary>Flies forward and uses a Dash.</summary>
        private static float PeakOfADash(FlightWorld world)
        {
            world.Run(Push, 2f);
            world.Step(new ShipInput(Push.Move, dash: true));
            return world.Ship.Velocity.magnitude;
        }

        /// <summary>At this cruise speed, flying forward.</summary>
        private static FlightWorld Cruising(
            FlightModel model, float cruise, float turnSensitivity, float acceleration = 0f)
        {
            var world = new FlightWorld(model: model);
            var settings = FlightSettings.None
                .With(model, FlightSetting.CruiseSpeed, cruise)
                .With(model, FlightSetting.TurnSensitivity, turnSensitivity);
            world.Step(new ShipInput(default, settings: acceleration > 0f
                ? settings.With(model, FlightSetting.Acceleration, acceleration) : settings));
            world.Throw(Vector3.zero, Quaternion.identity, Vector3.forward * cruise);
            world.Run(Push, 1f);
            return world;
        }

        /// <summary>At rest, with one slider moved.</summary>
        private static FlightWorld Flying(FlightModel model, FlightSetting setting, float value)
        {
            var world = new FlightWorld(model: model);
            var settings = FlightSettings.None.With(model, setting, value);
            Assert.That(settings.Of(model, setting), Is.EqualTo(value), "The slider cannot be there.");
            world.Step(new ShipInput(default, settings: settings));
            world.Throw(Vector3.zero, Quaternion.identity, Vector3.zero);
            return world;
        }

        private static IEnumerable<(FlightModel, FlightSetting)> Sliders() =>
            from model in Models
            from setting in FlightSliders.All
            where FlightSliders.Of(model, setting) != null
            select (model, setting);

        private static IEnumerable<int> Corners => Enumerable.Range(0, 1 << FlightSliders.All.Count);

        /// <summary>16 of them, where any three sliders have all the 8 combinations of their ends.</summary>
        private static IEnumerable<int> CornersOfAnyThree => Enumerable.Range(0, 16).Select(free =>
        {
            var (a, b, c, d) = (free & 1, free >> 1 & 1, free >> 2 & 1, free >> 3 & 1);
            return free | (a ^ b ^ c) << 4 | (b ^ c ^ d) << 5 | (a ^ c ^ d) << 6;
        });

        /// <summary>Every slider at one of its ends: at the most for each bit that is set, else at the least.</summary>
        private static FlightSettings Corner(FlightModel model, int most)
        {
            var settings = FlightSettings.None;
            foreach (var setting in FlightSliders.All)
            {
                if (FlightSliders.Of(model, setting) is FlightSlider slider)
                    settings = settings.With(model, setting, (most >> (int)setting & 1) == 1 ? slider.Most : slider.Least);
            }
            return settings;
        }

        /// <summary>Uses every control, with Dashes and Engine cuts.</summary>
        private static ShipInput Manoeuvre(int tick, FlightSettings settings = null)
        {
            var steering = FlightModelTests.Manoeuvre(tick, tick % 156 == 155, tick % 60 == 30);
            return new ShipInput(
                steering.Move, steering.Yaw, steering.Pitch, steering.ToggleEngines, steering.Dash,
                stick: steering.Stick, rightTrigger: steering.RightTrigger, leftTrigger: steering.LeftTrigger,
                settings: settings);
        }

        private static void AssertInside(FlightWorld world, Bounds room, string when)
        {
            // A comparison with a value that is not a number is never true.
            if (!room.Contains(world.Ship.Position) || !(world.Ship.AngularVelocity.sqrMagnitude < 1e6f)
                || !(world.Ship.Velocity.sqrMagnitude < 1e8f))
            {
                Assert.Fail($"{when} {world.Ship.Position} {world.Ship.Velocity} {world.Ship.AngularVelocity}");
            }
        }

        private static IEnumerable<Vector3> FewDirections() => HoverFlightTests.FewDirections();
    }
}
