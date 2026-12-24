using System.Text.RegularExpressions;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    public sealed class GameTuningTests
    {
        private GameTuning asset;

        // A copy, so that a failing test never leaves the game's own values changed.
        [SetUp]
        public void Copy() => asset = Object.Instantiate(FlightWorld.Load<GameTuning>("Tuning/GameTuning.asset"));

        [TearDown]
        public void Destroy() => Object.DestroyImmediate(asset);

        [Test]
        public void GamesOwnValuesHaveNoProblem() => Assert.That(asset.Values.FindProblem(), Is.Null);

        [TestCase("Flight.MaxSpeed", FlightModel.Hover)]
        [TestCase("SixAxis.GlideSeconds", FlightModel.SixAxis)]
        [TestCase("Rocket.ForwardThrust", FlightModel.Rocket)]
        [TestCase("GripDrift.GripSeconds", FlightModel.GripDrift)]
        public void ChangeInTheInspectorReachesARunningFlight(string field, FlightModel model)
        {
            var values = asset.BeginPlay();
            using var changed = new FlightWorld(tuning: values, model: model);
            using var unchanged = new FlightWorld(model: model);
            var before = new SerializedObject(asset).FindProperty("values." + field).floatValue;
            Type(field, before * 0.8f);
            foreach (var world in new[] { changed, unchanged })
                world.Run(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), 0.5f), 0.5f);
            Assert.That(Vector3.Distance(changed.Ship.Velocity, unchanged.Ship.Velocity), Is.GreaterThan(0.5f));
        }

        [TestCase("Flight.MaxSpeed", FlightModel.Hover)]
        [TestCase("Flight.YawSpeed", FlightModel.Hover)]
        [TestCase("SixAxis.GlideSeconds", FlightModel.SixAxis)]
        [TestCase("Rocket.TurnSeconds", FlightModel.Rocket)]
        [TestCase("GripDrift.CoastSeconds", FlightModel.GripDrift)]
        [TestCase("GripDrift.YawSpeed", FlightModel.GripDrift)]
        [TestCase("Camera.LoopTurnSpeed", FlightModel.Rocket)]
        [TestCase("Camera.LookAtTravelSpeed", FlightModel.GripDrift)]
        public void ValueThatPassesThroughZeroWhileTypedDoesNothing(string field, FlightModel model)
        {
            var values = asset.BeginPlay();
            using var world = new FlightWorld(tuning: values, model: model);
            var flying = new ShipInput(new Numerics.Vector3(1f, 0f, 1f), 0.5f);
            world.Run(flying, 0.5f);
            var good = new SerializedObject(asset).FindProperty("values." + field).floatValue;

            LogAssert.Expect(LogType.Warning, new Regex("keeps the last good tuning.*" + field.Split('.')[1]));
            Type(field, 0f);
            Assert.That(asset.Values.FindProblem(), Is.Not.Null);
            Assert.That(values.FindProblem(), Is.Null);
            world.Run(flying, 0.5f);
            AssertFinite(world.Ship);

            Type(field, good * 0.9f);
            world.Run(flying, 0.5f);
            AssertFinite(world.Ship);
            Assert.That(JsonUtility.ToJson(values), Is.EqualTo(JsonUtility.ToJson(asset.Values)));
        }

        [Test]
        public void RunningGameKeepsItsTickRate()
        {
            var running = FlightWorld.Tuning.TicksPerSecond;
            var values = asset.BeginPlay();
            using var world = new FlightWorld(tuning: values);
            TypeTicksPerSecond(running / 4);
            Type("Flight.MaxSpeed", 50f);
            Assert.That(values.TicksPerSecond, Is.EqualTo(running));
            Assert.That(values.Flight.MaxSpeed, Is.EqualTo(50f), "The other values still change.");

            world.Step(new ShipInput(default, dash: true));
            Assert.That(world.Simulation.DashSecondsLeft(0),
                Is.EqualTo(values.Dash.Cooldown).Within(2f * world.Simulation.TickSeconds));
            Assert.That(asset.BeginPlay().TicksPerSecond, Is.EqualTo(running / 4), "The next start uses the new rate.");
        }

        /// <summary>A player's own values win, and all the others follow the developer.</summary>
        [Test]
        public void ChangeInTheInspectorReachesTheSlidersThatNobodyTouched()
        {
            using var world = new FlightWorld(tuning: asset.BeginPlay());
            var tuning = world.Simulation.Tuning;
            world.Step(new ShipInput(default, settings:
                FlightSettings.None.With(FlightModel.Hover, FlightSetting.CruiseSpeed, 100f)));
            Type("Flight.MaxSpeed", 70f);
            Type("Flight.Gravity", 20f);
            Assert.That(tuning.Flight.Gravity, Is.Not.EqualTo(20f), "Only a tick changes the game.");
            world.Step(ShipInput.None);
            Assert.That(tuning.Flight.Gravity, Is.EqualTo(20f));
            Assert.That(tuning.Flight.MaxSpeed, Is.EqualTo(100f));
            world.Step(new ShipInput(default, settings: FlightSettings.None));
            Assert.That(tuning.Flight.MaxSpeed, Is.EqualTo(70f));
        }

        /// <summary>Whatever rate is typed for the next start, flight must be stable at the running one.</summary>
        [Test]
        public void StabilityIsCheckedAtTheRunningTickRate()
        {
            var values = asset.BeginPlay();
            var good = values.Flight.LevelingResponse;
            TypeTicksPerSecond(1000);
            Type("Flight.TurnAcceleration", 1e6f);
            Type("Flight.TurnResponse", 1000f);
            LogAssert.Expect(LogType.Warning, new Regex("keeps the last good tuning.*LevelingResponse"));
            Type("Flight.LevelingResponse", 100f);
            Assert.That(values.Flight.LevelingResponse, Is.EqualTo(good));
        }

        private void TypeTicksPerSecond(int value)
        {
            var inspector = new SerializedObject(asset);
            inspector.FindProperty("values.TicksPerSecond").intValue = value;
            inspector.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The way the Inspector writes a value.</summary>
        private void Type(string field, float value)
        {
            var inspector = new SerializedObject(asset);
            inspector.FindProperty("values." + field).floatValue = value;
            inspector.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AssertFinite(ShipBody ship)
        {
            foreach (var value in new[] { ship.Position, ship.Velocity, ship.AngularVelocity })
                Assert.That(float.IsFinite(value.sqrMagnitude), value.ToString());
        }
    }
}
