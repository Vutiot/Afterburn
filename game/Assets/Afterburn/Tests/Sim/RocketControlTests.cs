using System.Collections.Generic;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Afterburn.Sim.Tests
{
    /// <summary>
    /// Al could not steer the first Rocket, and it failed every one of these tasks whoever flew it. Grip + Drift,
    /// which Al likes, flies most of them too, to compare.
    /// </summary>
    public sealed class RocketControlTests
    {
        // Half of the corridor, less the Ship.
        private const float MostOff = FlightTasks.CorridorWidth / 2f - FlightTasks.ShipSize;

        private static readonly FlightModel[] Models = { FlightModel.Rocket, FlightModel.GripDrift };

        private static SimulatedPilot.Habits Pilot(FlightModel model) => model == FlightModel.Rocket
            ? new SimulatedPilot.Habits
            {
                Eagerness = 1.8f, Restraint = 0.3f, Lead = 3f, Thrust = FlightWorld.Tuning.Rocket.ForwardThrust, Rolls = true,
            }
            : new SimulatedPilot.Habits
            {
                Eagerness = 1.2f, Restraint = 0.3f, Lead = 3f, Thrust = FlightWorld.Tuning.GripDrift.Thrust,
                BrakeFrom = FlightWorld.Tuning.GripDrift.BrakeTrigger,
            };

        [Test]
        public void ShipHoldsItsHeightWithNothingPressed(
            [ValueSource(nameof(Models))] FlightModel model, [Values(0f, 30f, 80f)] float speed) =>
            Assert.That(Told(FlightTasks.HandsOff(model, speed)).Off, Is.LessThan(0.1f));

        /// <summary>From the moment the player sees the wall, so 16 m are gone before the brake answers.</summary>
        [TestCase(FlightModel.Rocket, 40f)]
        [TestCase(FlightModel.GripDrift, 50f)]
        public void ShipStopsFromFullSpeedAndStaysThere(FlightModel model, float most)
        {
            var result = Told(FlightTasks.Stop(model, Pilot(model)));
            Assert.That(result.Done);
            Assert.That(result.Off, Is.LessThan(most));
            Assert.That(result.Speed, Is.LessThan(1f));
        }

        [TestCase(FlightModel.Rocket, 25f)]
        [TestCase(FlightModel.Rocket, 40f)]
        [TestCase(FlightModel.Rocket, 60f)]
        [TestCase(FlightModel.GripDrift, 40f)]
        [TestCase(FlightModel.GripDrift, 60f)]
        public void ShipTurnsACornerOfACorridorWithoutTouchingIt(FlightModel model, float cornerSpeed)
        {
            var result = Told(FlightTasks.Corner(model, Pilot(model), cornerSpeed, 60f));
            Assert.That(result.Done);
            Assert.That(result.Off, Is.LessThan(MostOff));
            Assert.That(result.Seconds, Is.LessThan(8f));
        }

        // The gates are 24 m wide and high.
        [TestCase(FlightModel.Rocket, 60f, 90f, 15f)]
        [TestCase(FlightModel.Rocket, 75f, 80f, 20f)]
        [TestCase(FlightModel.GripDrift, 60f, 90f, 15f)]
        [TestCase(FlightModel.GripDrift, 75f, 80f, 20f)]
        public void ShipFliesASlalom(FlightModel model, float speed, float apart, float aside)
        {
            var result = Told(FlightTasks.Slalom(model, Pilot(model), speed, apart, aside));
            Assert.That(result.Done);
            Assert.That(result.Off, Is.LessThan(12f - FlightTasks.ShipSize));
            Assert.That(result.Speed, Is.GreaterThan(40f));
        }

        [Test]
        public void ShipFliesToAPlaceAndStopsThere(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Places))] Vector3 place)
        {
            var result = Told(FlightTasks.StopAt(model, Pilot(model), place, 25f));
            Assert.That(result.Done);
            Assert.That(result.Off, Is.LessThan(8f));
            Assert.That(result.Seconds, Is.LessThan(8f));
        }

        /// <summary>Grip + Drift levels itself, so there is nothing to compare.</summary>
        [TestCaseSource(nameof(Tumbles))]
        public void PlayerGetsBackToLevelFlight(Quaternion rotation, Vector3 turning)
        {
            var result = Told(FlightTasks.Recover(FlightModel.Rocket, Pilot(FlightModel.Rocket), rotation, turning, 50f));
            Assert.That(result.Done);
            Assert.That(result.Seconds, Is.LessThan(3f));
            Assert.That(result.Off, Is.LessThan(15f));
        }

        [Test]
        public void ShipIsInControlRightAfterAFlip([ValueSource(nameof(Ways))] Vector2 way)
        {
            var result = Told(FlightTasks.FlipAndTurn(Pilot(FlightModel.Rocket), way));
            Assert.That(result.Done);
            Assert.That(result.Angle, Is.LessThan(8f), "The stick itself rolls the Ship a little before the flip.");
            Assert.That(result.Off, Is.LessThan(1f));
            Assert.That(result.Seconds, Is.LessThan(1.5f));
        }

        [Test]
        public void ShipStaysSupersonicInAWideTurn([ValueSource(nameof(Models))] FlightModel model)
        {
            var result = Told(FlightTasks.SupersonicTurn(model, Pilot(model), 20f));
            Assert.That(result.Done, "It lost the speed of the Dash.");
            Assert.That(result.Seconds, Is.LessThan(6f));
            Assert.That(result.Off, Is.LessThan(5f));
        }

        private static FlightTasks.Result Told(FlightTasks.Result result)
        {
            TestContext.WriteLine(result);
            return result;
        }

        private static IEnumerable<Vector3> Places()
        {
            yield return new Vector3(60f, 40f, 200f);
            yield return new Vector3(20f, 10f, -80f);
        }

        private static IEnumerable<Vector2> Ways() => new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right };

        private static IEnumerable<TestCaseData> Tumbles()
        {
            yield return new TestCaseData(Quaternion.Euler(0f, 0f, 180f), Vector3.zero).SetName("{m}: upside down");
            yield return new TestCaseData(Quaternion.Euler(-80f, 0f, 90f), Vector3.zero).SetName("{m}: nose up");
            yield return new TestCaseData(Quaternion.Euler(50f, 120f, 70f), new Vector3(4f, -3f, 5f)).SetName("{m}: tumbling");
            yield return new TestCaseData(Quaternion.Euler(-30f, 200f, 200f), new Vector3(-6f, 2f, 3f)).SetName("{m}: tumbling backwards");
        }
    }
}
