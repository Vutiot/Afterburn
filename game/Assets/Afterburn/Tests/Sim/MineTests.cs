using System;
using System.Collections.Generic;
using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Afterburn.Sim.Tests
{
    /// <summary>The mine is a thin surface around open space, so one wrong face would be a way out.</summary>
    public sealed class MineTests
    {
        private const string Prefab = "Arenas/Arena Mine.prefab";
        private const float FrameSeconds = 1f / 60f;

        // The rock only. Ships are on another layer here.
        private const int Rock = 1;
        private const int ShipLayer = 2;

        [Test]
        public void RockIsClosedAndEveryFaceLooksInside()
        {
            var edges = new Dictionary<(Vector3Int, Vector3Int), int>();
            foreach (var (a, b, c) in Faces(Load().GetComponentsInChildren<MeshCollider>().Select(part => part.sharedMesh)))
            {
                foreach (var edge in new[] { (a, b), (b, c), (c, a) })
                    edges[edge] = edges.TryGetValue(edge, out var count) ? count + 1 : 1;
            }
            // Two neighbours go along their common edge in opposite directions.
            Assert.That(edges.Count(edge =>
                !edges.TryGetValue((edge.Key.Item2, edge.Key.Item1), out var other) || other != edge.Value), Is.Zero);
        }

        [Test]
        public void EveryVisibleRockStopsAShip()
        {
            var mine = Load();
            var solid = Corners(mine.GetComponentsInChildren<MeshCollider>().Select(part => part.sharedMesh));
            // The thin lights sit on the rock, and a Ship passes through them.
            var visible = Corners(mine.GetComponentsInChildren<MeshFilter>()
                .Where(part => !part.name.StartsWith("Neon")).Select(part => part.sharedMesh));
            Assert.That(visible, Is.Not.Empty);
            Assert.That(visible.SetEquals(solid));

            static HashSet<Vector3Int> Corners(IEnumerable<Mesh> meshes) =>
                new HashSet<Vector3Int>(Faces(meshes).SelectMany(face => new[] { face.a, face.b, face.c }));
        }

        [Test]
        public void MineHasAllThePlacesThatTheGameLooksFor()
        {
            var mine = Load();
            Assert.That(mine.GetComponentsInChildren<TeamStart>().Select(start => start.TeamId), Is.EquivalentTo(new[] { 0, 1 }));
            Assert.That(mine.GetComponentsInChildren<PointA>(), Has.Length.EqualTo(6));
            Assert.That(mine.GetComponentsInChildren<PointB>(), Has.Length.EqualTo(2));
            var floor = mine.GetComponentsInChildren<ArenaFloor>().Single();
            Assert.That(floor.GetComponent<Collider>(), Is.Not.Null);
        }

        [Test]
        public void EveryPlaceIsInOpenSpace()
        {
            using var world = InTheMine(FlightModel.Hover);
            foreach (var place in Places(world))
            {
                Assert.That(IsInside(world, place));
                Assert.That(world.Physics().OverlapSphere(
                    place, 10f, new Collider[1], Rock, QueryTriggerInteraction.Ignore), Is.Zero);
            }
        }

        /// <summary>
        /// Many hard hits, half of them at edges of the rock, where tunnels start and columns stand. Without
        /// the speed limit, one Dash after another gives the highest of these speeds.
        /// </summary>
        [Test]
        public void ShipNeverPassesThroughTheRock([Values] FlightModel model, [Values(220f, 370f, 500f)] float speed)
        {
            using var world = InTheMine(model);
            var pilot = new Pilot(11);
            var walls = world.Room.GetComponentsInChildren<MeshCollider>().Select(part => part.sharedMesh).ToArray();
            var corners = walls.SelectMany(mesh => mesh.vertices).ToArray();
            var hits = 0;
            foreach (var place in Places(world))
            {
                world.Throw(place, Quaternion.identity, Vector3.zero);
                for (var flight = 0; flight < 25; flight++)
                {
                    var from = world.Ship.Position;
                    var towards = pilot.Direction();
                    for (var i = 0; i < 200 && flight % 2 == 0; i++)
                    {
                        var corner = corners[pilot.Next(corners.Length)];
                        if (!world.Physics().Linecast(from, Vector3.Lerp(corner, from, 0.01f), Rock))
                            towards = (corner - from).normalized;
                    }
                    // Its rotation stays: turning at once would put a wing into the rock.
                    world.Throw(from, world.Ship.Rotation, towards * speed);
                    var before = world.Ship.Velocity;
                    world.Run(pilot.Input(dash: false), 0.4f, () =>
                    {
                        if ((world.Ship.Velocity - before).magnitude > 30f)
                            hits++;
                        before = world.Ship.Velocity;
                    });
                    Assert.That(IsInside(world, world.Ship.Position), $"Left the mine from {from} towards {towards}.");
                }
            }
            TestContext.WriteLine($"{hits} hard hits.");
            Assert.That(hits, Is.GreaterThan(50));
        }

        /// <summary>A Ship that keeps pushing and turning at the rock used to slip through it after a while.</summary>
        [Test]
        public void ShipNeverSlipsThroughTheRockItPushesAgainst([Values] FlightModel model)
        {
            using var world = InTheMine(model);
            var pilot = new Pilot(3);
            foreach (var place in Places(world))
            {
                world.Throw(place, Quaternion.identity, Vector3.zero);
                for (var part = 0; part < 30; part++)
                {
                    world.Run(pilot.Input(dash: true), 0.5f);
                    Assert.That(IsInside(world, world.Ship.Position), $"Left the mine at {world.Ship.Position}.");
                }
            }
        }

        [Test]
        public void AStepThroughAWallIsUndone()
        {
            using var world = InTheMine(FlightModel.Hover);
            var body = world.Ship.GetComponent<Rigidbody>();
            // Without this, physics does what it does in the rare cases where it fails.
            body.detectCollisions = false;
            var start = world.Ship.Position;
            for (var tick = 0; tick < 240; tick++)
            {
                body.linearVelocity = Vector3.right * 370f;
                world.Step(ShipInput.None);
                Assert.That(IsInside(world, world.Ship.Position));
            }
            Assert.That(Vector3.Distance(start, world.Ship.Position), Is.GreaterThan(20f), "It did not get to a wall.");
        }

        [Test]
        public void NothingHidesTheShipFromTheCamera([Values] FlightModel model)
        {
            using var world = InTheMine(model);
            var pilot = new Pilot(5);
            var follow = new GameObject("Camera", typeof(Camera), typeof(FollowCamera)).GetComponent<FollowCamera>();
            SceneManager.MoveGameObjectToScene(follow.gameObject, world.Ship.gameObject.scene);
            var target = new GameObject("Target").transform;
            var physics = world.Physics();
            var closerThanUsual = 0;
            var frames = 0;
            var jumps = 0;
            try
            {
                foreach (var place in Places(world))
                {
                    world.Throw(place, Quaternion.identity, Vector3.zero);
                    target.SetPositionAndRotation(place, Quaternion.identity);
                    follow.Snap(target, FlightWorld.Tuning.Camera);
                    var before = Vector3.Distance(place, follow.transform.position);
                    for (var frame = 0; frame < 900; frame++)
                    {
                        if (frame % 30 == 0)
                            pilot.Steer(dash: true);
                        world.Run(pilot.Steering, FrameSeconds);
                        target.SetPositionAndRotation(world.Ship.Position, world.Ship.Rotation);
                        follow.Follow(target, FlightWorld.Tuning, FrameSeconds, false, world.Ship.Velocity, model);

                        var camera = follow.transform.position;
                        Assert.That(physics.Linecast(target.position, camera, Rock), Is.False, $"{camera} is behind rock.");
                        Assert.That(IsInside(world, camera), $"{camera} is in the rock.");
                        var distance = Vector3.Distance(target.position, camera);
                        Assert.That(distance, Is.GreaterThan(2.5f), "It is in the Ship.");
                        Assert.That(distance - before, Is.LessThan(1f), "It jumped back.");
                        if (distance < 11f)
                            closerThanUsual++;
                        if (before - distance > 2f)
                            jumps++;
                        before = distance;
                        frames++;
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(target.gameObject);
            }
            Assert.That(closerThanUsual, Is.GreaterThan(100), "The camera never met any rock.");
            // It has to come closer when a rock comes between, but this must not become a tremble.
            Assert.That(jumps / (frames * FrameSeconds), Is.LessThan(1f), "Jumps per second.");
        }

        private static GameObject Load() => FlightWorld.Load<GameObject>(Prefab);

        private static FlightWorld InTheMine(FlightModel model)
        {
            var world = new FlightWorld(
                arena: Prefab, model: model, tuning: FlightWorld.TuningWith(tuning => tuning.SpeedLimit = 0f));
            world.Ship.gameObject.layer = ShipLayer;
            return world;
        }

        private static Vector3[] Places(FlightWorld world) => world.Room
            .GetComponentsInChildren<MonoBehaviour>().Where(marker => marker is TeamStart || marker is PointA || marker is PointB)
            .Select(marker => marker.transform.position).ToArray();

        /// <summary>From inside, the first face in any direction looks here. From the rock, it looks away.</summary>
        private static bool IsInside(FlightWorld world, Vector3 place)
        {
            // Odd directions, not along any edge. One of them may still meet one.
            var directions = new[]
            {
                new Vector3(0.31f, 0.93f, 0.17f), new Vector3(-0.83f, 0.29f, 0.47f), new Vector3(0.13f, -0.89f, -0.43f),
            };
            return directions.Count(direction =>
            {
                Physics.queriesHitBackfaces = true;
                var found = world.Physics().Raycast(place, direction, out var nearest, 5000f, Rock);
                Physics.queriesHitBackfaces = false;
                return found && world.Physics().Raycast(place, direction, out var facing, 5000f, Rock)
                    && facing.distance - nearest.distance < 0.001f;
            }) >= 2;
        }

        private static IEnumerable<(Vector3Int a, Vector3Int b, Vector3Int c)> Faces(IEnumerable<Mesh> meshes)
        {
            foreach (var mesh in meshes)
            {
                // Each part has its own corners, so equal places count as one.
                var places = mesh.vertices.Select(place => Vector3Int.RoundToInt(place * 1000f)).ToArray();
                var corners = mesh.triangles;
                for (var i = 0; i < corners.Length; i += 3)
                    yield return (places[corners[i]], places[corners[i + 1]], places[corners[i + 2]]);
            }
        }

        /// <summary>Pushes hard and turns in all directions, the same way every time.</summary>
        private sealed class Pilot
        {
            private readonly System.Random random;
            private ShipInput steering;

            public Pilot(int seed) => random = new System.Random(seed);

            /// <summary>What it does now. It hands out a press once.</summary>
            public ShipInput Steering
            {
                get
                {
                    var now = steering;
                    steering = steering.WithoutPresses();
                    return now;
                }
            }

            public int Next(int count) => random.Next(count);

            public Vector3 Direction() => new Vector3(Between(-1f, 1f), Between(-1f, 1f), Between(-1f, 1f)).normalized;

            public void Steer(bool dash) => steering = Input(dash);

            public ShipInput Input(bool dash) => new ShipInput(
                new System.Numerics.Vector3(Side(), Side(), 1f), Side(), Side(), dash: dash && Next(2) == 0,
                rightTrigger: 1f, leftTrigger: Next(3) == 0 ? 0.4f : 0f, stick: new System.Numerics.Vector2(Side(), 1f));

            private float Side() => Next(3) - 1;

            private float Between(float least, float most) => Mathf.Lerp(least, most, (float)random.NextDouble());
        }
    }

    internal static class PhysicsOfAWorld
    {
        public static PhysicsScene Physics(this FlightWorld world) => world.Ship.gameObject.scene.GetPhysicsScene();

        public static bool Linecast(this PhysicsScene physics, Vector3 from, Vector3 to, int layers) =>
            physics.Raycast(from, (to - from).normalized, (to - from).magnitude, layers);
    }
}
