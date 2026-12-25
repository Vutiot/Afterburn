using System;
using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    /// <summary>A match over the Cargo with real physics.</summary>
    public sealed class RoundTests
    {
        private const string TestRoom = "Arenas/TestRoom.prefab";
        private const string Mine = "Arenas/Arena Mine.prefab";
        private const string Wrecks = "Arenas/Arena Wrecks.prefab";

        // In the middle of nothing: the west wall of the test room is at -240, and its floor at 0.
        private static readonly Vector3 NearWestWall = new Vector3(-225f, 100f, 120f);
        private static readonly Vector3 NearFloor = new Vector3(-180f, 12f, 120f);

        private static HullTuning Hull => FlightWorld.Tuning.Hull;

        [Test]
        public void ImpactsHurtByTheirSpeedIntoTheWall()
        {
            var harmless = HullAfter(NearWestWall, Vector3.left * (Hull.HarmlessSpeed - 5f));
            var light = HullAfter(NearWestWall, Vector3.left * (Hull.HarmlessSpeed + 20f));
            var heavy = HullAfter(NearWestWall, Vector3.left * (Hull.HarmlessSpeed + 50f));
            var deadly = HullAfter(NearWestWall, Vector3.left * (Hull.DeadlySpeed + 10f));
            Assert.That((harmless, deadly), Is.EqualTo((1f, 0f)));
            // Once each, and nearly nothing is lost on the way.
            var full = Hull.DeadlySpeed - Hull.HarmlessSpeed;
            Assert.That(light, Is.EqualTo(1f - 20f / full).Within(0.05f));
            Assert.That(heavy, Is.EqualTo(1f - 50f / full).Within(0.05f));
        }

        [Test]
        public void GrazingAWallIsHarmless() =>
            Assert.That(HullAfter(NearWestWall, new Vector3(-20f, 0f, -150f)), Is.EqualTo(1f));

        [Test]
        public void FloorOnlyDestroysAShipThatCrashes()
        {
            Assert.That(HullAfter(NearFloor, Vector3.down * (Hull.SafeFloorSpeed - 5f)), Is.EqualTo(1f));
            Assert.That(HullAfter(NearFloor, Vector3.down * (Hull.SafeFloorSpeed + 5f)), Is.EqualTo(0f));
        }

        [Test]
        public void LeavingAWallAtFullSpeedIsHarmless()
        {
            using var match = new Match(TestRoom);
            // Its side touches the wall already.
            match.Throw(0, new Vector3(-240f + 1.7f, 100f, 120f), Vector3.right * 200f);
            match.Run(0.3f);
            Assert.That(match.Rounds.Hull(0), Is.EqualTo(1f));
        }

        [Test]
        public void DashIntoAWallThatTheShipTouchesHurts()
        {
            using var match = new Match(TestRoom);
            // Pressed against it first, so that nothing is left of the way.
            match.Throw(0, NearWestWall + Vector3.left * 13f, Vector3.left * 10f);
            match.Run(1f);
            Assert.That(match.Rounds.Hull(0), Is.EqualTo(1f));
            Assert.That(match.Ships[0].Velocity.magnitude, Is.LessThan(5f));
            match.Run(0.1f, new ShipInput(new Numerics.Vector3(-1f, 0f, 0f), dash: true), ShipInput.None);
            Assert.That(match.Rounds.Hull(0), Is.LessThan(0.5f));
        }

        [Test]
        public void InvisibleEdgeOfTheWrecksIsHarmless()
        {
            using var match = new Match(Wrecks);
            var from = new Vector3(0f, 200f, 420f);
            match.Throw(0, from, Vector3.forward * 215f);
            var stopped = false;
            match.Run(3f, () => stopped |= Vector3.Distance(match.Ships[0].Position, from) > 50f
                && match.Ships[0].Velocity.z < 10f);
            Assert.That(stopped, Is.True, "It arrived.");
            Assert.That(match.Rounds.Hull(0), Is.EqualTo(1f));
        }

        [Test]
        public void ShipsDoNotHurtEachOther()
        {
            using var match = new Match(TestRoom);
            match.Throw(0, new Vector3(0f, 150f, -20f), Vector3.forward * 200f);
            match.Throw(1, new Vector3(0f, 150f, 0f), Vector3.zero);
            var pushed = 0f;
            match.Run(0.15f, () => pushed = Mathf.Max(pushed, match.Ships[1].Velocity.z));
            Assert.That(pushed, Is.GreaterThan(30f));
            Assert.That((match.Rounds.Hull(0), match.Rounds.Hull(1)), Is.EqualTo((1f, 1f)));
        }

        [Test]
        public void FreeFlightHasNoHull()
        {
            using var world = new FlightWorld(inTestRoom: true);
            world.Throw(NearWestWall, Quaternion.identity, Vector3.left * 200f);
            world.Run(ShipInput.None, 1f);
            Assert.That(world.Simulation.Rounds, Is.Null);
        }

        [Test]
        public void DestroyedCarrierLosesTheCargoAndReturnsToTheStart()
        {
            using var match = new Match(TestRoom);
            var start = match.Ships[1].Position;
            var rotation = match.Ships[1].Rotation;
            match.Throw(1, match.Rounds.Cargo.ToUnity(), Vector3.zero);
            match.Run(0.05f);
            Assert.That(match.Rounds.Carrier, Is.EqualTo(1));

            match.Throw(1, NearWestWall, Vector3.left * 215f);
            match.Run(0.2f);
            Assert.That((match.Rounds.IsDestroyed(1), match.Rounds.Carrier), Is.EqualTo((true, (int?)null)));
            var wreck = match.Ships[1].Position;
            Assert.That(match.Rounds.Cargo.ToUnity(), Is.EqualTo(wreck));
            Assert.That(wreck.x, Is.GreaterThan(-240f), "The Cargo stays inside the arena.");
            // It neither flies nor stands in the way.
            match.Throw(0, wreck + Vector3.right * 20f, Vector3.left * 30f);
            match.Run(1f, new ShipInput(default), new ShipInput(new Numerics.Vector3(0f, 0f, 1f), dash: true));
            Assert.That(match.Ships[1].Position, Is.EqualTo(wreck));
            Assert.That(match.Rounds.Hull(0), Is.EqualTo(1f));

            match.Run(Hull.ReturnSeconds);
            Assert.That(match.Rounds.Hull(1), Is.EqualTo(1f));
            Assert.That(Vector3.Distance(match.Ships[1].Position, start), Is.LessThan(0.5f));
            Assert.That(Quaternion.Angle(match.Ships[1].Rotation, rotation), Is.LessThan(1f));
            Assert.That(match.Simulation.DashSecondsLeft(1), Is.Zero);
            var before = match.Ships[1].Position;
            match.Run(1f, ShipInput.None, new ShipInput(new Numerics.Vector3(0f, 0f, 1f), rightTrigger: 1f));
            Assert.That(Vector3.Distance(match.Ships[1].Position, before), Is.GreaterThan(20f), "It flies again.");
        }

        [Test]
        public void ForceFieldThrowsACarrierIntoTheWall([Values] FlightModel model)
        {
            using var match = new Match(TestRoom, model);
            match.Throw(1, match.Rounds.Cargo.ToUnity(), Vector3.zero);
            match.Run(0.05f);
            Assert.That(match.Rounds.Carrier, Is.EqualTo(1));
            match.Throw(1, NearWestWall, Vector3.zero);
            match.Throw(0, NearWestWall + Vector3.right * 8f, Vector3.zero);
            match.Run(0.01f, new ShipInput(default, forceField: true), ShipInput.None);
            Assert.That(match.Ships[1].Velocity.x, Is.LessThan(-100f));
            Assert.That(match.Ships[0].Velocity.magnitude, Is.LessThan(2f), "It does not push its own Ship.");
            match.Run(0.4f);
            Assert.That(match.Rounds.Hull(1), Is.LessThan(0.6f));
            Assert.That(match.Rounds.Hull(0), Is.EqualTo(1f));
            Assert.That(match.Simulation.ForceFieldSecondsLeft(0), Is.EqualTo(FlightWorld.Tuning.ForceField.Cooldown - 0.4f).Within(0.05f));
        }

        [Test]
        public void HookPullsAnOpponentNear([Values] FlightModel model)
        {
            using var match = new Match(TestRoom, model);
            // Along the wall, where nothing is in between.
            var place = new Vector3(-225f, 150f, -100f);
            match.Throw(0, place, Vector3.zero);
            match.Throw(1, place + Vector3.forward * 120f, Vector3.zero);
            match.Run(0.01f, new ShipInput(default, grapple: true), ShipInput.None);
            Assert.That(match.Simulation.Held(0), Is.EqualTo(1));
            match.Run(FlightWorld.Tuning.Grapple.Seconds);
            Assert.That(Vector3.Distance(match.Ships[0].Position, match.Ships[1].Position), Is.LessThan(40f));
            Assert.That(match.Simulation.Held(0), Is.Null);
        }

        [Test]
        public void PowersKeepToTheSpeedLimit([Values] bool field)
        {
            using var match = new Match(TestRoom);
            var limit = FlightWorld.Tuning.SpeedLimit;
            var place = new Vector3(-225f, 150f, -100f);
            // The one with the hook flies away, and the other one is about to be thrown forward.
            match.Throw(0, place + Vector3.forward * (field ? -10f : 60f), Vector3.forward * (field ? 0f : limit));
            match.Throw(1, place, Vector3.forward * limit * 0.95f);
            var highest = 0f;
            match.Run(0.01f, new ShipInput(default, forceField: field, grapple: !field), ShipInput.None, Watch);
            match.Run(0.3f, Watch);
            Assert.That(highest, Is.LessThan(limit * 1.01f));

            void Watch() => highest = Mathf.Max(highest, match.Ships[1].Velocity.magnitude);
        }

        [Test]
        public void HookGoesWhereThePlayerLooksDuringAFlip()
        {
            using var match = new Match(TestRoom, FlightModel.Rocket);
            var place = new Vector3(-225f, 150f, -100f);
            match.Throw(0, place, Vector3.zero);
            match.Throw(1, place + Vector3.forward * 80f, Vector3.zero);
            match.Run(0.01f, new ShipInput(new Numerics.Vector3(0f, 0f, 1f), flip: true), ShipInput.None);
            for (var i = 0; i < 1000 && Vector3.Dot(match.Ships[0].Rotation * Vector3.forward, Vector3.forward) > 0f; i++)
                match.Run(0.01f);
            Assert.That(match.Simulation.IsFlipping(0), Is.True);
            match.Run(0.01f, new ShipInput(default, grapple: true), ShipInput.None);
            Assert.That(match.Simulation.Held(0), Is.EqualTo(1));
        }

        [Test]
        public void CloudHidesTheCargoAndStopsNoShip()
        {
            using var match = new Match("Arenas/Arena Wrecks.prefab");
            var cloud = match.Room.GetComponentsInChildren<MeshCollider>().Single(part => part.name == "Cloud");
            var corners = cloud.sharedMesh.vertices.Select(cloud.transform.TransformPoint).ToArray();
            var flown = 0;
            foreach (var place in match.Room.GetComponentsInChildren<PointA>().Select(point => point.transform.position))
            {
                foreach (var corner in corners)
                {
                    var way = (corner - place).normalized;
                    var camera = place + way * 240f;
                    if (!cloud.Raycast(new Ray(place, way), out var edge, 220f)
                        || match.Physics.Raycast(place, way, 245f, Physics.DefaultRaycastLayers))
                        continue;
                    Assert.That(Client.CargoView.IsInSight(match.Physics, camera, place, 250f), Is.False);
                    if (flown++ > 3)
                        continue;
                    match.Throw(0, edge.point - way * 5f, way * 150f);
                    match.Run(0.1f);
                    Assert.That(Vector3.Dot(match.Ships[0].Position - edge.point, way), Is.GreaterThan(5f));
                    Assert.That(match.Rounds.Hull(0), Is.EqualTo(1f));
                }
            }
            Assert.That(flown, Is.GreaterThan(0));
        }

        [Test]
        public void WallsStopThePowers()
        {
            using var match = new Match(TestRoom);
            var pillar = match.Room.GetComponentsInChildren<Collider>().First(part => part.name.StartsWith("Pillar")).bounds;
            var middle = new Vector3(pillar.center.x, 100f, pillar.center.z);
            var reach = Vector3.forward * (pillar.extents.z + 5f);
            Assert.That(2f * reach.z, Is.LessThan(FlightWorld.Tuning.ForceField.Range), "They are near enough.");
            match.Throw(0, middle - reach, Vector3.zero);
            match.Throw(1, middle + reach, Vector3.zero);
            match.Run(0.01f, new ShipInput(default, forceField: true, grapple: true), ShipInput.None);
            Assert.That(match.Simulation.Held(0), Is.Null);
            Assert.That(match.Ships[1].Velocity.magnitude, Is.LessThan(2f));
        }

        [Test]
        public void NobodyReturnsOnTopOfAnOpponent()
        {
            using var match = new Match(TestRoom);
            var start = match.Ships[1].Position;
            match.Throw(1, NearWestWall, Vector3.left * 215f);
            match.Run(0.2f);
            Assert.That(match.Rounds.IsDestroyed(1), Is.True);
            match.Throw(0, start, Vector3.zero);
            match.Run(Hull.ReturnSeconds);
            Assert.That(match.Rounds.IsDestroyed(1), Is.False);
            var apart = Vector3.Distance(match.Ships[0].Position, match.Ships[1].Position);
            Assert.That(apart, Is.InRange(5f, 15f));
            Assert.That(match.Ships[0].Velocity.magnitude, Is.LessThan(1f), "Nothing pushed it away.");
        }

        [Test]
        public void WholeMatchIsPlayed([Values(TestRoom, Mine, Wrecks)] string arena)
        {
            using var match = new Match(arena);
            var starts = match.Ships.Select(ship => ship.Position).ToArray();
            var places = new HashSet<Numerics.Vector3>();
            for (var round = 1; round <= 3; round++)
            {
                places.Add(match.Rounds.Cargo);
                Assert.That(match.Rounds.Found, Is.False);
                match.Throw(1, match.Rounds.Cargo.ToUnity(), Vector3.zero);
                match.Run(0.05f);
                Assert.That((match.Rounds.Carrier, match.Rounds.Found), Is.EqualTo(((int?)1, true)));
                match.Throw(1, match.Rounds.PointB.ToUnity(), Vector3.zero);
                match.Run(0.05f);
                Assert.That(match.Rounds.Score, Is.EqualTo(new[] { 0, round }));
                if (round == 3)
                    break;
                Assert.That(match.Rounds.Phase, Is.EqualTo(RoundPhase.Delivered));
                match.Run(FlightWorld.Tuning.Round.PauseSeconds);
                Assert.That(match.Rounds.Phase, Is.EqualTo(RoundPhase.Hunt));
                for (var player = 0; player < 2; player++)
                    Assert.That(Vector3.Distance(match.Ships[player].Position, starts[player]), Is.LessThan(1f));
            }
            Assert.That(match.Rounds.Phase, Is.EqualTo(RoundPhase.MatchOver));
            Assert.That(places.Count, Is.GreaterThan(1), "The Cargo is not always at the same place.");
        }

        /// <summary>The table in the README of the arenas, which was measured along the way to fly.</summary>
        [TestCase(Mine, new[] { 2, 1, 1, 1, 1, 2 })]
        [TestCase(Wrecks, new[] { 1, 2, 1, 2, 2, 1, 2, 2 })]
        public void CargoGoesToTheFarPointB(string arena, int[] wanted)
        {
            using var world = new FlightWorld(arena: arena);
            var starts = world.Room.GetComponentsInChildren<PointA>().OrderBy(point => point.name).ToArray();
            var goals = world.Room.GetComponentsInChildren<PointB>().OrderBy(point => point.name).ToArray();
            var routes = CargoRoutes.Of(starts, goals);
            Assert.That(routes.Select(route => 1 + Array.FindIndex(goals, goal => goal.transform.position == route.PointB.ToUnity())),
                Is.EqualTo(wanted));
            Assert.That(routes.Shuffled(new System.Random(3)), Is.EquivalentTo(routes));
            Assert.That(routes.Shuffled(new System.Random(3)), Is.Not.EqualTo(routes));
        }

        [Test]
        public void PlacesOfTheTestRoomAreOpenAndFair()
        {
            using var match = new Match(TestRoom);
            foreach (var place in match.Room.GetComponentsInChildren<MonoBehaviour>()
                .Where(marker => marker is PointA || marker is PointB || marker is TeamStart))
            {
                Assert.That(match.Physics.OverlapSphere(place.transform.position, 6f, new Collider[1], Physics.AllLayers,
                    QueryTriggerInteraction.Ignore), Is.EqualTo(place is TeamStart { TeamId: < 2 } ? 1 : 0), place.name);
                if (place is TeamStart)
                    continue;
                var ways = match.Ships.Select(ship => Vector3.Distance(ship.Position, place.transform.position)).ToArray();
                Assert.That(ways[0], Is.EqualTo(ways[1]).Within(0.01f), place.name);
            }
        }

        private static float HullAfter(Vector3 place, Vector3 velocity)
        {
            using var match = new Match(TestRoom);
            match.Throw(0, place, velocity);
            match.Run(0.8f);
            return match.Rounds.Hull(0);
        }

        /// <summary>Two players at the starts of the arena. Without Engines nothing slows a Ship down.</summary>
        private sealed class Match : IDisposable
        {
            private readonly FlightWorld world;

            public Match(string arena, FlightModel model = FlightModel.Hover)
            {
                world = new FlightWorld(ships: 2, arena: arena);
                var starts = Room.GetComponentsInChildren<TeamStart>().OrderBy(start => start.TeamId).ToArray();
                for (var player = 0; player < 2; player++)
                    Put(player, starts[player].transform.position, starts[player].transform.rotation, Vector3.zero);
                Simulation = new MatchSimulation(
                    Physics, FlightWorld.TuningWith(tuning => tuning.Flight.Braking = 1f), Ships, model,
                    new MatchPlan(new[] { 0, 1 }, CargoRoutes.Of(
                        Room.GetComponentsInChildren<PointA>(), Room.GetComponentsInChildren<PointB>())));
            }

            public MatchSimulation Simulation { get; }
            public IRounds Rounds => Simulation.Rounds;
            public IReadOnlyList<ShipBody> Ships => world.Simulation.Ships;
            public GameObject Room => world.Room;
            public PhysicsScene Physics => world.Ship.gameObject.scene.GetPhysicsScene();

            public void Throw(int player, Vector3 place, Vector3 velocity) =>
                Put(player, place, Quaternion.identity, velocity);

            private void Put(int player, Vector3 place, Quaternion rotation, Vector3 velocity)
            {
                var body = Ships[player].GetComponent<Rigidbody>();
                body.position = place;
                body.rotation = rotation;
                body.linearVelocity = velocity;
                body.angularVelocity = Vector3.zero;
            }

            public void Run(float seconds, Action afterEachTick = null) =>
                Run(seconds, ShipInput.None, ShipInput.None, afterEachTick);

            public void Run(float seconds, ShipInput first, ShipInput second, Action afterEachTick = null)
            {
                for (var i = FlightWorld.Ticks(seconds); i > 0; i--)
                {
                    Simulation.Step(new[] { first, second });
                    afterEachTick?.Invoke();
                }
            }

            public void Dispose() => world.Dispose();
        }
    }
}
