using System;
using System.Collections.Generic;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    /// <summary>
    /// What Al asked for after flying: a Dash whose speed stays, as in Rocket League, and that a player loses
    /// by flying badly and not by waiting. The times are what makes it a skill, so change them only if Al
    /// tunes it on purpose.
    /// </summary>
    public sealed class KeptSpeedTests
    {
        private const float SpeedTolerance = 0.01f;

        /// <summary>A Ship that bumps along a wall is a little too fast for a tick, whatever is kept.</summary>
        private const float WallTolerance = 1f;

        private static readonly ShipInput Push = new ShipInput(new Numerics.Vector3(0f, 0f, 1f));
        private static readonly ShipInput Toggle = new ShipInput(default, toggleEngines: true);

        private static float DashSpeed => FlightWorld.Tuning.Dash.Speed;

        private static IEnumerable<FlightModel> Models => FlightModels.Offered;

        private static float MaxSpeed(FlightModel model) => FlightModels.Of(model).Tuning(FlightWorld.Tuning).MaxSpeed;

        [Test]
        public void SpeedOfADashStaysForAsLongAsThePlayerPushes([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = AfterADash(model);
            var peak = world.Ship.Velocity.magnitude;
            Assert.That(peak, Is.EqualTo(MaxSpeed(model) + DashSpeed).Within(1f), "The speed limit must not cut it.");
            world.Run(Push, 5f, () =>
                Assert.That(world.Ship.Velocity.magnitude, Is.LessThanOrEqualTo(peak + SpeedTolerance), "Thrust added to it."));
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(peak * 0.95f));
        }

        [Test]
        public void ActuelKeepsADashInAnyDirection([ValueSource(nameof(Directions))] Vector3 direction)
        {
            using var world = new FlightWorld();
            world.Step(new ShipInput(direction.ToNumerics(), dash: true));
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(DashSpeed).Within(SpeedTolerance));
            world.Run(new ShipInput(direction.ToNumerics()), 5f);
            Assert.That(Vector3.Distance(world.Ship.Velocity, direction * DashSpeed), Is.LessThan(0.1f));
        }

        [Test]
        public void SidewaysDashOfGripAndDriftKeepsPartOfItsSpeed()
        {
            using var world = new FlightWorld(model: FlightModel.GripDrift);
            world.Run(Push, 2f);
            world.Step(new ShipInput(new Numerics.Vector3(1f, 0f, 0f), dash: true));
            world.Run(Push, 3f);
            Assert.That(world.Ship.Velocity.magnitude, Is.InRange(95f, 125f));
        }

        [Test]
        public void LettingGoBringsTheShipBackToItsMaximumSpeedInAboutASecondAndAHalf(
            [ValueSource(nameof(Models))] FlightModel model) =>
            Assert.That(SecondsToLose(model, ShipInput.None), Is.InRange(1.3f, 1.6f));

        // Pushing back in Actuel is what always turned a Dash around.
        [TestCase(FlightModel.Hover, 0.75f)]
        [TestCase(FlightModel.Rocket, 0.65f)]
        [TestCase(FlightModel.GripDrift, 0.3f)]
        public void PushingBackLosesItSooner(FlightModel model, float most) =>
            Assert.That(SecondsToLose(model, new ShipInput(new Numerics.Vector3(0f, 0f, -1f))), Is.InRange(0.1f, most));

        [Test]
        public void DriftLosesItLikeLettingGoEvenWithThrust([Values(0f, 1f)] float thrust) =>
            Assert.That(SecondsToLose(FlightModel.GripDrift, new ShipInput(default, rightTrigger: thrust, leftTrigger: 0.4f)),
                Is.InRange(1.3f, 1.6f));

        [Test]
        public void PartlyPushedStickLosesPartOfIt([ValueSource(nameof(Models))] FlightModel model)
        {
            var half = SecondsToLose(model, new ShipInput(new Numerics.Vector3(0f, 0f, 0.5f), rightTrigger: 0.5f));
            Assert.That(half, Is.InRange(2.4f, 3.4f));
        }

        // The other two follow their nose late, so a turn costs them more than Grip + Drift.
        [TestCase(FlightModel.Hover, 0.9f, 0.05f)]
        [TestCase(FlightModel.Rocket, 0.93f, 0.15f)]
        [TestCase(FlightModel.GripDrift, 0.98f, 0.6f)]
        public void GentleSteeringIsNearlyFreeAndHardTurningIsNot(FlightModel model, float leastGentle, float mostHard)
        {
            foreach (var side in new[] { -1f, 1f })
            {
                Assert.That(ExtraSpeedLeft(0.1f * side), Is.GreaterThan(leastGentle));
                Assert.That(ExtraSpeedLeft(side), Is.LessThan(mostHard));
            }

            // The share of the speed above the maximum that is left after a second and a half of steering.
            float ExtraSpeedLeft(float stick)
            {
                using var world = AfterADash(model);
                var peak = world.Ship.Velocity.magnitude;
                world.Run(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), stick), 1.5f);
                return (world.Ship.Velocity.magnitude - MaxSpeed(model)) / (peak - MaxSpeed(model));
            }
        }

        [Test]
        public void WallTakesTheSpeedForGood([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = new FlightWorld(inTestRoom: true, model: model);
            world.Run(Push, 0.5f);
            world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), dash: true));
            var peak = world.Ship.Velocity.magnitude;
            var speed = peak;
            var hit = false;
            for (var ticks = FlightWorld.Ticks(5f); ticks > 0 && !hit; ticks--)
            {
                speed = world.Ship.Velocity.magnitude;
                world.Step(Push);
                hit = world.Ship.Velocity.magnitude < MaxSpeed(model);
            }
            Assert.That(hit, "It never hit the wall.");
            Assert.That(speed, Is.GreaterThan(peak * 0.95f), "It was lost before the wall.");
            world.Run(Push, 3f, () =>
                Assert.That(world.Ship.Velocity.magnitude, Is.LessThanOrEqualTo(MaxSpeed(model) + WallTolerance)));
        }

        /// <summary>What a wall gives a Ship must not add up now that speed is kept.</summary>
        [Test]
        public void PushingAlongWallsNeverAddsSpeed(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(FewDirections))] Vector3 direction,
            [Values(0.05f, 0.3f)] float yaw, [Values] bool dashes)
        {
            using var world = new FlightWorld(Quaternion.LookRotation(direction), inTestRoom: true, model: model);
            world.Throw(world.Ship.Position, world.Ship.Rotation, direction * MaxSpeed(model));
            world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), dash: dashes));
            var least = world.Ship.Velocity.magnitude;
            Assert.That(least, Is.EqualTo(MaxSpeed(model) + (dashes ? DashSpeed : 0f)).Within(1f));
            world.Run(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), yaw), 20f, () =>
            {
                var speed = world.Ship.Velocity.magnitude;
                Assert.That(speed, Is.LessThanOrEqualTo(Mathf.Max(MaxSpeed(model), least) + WallTolerance));
                least = Mathf.Min(least, speed);
            });
        }

        [Test]
        public void CutShipKeepsItAndARelitOneGoesOn([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = AfterADash(model);
            var level = world.Ship.Velocity.z;
            world.Step(Toggle);
            world.Run(ShipInput.None, 0.5f);
            Assert.That(world.Ship.Velocity.z, Is.EqualTo(level).Within(SpeedTolerance));
            world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), toggleEngines: true));
            world.Run(Push, 2f);
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(level * 0.93f));
        }

        /// <summary>From before the speed was kept: only these fades worked on a Dash, whatever the player did.</summary>
        [Test]
        public void SpeedFadesAsBeforeWhenNoneIsKept([ValueSource(nameof(Models))] FlightModel model, [Values] bool pushes)
        {
            var tuning = Keeping(0f);
            using var world = AfterADash(model, tuning);
            for (var ticks = 1; ticks < FlightWorld.Ticks(1f); ticks++)
            {
                world.Step(pushes ? Push : ShipInput.None);
                var seconds = ticks * world.Simulation.TickSeconds;
                var expected = MaxSpeed(model) + DashSpeed - tuning.Flight.DashFade * seconds;
                if (model == FlightModel.Rocket)
                    expected = (MaxSpeed(model) + DashSpeed) * Mathf.Exp(-seconds / tuning.Rocket.CoastSeconds);
                if (model == FlightModel.GripDrift)
                {
                    // It coasts as well, and so loses a share of its speed on top.
                    var (fade, coast) = (tuning.GripDrift.OverspeedFade, tuning.GripDrift.CoastSeconds);
                    expected = (MaxSpeed(model) + DashSpeed + fade * coast) * Mathf.Exp(-seconds / coast) - fade * coast;
                }
                if (expected > MaxSpeed(model) + 5f)
                    Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(expected).Within(4f), $"After {seconds} s.");
            }
            if (pushes)
                Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(MaxSpeed(model) * 1.25f));
        }

        [Test]
        public void TheMoreIsKeptTheMoreStays([ValueSource(nameof(Models))] FlightModel model)
        {
            var before = 0f;
            foreach (var kept in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
            {
                using var world = AfterADash(model, Keeping(kept));
                world.Run(Push, 0.6f);
                Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(before + 5f), $"{kept} kept.");
                before = world.Ship.Velocity.magnitude;
            }
        }

        [Test]
        public void FlightWithoutADashIsTheSameWhateverIsKept([ValueSource(nameof(Models))] FlightModel model)
        {
            using var keeping = new FlightWorld(model: model);
            using var fading = new FlightWorld(model: model, tuning: Keeping(0f));
            for (var tick = 0; tick < FlightWorld.Ticks(20f); tick++)
            {
                keeping.Step(FlightModelTests.Manoeuvre(tick));
                fading.Step(FlightModelTests.Manoeuvre(tick));
                Assert.That(keeping.Ship.Velocity, Is.EqualTo(fading.Ship.Velocity), $"Tick {tick}.");
                Assert.That(keeping.Ship.Rotation, Is.EqualTo(fading.Ship.Rotation), $"Tick {tick}.");
            }
        }

        /// <summary>Only the speed of a Dash is kept. A fall is stopped as it was before there was any.</summary>
        [Test]
        public void FallsAreTheSameWhateverIsKept(
            [ValueSource(nameof(Models))] FlightModel model, [Values(-60f, 0f, 60f)] float noseUp, [Values] bool pushes)
        {
            using var keeping = new FlightWorld(Quaternion.Euler(-noseUp, 0f, 0f), model: model);
            using var fading = new FlightWorld(Quaternion.Euler(-noseUp, 0f, 0f), tuning: Keeping(0f), model: model);
            foreach (var seconds in new[] { 0.5f, 3f, 2f })
            {
                Both(Toggle, ShipInput.None, seconds);
                Both(new ShipInput(new Numerics.Vector3(0f, 0f, pushes ? 1f : 0f), toggleEngines: true),
                    pushes ? Push : ShipInput.None, 1.5f);
            }

            void Both(ShipInput first, ShipInput then, float seconds)
            {
                for (var tick = 0; tick < FlightWorld.Ticks(seconds); tick++)
                {
                    keeping.Step(tick == 0 ? first : then);
                    fading.Step(tick == 0 ? first : then);
                    Assert.That(keeping.Ship.Velocity, Is.EqualTo(fading.Ship.Velocity), $"Tick {tick}.");
                }
                Assert.That(keeping.Ship.Position, Is.EqualTo(fading.Ship.Position));
            }
        }

        [Test]
        public void SpentDashKeepsNothingOfALaterFall([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = AfterADash(model);
            world.Run(ShipInput.None, 2f);
            world.Run(Push, 1f);
            world.Step(Toggle);
            world.Run(ShipInput.None, 3f);
            world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), toggleEngines: true));
            world.Run(Push, 1.5f);
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(MaxSpeed(model) + 1f));
        }

        [Test]
        public void DashOutOfAFallKeepsNoMoreThanAnyOther([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = new FlightWorld(model: model, tuning: FlightModelTests.Unlimited());
            world.Run(Push, 2f);
            world.Step(Toggle);
            world.Run(ShipInput.None, 3f);
            world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), dash: true));
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(MaxSpeed(model) + DashSpeed + 20f));
            world.Run(Push, 2f);
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(MaxSpeed(model) + DashSpeed + 1f));
        }

        /// <summary>
        /// The fade of a Dash also slowed the fall after it, so a Ship that keeps its Dash falls a little further.
        /// </summary>
        [TestCase(FlightModel.Hover, 1f)]
        [TestCase(FlightModel.Rocket, 1f)]
        [TestCase(FlightModel.GripDrift, 10f)]
        public void KeptDashNeverStopsAFallSoonerAndLittleLater(FlightModel model, float mostExtraHeight)
        {
            using var keeping = AfterADash(model);
            using var fading = AfterADash(model, Keeping(0f));
            foreach (var world in new[] { keeping, fading })
            {
                world.Step(Toggle);
                world.Run(ShipInput.None, 2f);
                world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), toggleEngines: true));
            }
            var before = fading.Ship.Position.y - keeping.Ship.Position.y;
            for (var ticks = FlightWorld.Ticks(1.5f); ticks > 0 && keeping.Ship.Velocity.y < 0f; ticks--)
            {
                keeping.Step(Push);
                fading.Step(Push);
                Assert.That(keeping.Ship.Velocity.y, Is.LessThanOrEqualTo(Mathf.Max(0f, fading.Ship.Velocity.y) + SpeedTolerance));
            }
            Assert.That(fading.Ship.Position.y - keeping.Ship.Position.y - before, Is.LessThan(mostExtraHeight));
        }

        [Test]
        public void AnotherFlightModelKeepsItToo()
        {
            using var world = AfterADash(FlightModel.GripDrift);
            foreach (var model in new[] { FlightModel.Rocket, FlightModel.Hover, FlightModel.GripDrift })
            {
                world.SwitchTo(model);
                world.Run(Push, 1f);
                Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan((MaxSpeed(model) + DashSpeed) * 0.95f), $"{model}.");
            }
        }

        [Test]
        public void DashesInARowReachTheLimitAndNeverPassIt([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            for (var tick = 0; tick < FlightWorld.Ticks(12f); tick++)
            {
                world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), dash: true));
                Assert.That(world.Ship.Velocity.magnitude, Is.LessThanOrEqualTo(FlightWorld.Tuning.SpeedLimit + SpeedTolerance));
            }
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(FlightWorld.Tuning.SpeedLimit * 0.95f));
        }

        /// <summary>Without the limit, each Dash adds to the speed that the last one left.</summary>
        [Test]
        public void KeptSpeedNeverGoesThroughTheRoom(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(FewDirections))] Vector3 direction,
            [Values] bool limited, [Values(0f, 0.15f)] float yaw)
        {
            using var world = new FlightWorld(Quaternion.LookRotation(direction), inTestRoom: true, model: model);
            var room = FlightModelTests.InnerSpace(world.Room);
            if (!limited)
                world.Step(new ShipInput(default, toggleSpeedLimit: true));
            for (var tick = 0; tick < FlightWorld.Ticks(15f); tick++)
            {
                world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), yaw, dash: true));
                Assert.That(room.Contains(world.Ship.Position), $"It left the room at tick {tick}: {world.Ship.Position}.");
            }
        }

        /// <summary>
        /// In a dive, thrust and a fall that is not over yet give no more than the top speed. A Dash is not thrust.
        /// </summary>
        [Test]
        public void DashOutOfAFallStaysWhenTheNoseOfRocketGoesDown([Values(30f, 60f)] float noseDown)
        {
            using var world = new FlightWorld(model: FlightModel.Rocket);
            world.Step(Toggle);
            world.Throw(Vector3.zero, Quaternion.identity, new Vector3(0f, -120f, MaxSpeed(FlightModel.Rocket)));
            world.Step(new ShipInput(Push.Move, dash: true));
            var seconds = noseDown / FlightWorld.Tuning.Rocket.PitchSpeed;
            world.Run(new ShipInput(Push.Move, pitch: -1f), seconds, AssertSupersonic);
            world.Run(Push, 3f - seconds, AssertSupersonic);
            TestContext.WriteLine($"{world.Ship.Velocity.magnitude:0.0} m/s");
            Assert.That(Vector3.Angle(world.Ship.Rotation * Vector3.forward, Vector3.down), Is.EqualTo(90f - noseDown).Within(5f));
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(160f));

            void AssertSupersonic() => Assert.That(world.Simulation.IsSupersonic(0), $"{world.Ship.Velocity.magnitude} m/s.");
        }

        /// <summary>Pushing on at full speed, right after a Dash forward.</summary>
        private static FlightWorld AfterADash(FlightModel model, GameTuningData tuning = null)
        {
            var world = new FlightWorld(model: model, tuning: tuning);
            world.Run(Push, 2f);
            world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), dash: true));
            return world;
        }

        private static float SecondsToLose(FlightModel model, ShipInput input)
        {
            using var world = AfterADash(model);
            var ticks = 0;
            for (; ticks < FlightWorld.Ticks(10f) && world.Ship.Velocity.magnitude > MaxSpeed(model) * 1.01f; ticks++)
                world.Step(input);
            return ticks * world.Simulation.TickSeconds;
        }

        internal static GameTuningData Keeping(float share) => FlightWorld.TuningWith(tuning =>
            tuning.Flight.DashKept = tuning.Rocket.DashKept = tuning.GripDrift.DashKept = share);

        private static IEnumerable<Vector3> Directions() => HoverFlightTests.Directions();

        private static IEnumerable<Vector3> FewDirections() => HoverFlightTests.FewDirections();
    }
}
