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
        private const float WallTolerance = 0.5f;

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

        // The brake of Rocket is weak, and pushing back in Actuel is what always turned a Dash around.
        [TestCase(FlightModel.Hover, 0.75f)]
        [TestCase(FlightModel.Rocket, 0.9f)]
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

        [Test]
        public void GentleSteeringIsNearlyFreeAndHardTurningIsNot(
            [ValueSource(nameof(Models))] FlightModel model, [Values(-1f, 1f)] float side)
        {
            Assert.That(ExtraSpeedLeft(0.1f), Is.GreaterThan(0.95f));
            Assert.That(ExtraSpeedLeft(1f), Is.LessThan(0.6f));

            // The share of the speed above the maximum that is left after a second and a half of steering.
            float ExtraSpeedLeft(float stick)
            {
                using var world = AfterADash(model);
                var peak = world.Ship.Velocity.magnitude;
                world.Run(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), stick * side), stick < 1f ? 1f : 1.5f);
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
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Directions))] Vector3 direction,
            [Values(0.05f, 0.3f)] float yaw)
        {
            using var world = new FlightWorld(Quaternion.LookRotation(direction), inTestRoom: true, model: model);
            world.Run(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), yaw), 20f, () =>
                Assert.That(world.Ship.Velocity.magnitude, Is.LessThanOrEqualTo(MaxSpeed(model) + WallTolerance)));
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
                    expected = MaxSpeed(model) + DashSpeed - tuning.Rocket.OverspeedFade * seconds;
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

        [Test]
        public void KeptSpeedNeverStopsAFallSooner(
            [ValueSource(nameof(Models))] FlightModel model, [Values(-60f, 0f, 60f)] float noseUp, [Values] bool pushes)
        {
            using var keeping = Fall(1f);
            using var fading = Fall(0f);
            var relight = new ShipInput(new Numerics.Vector3(0f, 0f, pushes ? 1f : 0f), toggleEngines: true);
            foreach (var world in new[] { keeping, fading })
                world.Step(relight);
            for (var ticks = FlightWorld.Ticks(3f); ticks > 0 && fading.Ship.Velocity.y < 0f; ticks--)
            {
                Assert.That(keeping.Ship.Velocity.y, Is.LessThanOrEqualTo(fading.Ship.Velocity.y + SpeedTolerance));
                foreach (var world in new[] { keeping, fading })
                    world.Step(relight.WithoutPresses());
            }

            FlightWorld Fall(float kept)
            {
                var world = new FlightWorld(Quaternion.Euler(-noseUp, 0f, 0f), tuning: Keeping(kept), model: model);
                world.Step(Toggle);
                world.Run(ShipInput.None, 3f);
                return world;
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
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Directions))] Vector3 direction,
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
    }
}
