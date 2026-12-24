using System;
using System.Collections.Generic;
using System.Linq;
using Afterburn.Net;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    /// <summary>A host and a guest with everything but a real network, which here can be as bad as a test wants.</summary>
    public sealed class NetworkMatchTests
    {
        private const float FrameSeconds = 1f / 60f;

        private static readonly ShipInput Ahead = new ShipInput(new Numerics.Vector3(0f, 0f, 1f));

        [Test]
        public void GameWaitsUntilEveryoneIsHere()
        {
            using var match = new Match();
            for (var i = 0; i < 100; i++)
                match.Host.Step(Ahead);
            Assert.That(match.Host.Simulation.Tick, Is.Zero);
            match.Run(1f, ShipInput.None, ShipInput.None);
            Assert.That(match.Host.Simulation.Tick, Is.GreaterThan(90));
        }

        [Test]
        public void GuestSeesTheGameOfTheHostAMomentLater([Values(0f, 0.2f)] float loss)
        {
            using var match = new Match(loss: loss, delayFrames: 1);
            match.Run(3f, new ShipInput(new Numerics.Vector3(1f, 0f, 1f)), new ShipInput(new Numerics.Vector3(-1f, 0f, 1f)));
            for (var player = 0; player < 2; player++)
            {
                var real = match.Host.Simulation.Ships[player];
                var shown = match.Guest.ShipOf(player);
                Assert.That(real.Velocity.magnitude, Is.GreaterThan(50f));
                var late = Vector3.Distance(real.Position, shown.Position) / real.Velocity.magnitude;
                Assert.That(late, Is.InRange(0.02f, 0.1f));
            }
        }

        [Test]
        public void GuestSeesSmoothMovementOnABadNetwork()
        {
            using var match = new Match(loss: 0.1f, delayFrames: 1, jitterFrames: 1);
            match.Run(2f, ShipInput.None, Ahead);
            var speed = match.Host.Simulation.Ships[1].Velocity.magnitude;
            var before = match.Guest.ShipOf(1).Position;
            var steps = new List<float>();
            match.Run(2f, ShipInput.None, Ahead, () =>
            {
                var now = match.Guest.ShipOf(1).Position;
                steps.Add(Vector3.Dot(now - before, Vector3.forward) / (speed * FrameSeconds));
                before = now;
            });
            Assert.That(steps.Min(), Is.GreaterThanOrEqualTo(0f), "Never backwards.");
            Assert.That(steps.Average(), Is.EqualTo(1f).Within(0.05f));
            Assert.That(steps.Count(step => step < 0.5f || step > 1.5f), Is.LessThan(steps.Count / 10));
        }

        [Test]
        public void EveryPressOfTheGuestCountsOnceOnABadNetwork()
        {
            using var match = new Match(loss: 0.3f, delayFrames: 2, jitterFrames: 3);
            match.Run(1f, ShipInput.None, ShipInput.None);
            var ship = match.Host.Simulation.Ships[1];
            for (var press = 1; press <= 20; press++)
            {
                match.Frame(ShipInput.None, new ShipInput(default, toggleEngines: true));
                match.Run(0.4f, ShipInput.None, ShipInput.None);
                Assert.That(ship.EnginesOn, Is.EqualTo(press % 2 == 0), $"After press {press}");
            }
        }

        [Test]
        public void GuestCannotChangeTheModelTheLimitOrTheSettings()
        {
            using var match = new Match();
            match.Run(0.5f, ShipInput.None, ShipInput.None);
            match.Run(0.5f, ShipInput.None, new ShipInput(
                default, nextModel: true, toggleSpeedLimit: true, chosenModel: FlightModel.Hover,
                settings: FlightSettings.None.With(FlightModel.GripDrift, FlightSetting.CruiseSpeed, 150f)));
            var game = match.Host.Simulation;
            Assert.That((game.Model, game.SpeedLimitOn), Is.EqualTo((FlightModel.GripDrift, true)));
            Assert.That(game.Settings, Is.EqualTo(FlightSettings.None));
        }

        [Test]
        public void GuestFliesWithWhatTheHostChooses()
        {
            using var match = new Match(loss: 0.2f);
            match.Run(0.5f, ShipInput.None, ShipInput.None);
            match.Frame(new ShipInput(
                default, chosenModel: FlightModel.Hover, toggleSpeedLimit: true,
                settings: FlightSettings.None.With(FlightModel.Hover, FlightSetting.CruiseSpeed, 120f)), ShipInput.None);
            match.Run(0.5f, ShipInput.None, ShipInput.None);
            Assert.That((match.Guest.Model, match.Guest.SpeedLimitOn), Is.EqualTo((FlightModel.Hover, false)));
            Assert.That(JsonUtility.ToJson(match.Guest.Tuning), Is.EqualTo(JsonUtility.ToJson(match.Host.Simulation.Tuning)));
        }

        /// <summary>AD-5: whoever hosts must not react faster to what they see.</summary>
        [Test]
        public void HostWaitsAboutAsLongAsTheGuest([Values(0, 1)] int delayFrames)
        {
            using var match = new Match(delayFrames: delayFrames);
            match.Run(5f, ShipInput.None, ShipInput.None);
            var most = FlightWorld.Tuning.Network.MostHostDelay;
            Assert.That(match.Host.LocalDelay, Is.InRange(0.02f, most + 0.001f));

            var game = match.Host.Simulation;
            var seen = match.Guest.ShownTick;
            var pressed = game.Tick;
            match.Frame(new ShipInput(default, dash: true), new ShipInput(default, dash: true));
            long? host = null, guest = null;
            for (var i = 0; i < 60 && (host == null || guest == null); i++)
            {
                if (host == null && game.DashSecondsLeft(0) > 0f)
                    host = game.Tick - pressed;
                if (guest == null && game.DashSecondsLeft(1) > 0f)
                    guest = game.Tick - seen;
                match.Frame(ShipInput.None, ShipInput.None);
            }
            // Beyond the cap the host may not wait any longer.
            var expected = Math.Min(guest.Value, most * FlightWorld.Tuning.TicksPerSecond);
            Assert.That(host.Value, Is.EqualTo(expected).Within(4f));
        }

        [Test]
        public void MessagesOfAnEarlierMatchChangeNothing()
        {
            using var match = new Match();
            match.Host.Receive(1, new InputMessage { Match = 99, First = 1, Inputs = new[] { Ahead } });
            match.Host.Receive(7, new InputMessage { Match = Match.Number, First = 1, Inputs = new[] { Ahead } });
            Assert.That(match.Host.EveryoneIsHere, Is.False);
            var old = match.Host.Describe();
            old.Match = 99;
            match.Guest.Receive(old);
            match.Guest.Advance(1f);
            Assert.That(match.Guest.HasBegun, Is.False);
        }

        [Test]
        public void PictureReturnsToThePresentAfterAPause()
        {
            using var match = new Match();
            match.Run(1f, Ahead, Ahead);
            // Two seconds without any message, while the game goes on.
            match.Cut = true;
            match.Run(2f, Ahead, Ahead);
            match.Cut = false;
            match.Run(1f, Ahead, Ahead);
            Assert.That(match.Host.Simulation.Tick - match.Guest.ShownTick, Is.InRange(1, 12));
        }

        [Test]
        public void PictureStaysInThePresentWhenHeldBackMessagesArriveTogether()
        {
            using var match = new Match();
            match.Run(1f, Ahead, Ahead);
            match.Held = true;
            match.Run(0.3f, Ahead, Ahead);
            match.Held = false;
            match.Frame(Ahead, Ahead);
            match.Run(0.05f, Ahead, Ahead,
                () => Assert.That(match.Host.Simulation.Tick - match.Guest.ShownTick, Is.InRange(1, 12)));
        }

        [Test]
        public void PressDuringAPauseOfTheNetworkIsNotLost()
        {
            using var match = new Match();
            match.Run(0.5f, ShipInput.None, ShipInput.None);
            match.Cut = true;
            match.Frame(ShipInput.None, new ShipInput(default, toggleEngines: true));
            match.Run(1f, ShipInput.None, ShipInput.None);
            match.Cut = false;
            match.Run(1f, ShipInput.None, ShipInput.None);
            Assert.That(match.Host.Simulation.Ships[1].EnginesOn, Is.False);
        }

        [Test]
        public void GuestSeesTheRoundOfTheHostWithoutFlyingToTheStart()
        {
            using var match = new Match(loss: 0.1f, delayFrames: 1, plan: new MatchPlan(new[] { 0, 1 }, new[]
            {
                new CargoRoute(new Numerics.Vector3(1000f, 0f, 60f), new Numerics.Vector3(1000f, 0f, 200f)),
            }));
            match.Run(0.5f, ShipInput.None, ShipInput.None);
            Assert.That(match.Guest.Round.Found, Is.False);
            var full = new ShipInput(new Numerics.Vector3(0f, 0f, 1f), rightTrigger: 1f);
            var furthest = 0f;
            for (var i = 0; i < 600 && match.Guest.Round.Phase == RoundPhase.Hunt; i++)
            {
                match.Frame(ShipInput.None, full);
                if (match.Guest.Round.Found && match.Guest.Round.Phase == RoundPhase.Hunt)
                    Assert.That(match.Guest.Round.Carrier, Is.EqualTo(1));
            }
            Assert.That(match.Guest.Round.Score, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(match.Guest.Round.LastWinner, Is.EqualTo(1));
            for (var i = 0; i < 600 && match.Guest.ShipOf(1).Returns == 0; i++)
            {
                furthest = match.Guest.ShipOf(1).Position.z;
                match.Frame(ShipInput.None, ShipInput.None);
            }
            Assert.That(furthest, Is.GreaterThan(180f), "It is shown where it was until it returns.");
            Assert.That(match.Guest.ShipOf(1).Position.z, Is.EqualTo(0f).Within(1f));
            Assert.That(match.Guest.Round.Phase, Is.EqualTo(RoundPhase.Hunt));
        }

        [Test]
        public void ShipsPushEachOther()
        {
            using var world = new FlightWorld(ships: 2);
            var other = world.Simulation.Ships[1];
            var start = other.Position;
            world.Throw(start - Vector3.forward * 20f, Quaternion.identity, Vector3.forward * 80f);
            var pushed = 0f;
            world.Run(Ahead, 0.5f, () => pushed = Mathf.Max(pushed, other.Velocity.z));
            Assert.That(pushed, Is.GreaterThan(10f));
            Assert.That(other.Position.z, Is.GreaterThan(start.z + 1f));
        }

        /// <summary>Both PCs draw 60 pictures per second here, with two ticks in each.</summary>
        private sealed class Match : IDisposable
        {
            public const int Number = 5;

            private readonly FlightWorld world = new FlightWorld(ships: 2, model: FlightModel.GripDrift);
            private readonly System.Random random = new System.Random(1);
            private readonly List<(int frame, Action arrive)> travelling = new List<(int, Action)>();
            private readonly float loss;
            private readonly int delayFrames;
            private readonly int jitterFrames;
            private int frame;

            public Match(float loss = 0f, int delayFrames = 0, int jitterFrames = 0, MatchPlan plan = null)
            {
                (this.loss, this.delayFrames, this.jitterFrames) = (loss, delayFrames, jitterFrames);
                Host = new HostMatch(new MatchSimulation(
                    world.Ship.gameObject.scene.GetPhysicsScene(), FlightWorld.Tuning, world.Simulation.Ships,
                    FlightModel.GripDrift, plan), Number);
                Guest = new GuestMatch(new MatchSetup
                {
                    Match = Number, Player = 1, Teams = new[] { 0, 1 }, Tuning = FlightWorld.Tuning,
                });
            }

            public HostMatch Host { get; }
            public GuestMatch Guest { get; }
            public bool Cut { get; set; }

            /// <summary>Nothing arrives, and everything at once afterwards.</summary>
            public bool Held { get; set; }

            public void Run(float seconds, ShipInput host, ShipInput guest, Action afterEachFrame = null)
            {
                for (var i = Mathf.RoundToInt(seconds / FrameSeconds); i > 0; i--)
                {
                    Frame(host, guest);
                    afterEachFrame?.Invoke();
                }
            }

            public void Frame(ShipInput host, ShipInput guest)
            {
                frame++;
                if (!Held)
                {
                    foreach (var (_, arrive) in travelling.Where(message => message.frame <= frame).ToArray())
                        arrive();
                    travelling.RemoveAll(message => message.frame <= frame);
                }

                for (var tick = 0; tick < 2; tick++)
                {
                    Host.Step(host);
                    Guest.Add(guest);
                    (host, guest) = (host.WithoutPresses(), guest.WithoutPresses());
                }
                Guest.Advance(FrameSeconds);
                var snapshot = Host.Describe().Write();
                var inputs = Guest.ToSend().Write();
                Send(() => Guest.Receive(Snapshot.Read(snapshot)));
                Send(() => Host.Receive(1, InputMessage.Read(inputs)));
            }

            private void Send(Action arrive)
            {
                if (!Cut && random.NextDouble() >= loss)
                    travelling.Add((frame + 1 + delayFrames + random.Next(jitterFrames + 1), arrive));
            }

            public void Dispose() => world.Dispose();
        }
    }
}
