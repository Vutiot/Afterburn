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
    /// <summary>Hosting, joining and leaving, with links that only exist in memory.</summary>
    public sealed class SessionTests
    {
        private const string Arena = "Mine";

        private Dictionary<string, FakeLink> hosts;
        private Session host;
        private Session guest;

        [SetUp]
        public void Create()
        {
            hosts = new Dictionary<string, FakeLink>();
            host = new Session(() => new FakeLink(hosts, "host"));
            guest = new Session(() => new FakeLink(hosts, "guest"));
        }

        [Test]
        public void MatchBeginsForBothWhenTheSecondPlayerJoins()
        {
            var begun = 0;
            host.MatchBegins += () => begun++;
            guest.MatchBegins += () => begun++;
            host.Host(Arena, FlightWorld.TuningWith(tuning => tuning.GripDrift.MaxSpeed = 77f));
            Assert.That((host.State, host.IsHost), Is.EqualTo((SessionState.Waiting, true)));
            guest.Join("host", FlightWorld.Tuning.Network);
            Assert.That((guest.State, guest.IsHost), Is.EqualTo((SessionState.Joining, false)));
            PollAll();
            Assert.That(begun, Is.EqualTo(2));
            Assert.That((host.State, guest.State), Is.EqualTo((SessionState.Playing, SessionState.Playing)));
            Assert.That((host.Setup.Player, guest.Setup.Player), Is.EqualTo((0, 1)));
            Assert.That(guest.Setup.Match, Is.EqualTo(host.Setup.Match));
            Assert.That(guest.Setup.Teams, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(guest.Setup.Arena, Is.EqualTo(Arena));
            Assert.That(guest.Setup.Tuning.GripDrift.MaxSpeed, Is.EqualTo(77f), "The host's values apply.");
        }

        [Test]
        public void MessagesReachTheOtherPlayer()
        {
            Play();
            (int player, InputMessage message) input = default;
            Snapshot shown = null;
            host.InputArrived += (player, message) => input = (player, message);
            guest.SnapshotArrived += snapshot => shown = snapshot;
            guest.SendInput(new InputMessage { First = 8, Inputs = new[] { new ShipInput(default, 1f) } });
            using var world = new FlightWorld(ships: 2);
            world.Step(ShipInput.None);
            host.SendSnapshot(MessageTests.Describe(world));
            PollAll();
            Assert.That((input.player, input.message.First), Is.EqualTo((1, 8L)));
            Assert.That(shown.Tick, Is.EqualTo(1));
        }

        [Test]
        public void ChangingTheArenaBeginsAnotherMatchForBoth()
        {
            Play();
            var before = guest.Setup.Match;
            host.ChangeArena("Wrecks");
            PollAll();
            Assert.That((host.Setup.Arena, guest.Setup.Arena), Is.EqualTo(("Wrecks", "Wrecks")));
            Assert.That(guest.Setup.Match, Is.Not.EqualTo(before));
            Assert.That(guest.Setup.Match, Is.EqualTo(host.Setup.Match));
            guest.ChangeArena(Arena);
            PollAll();
            Assert.That(host.Setup.Arena, Is.EqualTo("Wrecks"), "Only the host chooses.");
        }

        [Test]
        public void OtherPlayerIsToldWhenSomebodyLeaves([Values] bool hostLeaves)
        {
            Play();
            var (leaves, stays) = hostLeaves ? (host, guest) : (guest, host);
            var ends = new List<(Session, SessionEnd)>();
            host.Ended += why => ends.Add((host, why));
            guest.Ended += why => ends.Add((guest, why));
            leaves.Leave();
            PollAll();
            Assert.That(ends, Is.EqualTo(new[] { (stays, SessionEnd.OtherLeft) }));
            Assert.That((stays.State, stays.Setup), Is.EqualTo((SessionState.Off, (MatchSetup)null)));
        }

        [Test]
        public void ThirdPlayerIsRefusedAndTheMatchGoesOn()
        {
            Play();
            var third = new Session(() => new FakeLink(hosts, "third"));
            SessionEnd? end = null;
            third.Ended += why => end = why;
            third.Join("host", FlightWorld.Tuning.Network);
            PollAll();
            third.Poll();
            Assert.That(end, Is.EqualTo(SessionEnd.MatchIsFull));
            Assert.That((host.State, guest.State), Is.EqualTo((SessionState.Playing, SessionState.Playing)));
        }

        [Test]
        public void SecondOfTwoPcsLetInAtTheSameMomentChangesNothing()
        {
            var late = new Session(() => new FakeLink(hosts, "late"));
            host.Host(Arena, FlightWorld.Tuning);
            guest.Join("host", FlightWorld.Tuning.Network);
            SessionEnd? end = null;
            late.Ended += why => end = why;
            late.Join("host", FlightWorld.Tuning.Network);
            PollAll();
            late.Poll();
            Assert.That(end, Is.EqualTo(SessionEnd.MatchIsFull));
            Assert.That(guest.State, Is.EqualTo(SessionState.Playing));
            host.ChangeArena("Wrecks");
            PollAll();
            Assert.That(guest.Setup.Teams, Has.Length.EqualTo(2));
            Assert.That((host.State, guest.State), Is.EqualTo((SessionState.Playing, SessionState.Playing)));
        }

        [Test]
        public void MatchThatThisVersionCannotFlyEndsForBoth()
        {
            var ends = new List<(Session, SessionEnd)>();
            host.Ended += why => ends.Add((host, why));
            guest.Ended += why => ends.Add((guest, why));
            host.Host(Arena, FlightWorld.TuningWith(tuning => tuning.Dash.Cooldown = -1f));
            guest.Join("host", FlightWorld.Tuning.Network);
            PollAll();
            Assert.That(ends, Is.EqualTo(new[] { (guest, SessionEnd.OtherVersion), (host, SessionEnd.OtherLeft) }));
        }

        [Test]
        public void JoiningNobodyIsExplained()
        {
            SessionEnd? end = null;
            guest.Ended += why => end = why;
            guest.Join("nobody", FlightWorld.Tuning.Network);
            PollAll();
            Assert.That((end, guest.State), Is.EqualTo(((SessionEnd?)SessionEnd.HostNotFound, SessionState.Off)));
        }

        [Test]
        public void OnePcCannotHostTwice()
        {
            host.Host(Arena, FlightWorld.Tuning);
            var second = new Session(() => new FakeLink(hosts, "host"));
            SessionEnd? end = null;
            second.Ended += why => end = why;
            second.Host(Arena, FlightWorld.Tuning);
            Assert.That(end, Is.EqualTo(SessionEnd.CannotHost));
            Assert.That(host.State, Is.EqualTo(SessionState.Waiting));
        }

        [Test]
        public void HostCanPlayAgainAfterAMatch()
        {
            Play();
            guest.Leave();
            PollAll();
            Play();
            Assert.That((host.State, guest.State), Is.EqualTo((SessionState.Playing, SessionState.Playing)));
        }

        [Test]
        public void PlayersNeverStartAtTheSamePlace()
        {
            var one = new GameObject("Start", typeof(TeamStart)).GetComponent<TeamStart>();
            try
            {
                one.transform.SetPositionAndRotation(Vector3.up * 5f, Quaternion.Euler(0f, 90f, 0f));
                // The test room only has one.
                var places = Client.StartPlaces.For(new[] { one }, new[] { 0, 1 }, 6f);
                Assert.That(Vector3.Distance(places[0].position, places[1].position), Is.EqualTo(6f).Within(0.001f));
                Assert.That((places[0].position + places[1].position) / 2f, Is.EqualTo(one.transform.position));
                Assert.That(places[0].rotation, Is.EqualTo(one.transform.rotation));
                Assert.That(Client.StartPlaces.For(new[] { one }, new[] { 0 }, 6f)[0].position,
                    Is.EqualTo(one.transform.position));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(one.gameObject);
            }
        }

        [Test]
        public void HostChoosesAModeAndWaitsForAllItsPlayers()
        {
            var guests = Enumerable.Range(0, 5).Select(each => new Session(() => new FakeLink(hosts, "guest" + each))).ToArray();
            host.Host(Arena, FlightWorld.Tuning, GameMode.All.Single(mode => mode.Name == "2v2v2"));
            foreach (var each in guests.Take(4))
                each.Join("host", FlightWorld.Tuning.Network);
            PollEveryone(guests);
            Assert.That(host.State, Is.EqualTo(SessionState.Waiting), "Two players are still missing.");
            guests[4].Join("host", FlightWorld.Tuning.Network);
            PollEveryone(guests);
            Assert.That(host.State, Is.EqualTo(SessionState.Playing));
            Assert.That(host.Setup.Teams, Is.EqualTo(new[] { 0, 1, 2, 0, 1, 2 }));
            Assert.That(guests.Select(each => each.Setup.Player), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
            Assert.That(guests[4].Setup.Teams, Is.EqualTo(host.Setup.Teams));
        }

        [Test]
        public void ModeMakesTheMatchFullWhenItsPlayersAreHere()
        {
            host.Host(Arena, FlightWorld.Tuning, GameMode.All.Single(mode => mode.Name == "1v1v1"));
            guest.Join("host", FlightWorld.Tuning.Network);
            PollAll();
            Assert.That(host.State, Is.EqualTo(SessionState.Waiting));
            var third = new Session(() => new FakeLink(hosts, "third"));
            third.Join("host", FlightWorld.Tuning.Network);
            host.Poll();
            guest.Poll();
            third.Poll();
            host.Poll();
            Assert.That(host.Setup.Teams, Is.EqualTo(new[] { 0, 1, 2 }));
        }

        private void PollEveryone(Session[] others)
        {
            for (var i = 0; i < 6; i++)
            {
                host.Poll();
                foreach (var other in others)
                    other.Poll();
            }
        }

        private void Play()
        {
            host.Host(Arena, FlightWorld.Tuning);
            guest.Join("host", FlightWorld.Tuning.Network);
            PollAll();
        }

        private void PollAll()
        {
            for (var i = 0; i < 4; i++)
            {
                host.Poll();
                guest.Poll();
            }
        }

        private sealed class FakeLink : ILink
        {
            private const ulong HostId = 0;
            private static ulong lastId;

            private readonly Dictionary<string, FakeLink> hosts;
            private readonly string name;
            private readonly Queue<Action> events = new Queue<Action>();
            private readonly Dictionary<ulong, FakeLink> guests = new Dictionary<ulong, FakeLink>();
            private readonly ulong id = ++lastId;
            private Func<string, string> refuse;
            private FakeLink joined;

            public FakeLink(Dictionary<string, FakeLink> hosts, string name) => (this.hosts, this.name) = (hosts, name);

            public event Action<ulong> Joined;
            public event Action<ulong> Left;
            public event Action<string> Closed;
            public event Action<ulong, MessageKind, byte[]> Received;

            public bool Host(int port, float giveUpSeconds, Func<string, string> newRefuse)
            {
                refuse = newRefuse;
                return hosts.TryAdd(name, this);
            }

            public bool Join(string address, int port, float giveUpSeconds, string ticket)
            {
                if (!hosts.TryGetValue(address, out var host))
                {
                    events.Enqueue(() => Closed?.Invoke(null));
                    return true;
                }
                if (host.refuse(ticket) is string reason)
                {
                    events.Enqueue(() => Closed?.Invoke(reason));
                    return true;
                }
                joined = host;
                host.guests.Add(id, this);
                host.events.Enqueue(() => host.Joined?.Invoke(id));
                return true;
            }

            public void SendTo(ulong other, MessageKind kind, byte[] message, bool reliable)
            {
                if (guests.TryGetValue(other, out var guest))
                    guest.events.Enqueue(() => guest.Received?.Invoke(HostId, kind, message));
            }

            public void Remove(ulong other, string reason)
            {
                if (guests.Remove(other, out var guest))
                    guest.events.Enqueue(() => guest.Closed?.Invoke(reason));
            }

            public void SendToHost(MessageKind kind, byte[] message, bool reliable)
            {
                var host = joined;
                host?.events.Enqueue(() => host.Received?.Invoke(id, kind, message));
            }

            public void Poll()
            {
                while (events.Count > 0)
                    events.Dequeue()();
            }

            public void Dispose()
            {
                if (hosts.TryGetValue(name, out var host) && host == this)
                    hosts.Remove(name);
                foreach (var guest in guests.Values)
                    guest.events.Enqueue(() => guest.Closed?.Invoke(null));
                if (joined != null && joined.guests.Remove(id))
                {
                    var left = joined;
                    left.events.Enqueue(() => left.Left?.Invoke(id));
                }
                events.Clear();
            }
        }
    }
}
