using System;
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using Afterburn.Client;
using Afterburn.Net;
using Afterburn.Rules;
using Afterburn.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Numerics = System.Numerics;

namespace Afterburn.Play.Tests
{
    /// <summary>
    /// Two sessions in one program that talk through the real network code and the network of this PC. They use
    /// another port than the game, so that a match that is running is not disturbed.
    /// </summary>
    public sealed class RealNetworkTests
    {
        private const string Room = "Assets/Afterburn/Client/TestRoom.unity";
        private const string Address = "127.0.0.1";
        private const float Patience = 10f;

        private GameTuningData tuning;
        private Session host;
        private Session guest;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync(Room);
            // Its flight has begun with the values of the game.
            yield return null;
            tuning = JsonUtility.FromJson<GameTuningData>(JsonUtility.ToJson(
                UnityEngine.Object.FindAnyObjectByType<SoloFlight>().Simulation.Originals));
            tuning.Network.Port = 17777;
            tuning.Network.GiveUpSeconds = 2f;
            host = new Session(() => new NetworkLink());
            guest = new Session(() => new NetworkLink());
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            guest.Dispose();
            host.Dispose();
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator GuestFliesAShipOfTheHost()
        {
            yield return Play();
            var bodies = new[] { 0f, 40f }.Select(side => UnityEngine.Object.Instantiate(
                Resources.FindObjectsOfTypeAll<ShipBody>().First(), new Vector3(side, 2000f, 0f), Quaternion.identity)).ToArray();
            var game = new HostMatch(
                new MatchSimulation(Physics.defaultPhysicsScene, tuning, bodies, FlightModels.Reference), host.Setup.Match);
            var shown = new GuestMatch(guest.Setup);
            host.InputArrived += game.Receive;
            guest.SnapshotArrived += shown.Receive;
            var clock = new TickClock(1f / tuning.TicksPerSecond);
            var ahead = new ShipInput(new Numerics.Vector3(0f, 0f, 1f), rightTrigger: 1f);
            for (var until = Time.time + 3f; Time.time < until;)
            {
                for (var ticks = clock.Take(Time.deltaTime); ticks > 0; ticks--)
                {
                    shown.Add(ahead);
                    game.Step(ShipInput.None);
                }
                guest.SendInput(shown.ToSend());
                host.SendSnapshot(game.Describe());
                yield return null;
                host.Poll();
                guest.Poll();
                shown.Advance(Time.deltaTime);
            }
            Assert.That(bodies[1].Position.z, Is.GreaterThan(50f), "The host's own Ship got the input of the guest.");
            Assert.That(bodies[0].Position.z, Is.EqualTo(0f).Within(1f));
            var late = Vector3.Distance(shown.ShipOf(1).Position, bodies[1].Position) / bodies[1].Velocity.magnitude;
            Assert.That(late, Is.LessThan(0.15f));
            Debug.Log($"Late by {late * 1000f:0} ms, host waits {game.LocalDelay * 1000f:0} ms.");
        }

        [UnityTest]
        public IEnumerator OtherPlayerIsToldAtOnceWhenSomebodyLeaves([Values] bool hostLeaves)
        {
            yield return Play();
            SessionEnd? end = null;
            var (leaves, stays) = hostLeaves ? (host, guest) : (guest, host);
            stays.Ended += why => end = why;
            leaves.Leave();
            yield return Until(() => end != null, 1.5f);
            Assert.That(end, Is.EqualTo(SessionEnd.OtherLeft));

            // The port is free again after the next frame, sooner than anybody can press a button. Then everything
            // works a second time.
            yield return null;
            yield return null;
            yield return Play();
        }

        [UnityTest]
        public IEnumerator ThirdPlayerIsToldThatTheMatchIsFull()
        {
            yield return Play();
            var third = new Session(() => new NetworkLink());
            SessionEnd? end = null;
            third.Ended += why => end = why;
            third.Join(Address, tuning.Network);
            yield return Until(() => { third.Poll(); return end != null; }, Patience);
            Assert.That(end, Is.EqualTo(SessionEnd.MatchIsFull));
            Assert.That((host.State, guest.State), Is.EqualTo((SessionState.Playing, SessionState.Playing)));
        }

        [UnityTest]
        public IEnumerator JoiningNobodyGivesUp()
        {
            SessionEnd? end = null;
            guest.Ended += why => end = why;
            LogAssert.Expect(LogType.Error, new Regex("^Failed to connect to server"));
            guest.Join(Address, tuning.Network);
            yield return Until(() => end != null, Patience);
            Assert.That(end, Is.EqualTo(SessionEnd.HostNotFound));
        }

        [UnityTest]
        public IEnumerator MenuCanBeHiddenAndShownDuringAMatch()
        {
            var input = new InputTestFixture();
            input.Setup();
            SavedSettings.Key = "Afterburn.Tests.Play";
            SavedSettings.HidesMenu = false;
            try
            {
                var keyboard = InputSystem.AddDevice<Keyboard>();
                yield return SceneManager.LoadSceneAsync(Room);
                yield return null;
                Multiplayer.Here.Host(Room, tuning);
                guest.Join(Address, tuning.Network);
                yield return Until(() => UnityEngine.Object.FindAnyObjectByType<MatchFlight>() != null, Patience);
                yield return null;
                var comparison = UnityEngine.Object.FindAnyObjectByType<MatchFlight>().GetComponent<FlightComparison>();
                Assert.That(comparison.HidesMenu, Is.False);
                foreach (var hidden in new[] { true, false })
                {
                    input.PressAndRelease(keyboard.iKey);
                    yield return null;
                    yield return null;
                    Assert.That(comparison.HidesMenu, Is.EqualTo(hidden));
                }
            }
            finally
            {
                Multiplayer.Here.Leave();
                SavedSettings.HidesMenu = false;
                SavedSettings.Key = SavedSettings.PlayersKey;
                input.TearDown();
            }
        }

        private IEnumerator Play()
        {
            host.Host(Room, tuning);
            Assert.That(host.State, Is.EqualTo(SessionState.Waiting));
            guest.Join(Address, tuning.Network);
            yield return Until(() => guest.State == SessionState.Playing, Patience);
            Assert.That((host.State, guest.State), Is.EqualTo((SessionState.Playing, SessionState.Playing)));
        }

        private IEnumerator Until(Func<bool> done, float seconds)
        {
            for (var until = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < until;)
            {
                yield return null;
                host.Poll();
                guest.Poll();
            }
        }
    }
}
