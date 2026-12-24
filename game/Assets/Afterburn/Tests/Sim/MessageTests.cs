using System;
using System.Linq;
using Afterburn.Net;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    public sealed class MessageTests
    {
        // Netcode's own limit for a message that is not split, less its headers.
        private const int LargestPacket = 1200;

        private static ShipInput Everything => new ShipInput(
            new Numerics.Vector3(0.1f, -0.2f, 0.3f), 0.4f, -0.5f, true, true,
            keys: new Numerics.Vector3(1f, 0f, -1f), stick: new Numerics.Vector2(0.6f, -0.7f), rightTrigger: 0.8f,
            leftTrigger: 0.9f, heldTurn: new Numerics.Vector2(-0.25f, 0.75f), flip: true);

        [Test]
        public void InputKeepsAllThatSteersAShip()
        {
            var sent = new InputMessage { Match = 3, First = 12, ShownTick = 345, Inputs = new[] { Everything, default } };
            var read = InputMessage.Read(sent.Write());
            Assert.That((read.Match, read.First, read.ShownTick), Is.EqualTo((3, 12L, 345L)));
            Assert.That(read.Inputs.Count, Is.EqualTo(2));
            AssertSame(read.Inputs[0], Everything);
            Assert.That(read.Inputs[1], Is.EqualTo(ShipInput.None));
        }

        [Test]
        public void OnlyTheHostChoosesForEveryone()
        {
            var greedy = new ShipInput(
                default, nextModel: true, previousModel: true, toggleSpeedLimit: true, chosenModel: FlightModel.Rocket,
                settings: FlightSettings.None.With(FlightModel.Hover, FlightSetting.Gravity, 10f));
            var read = InputMessage.Read(new InputMessage { First = 1, Inputs = new[] { greedy } }.Write());
            Assert.That(read.Inputs.Single(), Is.EqualTo(ShipInput.None));
        }

        [Test]
        public void LongestInputMessageFitsInOnePacket()
        {
            var message = new InputMessage
            {
                First = 1, Inputs = Enumerable.Repeat(Everything, InputMessage.MostInputs).ToArray(),
                Older = Enumerable.Repeat((1L, Everything), InputMessage.MostOlder).ToArray(),
            };
            Assert.That(message.Write().Length, Is.LessThan(LargestPacket));
        }

        [Test]
        public void SnapshotOfSixShipsWithEverySettingFitsInOnePacket()
        {
            using var world = new FlightWorld(ships: 6);
            var settings = FlightSettings.None;
            foreach (var model in FlightModels.Offered)
            {
                foreach (var setting in FlightSliders.All.Where(each => FlightSliders.Of(model, each) != null))
                    settings = settings.With(model, setting, FlightSliders.Of(model, setting).Most);
            }
            var snapshot = Describe(world);
            snapshot.Settings = settings;
            Assert.That(snapshot.Write().Length, Is.LessThan(LargestPacket));
            Assert.That(Snapshot.Read(snapshot.Write()).Settings, Is.EqualTo(settings));
        }

        [Test]
        public void SnapshotShowsWhatTheSimulationHas()
        {
            using var world = new FlightWorld(ships: 2, model: FlightModel.GripDrift);
            // A Dash is only supersonic for a Ship that already flies fast.
            world.Run(new ShipInput(new Numerics.Vector3(0f, 0f, 1f)), 3f);
            world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), 1f, dash: true, toggleSpeedLimit: true));
            world.Run(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), 1f, leftTrigger: 0.4f), 0.2f);
            var sent = Describe(world);
            sent.NewestInputs[1] = 77;
            var read = Snapshot.Read(sent.Write());
            Assert.That((read.Tick, read.Model, read.SpeedLimitOn),
                Is.EqualTo((world.Simulation.Tick, FlightModel.GripDrift, false)));
            Assert.That(read.NewestInputs, Is.EqualTo(new[] { 0L, 77L }));
            Assert.That(read.Ships, Is.EqualTo(sent.Ships));
            Assert.That(read.Ships[0].Position, Is.EqualTo(world.Ship.Position));
            Assert.That(read.Ships[0].DashSecondsLeft, Is.GreaterThan(1f));
            Assert.That(read.Ships[0].Supersonic, Is.True);
        }

        [Test]
        public void SetupKeepsTheValuesOfTheHost()
        {
            var tuning = FlightWorld.TuningWith(values => values.GripDrift.MaxSpeed = 77f);
            var sent = new MatchSetup { Match = 2, Player = 1, Teams = new[] { 0, 1 }, Arena = "Épaves", Tuning = tuning };
            var read = MatchSetup.Read(sent.Write());
            Assert.That((read.Match, read.Player, read.Arena), Is.EqualTo((2, 1, "Épaves")));
            Assert.That(read.Teams, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(JsonUtility.ToJson(read.Tuning), Is.EqualTo(JsonUtility.ToJson(tuning)));
            tuning.TicksPerSecond = 0;
            Assert.That(MatchSetup.Read(sent.Write()), Is.Null, "Values that break the game are refused.");
            tuning.TicksPerSecond = int.MaxValue;
            Assert.That(MatchSetup.Read(sent.Write()), Is.Null, "So is a value that would keep this PC busy forever.");
        }

        /// <summary>Every program on the network can send something to the port of the game.</summary>
        [Test]
        public void NonsenseIsIgnored()
        {
            using var world = new FlightWorld();
            var good = new[]
            {
                new InputMessage { First = 1, Inputs = new[] { Everything } }.Write(),
                Describe(world).Write(),
                new MatchSetup { Teams = new[] { 0 }, Tuning = FlightWorld.Tuning }.Write(),
            };
            Assert.That(ReadAll(good[0]).Concat(ReadAll(good[1])).Concat(ReadAll(good[2])).Count(read => read), Is.EqualTo(3));
            foreach (var message in good)
            {
                for (var length = 0; length < message.Length; length += Math.Max(1, message.Length / 50))
                    Assert.That(ReadAll(message.Take(length).ToArray()), Has.None.True, $"{length} bytes");
                Assert.That(ReadAll(message.Append((byte)0).ToArray()), Has.None.True, "One byte too many");
            }
            var endless = Describe(world);
            endless.Ships[0].Position = new Vector3(0f, float.NaN, 0f);
            Assert.That(Snapshot.Read(endless.Write()), Is.Null);

            static bool[] ReadAll(byte[] packet) => new[]
            {
                InputMessage.Read(packet) != null, Snapshot.Read(packet) != null, MatchSetup.Read(packet) != null,
            };
        }

        internal static Snapshot Describe(FlightWorld world) => new Snapshot
        {
            Tick = world.Simulation.Tick,
            Model = world.Simulation.Model,
            SpeedLimitOn = world.Simulation.SpeedLimitOn,
            Settings = world.Simulation.Settings,
            Ships = world.Simulation.Ships.Select((_, player) => ShipState.Of(world.Simulation, player)).ToArray(),
            NewestInputs = new long[world.Simulation.Ships.Count],
        };

        private static void AssertSame(in ShipInput read, in ShipInput sent)
        {
            const float close = 1e-4f;
            Assert.That((read.Move - sent.Move).Length(), Is.LessThan(close));
            Assert.That((read.Keys - sent.Keys).Length(), Is.LessThan(close));
            Assert.That((read.Stick - sent.Stick).Length(), Is.LessThan(close));
            Assert.That((read.HeldTurn - sent.HeldTurn).Length(), Is.LessThan(close));
            Assert.That(read.Yaw, Is.EqualTo(sent.Yaw).Within(close));
            Assert.That(read.Pitch, Is.EqualTo(sent.Pitch).Within(close));
            Assert.That(read.RightTrigger, Is.EqualTo(sent.RightTrigger).Within(close));
            Assert.That(read.LeftTrigger, Is.EqualTo(sent.LeftTrigger).Within(close));
            Assert.That((read.Dash, read.Flip, read.ToggleEngines), Is.EqualTo((sent.Dash, sent.Flip, sent.ToggleEngines)));
        }
    }
}
