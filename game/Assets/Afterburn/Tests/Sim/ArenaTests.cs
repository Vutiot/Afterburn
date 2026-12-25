using System.Collections.Generic;
using System.Linq;
using Afterburn.Arenas.Editor;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterburn.Sim.Tests
{
    /// <summary>
    /// The mine is a thin surface around open space, and the wrecks are many solids in it. In both, one wrong
    /// face would be a way through a wall.
    /// </summary>
    [TestFixture("Arenas/Arena Mine.prefab", 6, "Collider_Walls Collider_Floor")]
    [TestFixture("Arenas/Arena Wrecks.prefab", 8, "Collider_Walls")]
    public sealed class ArenaTests
    {
        private const float FrameSeconds = 1f / 60f;

        private readonly string prefab;
        private readonly int cargoPlaces;
        private readonly string[] closedParts;

        /// <param name="prefab">The arena.</param>
        /// <param name="cargoPlaces">How many places a Cargo can start at.</param>
        /// <param name="closedParts">The colliders that have no open edge when they are taken together.</param>
        public ArenaTests(string prefab, int cargoPlaces, string closedParts)
        {
            this.prefab = prefab;
            this.cargoPlaces = cargoPlaces;
            this.closedParts = closedParts.Split(' ');
        }

        [Test]
        public void WallsAreClosedAndNeighboursLookTheSameWay()
        {
            var edges = new Dictionary<(Vector3Int, Vector3Int), int>();
            var closed = Load().GetComponentsInChildren<MeshCollider>().Where(part => closedParts.Contains(part.name)).ToArray();
            Assert.That(closed, Has.Length.EqualTo(closedParts.Length));
            foreach (var (a, b, c) in ArenaWorld.Faces(closed.Select(part => part.sharedMesh)))
            {
                foreach (var edge in new[] { (a, b), (b, c), (c, a) })
                    edges[edge] = edges.TryGetValue(edge, out var count) ? count + 1 : 1;
            }
            // Two neighbours go along their common edge in opposite directions.
            Assert.That(edges.Count(edge =>
                !edges.TryGetValue((edge.Key.Item2, edge.Key.Item1), out var other) || other != edge.Value), Is.Zero);
        }

        [Test]
        public void NoSolidIsInsideOutOrThereTwice()
        {
            var faces = ArenaWorld.Faces(Load().GetComponentsInChildren<MeshCollider>().Select(part => part.sharedMesh))
                .Select(face => ArenaSolids.Face(face.a, face.b, face.c)).ToArray();
            Assert.That(ArenaSolids.FindDouble(faces), Is.Null);
            Assert.That(ArenaSolids.FindTurned(faces), Is.Empty);
            Assert.That(ArenaSolids.FindProblem(faces), Is.Null);
        }

        [Test]
        public void EveryVisibleWallStopsAShip()
        {
            var arena = Load();
            // The round edge of an arena is invisible, and nobody gets to what lies behind it.
            var walls = arena.GetComponentsInChildren<MeshCollider>().Where(part => part.name != "Cloud").ToLookup(part => part.name == "Collider_Limit", part => part.sharedMesh);
            var edge = walls[true].Select(mesh => mesh.bounds.extents.x * 1000f).DefaultIfEmpty(float.PositiveInfinity).Single();
            var solid = Corners(walls[false]);
            // The thin lights sit on the walls, and a Ship passes through them, as through clouds.
            var visible = Corners(arena.GetComponentsInChildren<MeshFilter>()
                .Where(part => !part.name.StartsWith("Neon") && !part.name.StartsWith("Cloud")).Select(part => part.sharedMesh));
            Assert.That(visible, Is.Not.Empty);
            Assert.That(visible.SetEquals(solid));

            HashSet<Vector3Int> Corners(IEnumerable<Mesh> meshes) =>
                new HashSet<Vector3Int>(ArenaWorld.Faces(meshes).SelectMany(face => new[] { face.a, face.b, face.c })
                    .Where(corner => new Vector2(corner.x, corner.z).magnitude < edge));
        }

        [Test]
        public void ArenaHasAllThePlacesThatTheGameLooksFor()
        {
            var arena = Load();
            Assert.That(arena.GetComponentsInChildren<TeamStart>().Select(start => start.TeamId), Is.EquivalentTo(new[] { 0, 1, 2, 3 }));
            Assert.That(arena.GetComponentsInChildren<PointA>(), Has.Length.EqualTo(cargoPlaces));
            Assert.That(arena.GetComponentsInChildren<PointB>(), Has.Length.EqualTo(2));
            var floor = arena.GetComponentsInChildren<ArenaFloor>().Single();
            Assert.That(floor.GetComponent<Collider>(), Is.Not.Null);
        }

        [Test]
        public void ThereIsAWallInEveryDirection()
        {
            using var world = ArenaWorld.Create(prefab, FlightModel.Hover);
            var pilot = new ArenaWorld.Pilot(17);
            foreach (var place in world.Places())
            {
                for (var i = 0; i < 2000; i++)
                {
                    var direction = pilot.Direction();
                    Assert.That(world.Physics().Raycast(place, direction, 5000f, ArenaWorld.Walls), $"{place} towards {direction}");
                }
            }
        }

        [Test]
        public void EveryPlaceIsInOpenSpace()
        {
            using var world = ArenaWorld.Create(prefab, FlightModel.Hover);
            foreach (var place in world.Places())
            {
                Assert.That(world.IsOpen(place));
                Assert.That(world.Physics().OverlapSphere(
                    place, 10f, new Collider[1], ArenaWorld.Walls, QueryTriggerInteraction.Ignore), Is.Zero);
            }
        }

        /// <summary>
        /// Many hard hits, half of them at edges, where tunnels start and columns stand. Without
        /// the speed limit, one Dash after another gives the highest of these speeds.
        /// </summary>
        [Test]
        public void ShipNeverPassesThroughAWall(
            [ValueSource(typeof(FlightModels), nameof(FlightModels.Offered))] FlightModel model,
            [Values(220f, 370f, 500f)] float speed)
        {
            using var world = ArenaWorld.Create(prefab, model);
            var pilot = new ArenaWorld.Pilot(11);
            var corners = world.Room.GetComponentsInChildren<MeshCollider>().SelectMany(part => part.sharedMesh.vertices).ToArray();
            const float FlightSeconds = 0.4f;
            var hits = 0;
            foreach (var place in world.Places())
            {
                world.Throw(place, Quaternion.identity, Vector3.zero);
                for (var flight = 0; flight < 25; flight++)
                {
                    var from = world.Ship.Position;
                    var towards = pilot.Direction();
                    var near = flight % 2 == 0
                        ? corners.Where(corner => (corner - from).sqrMagnitude < FlightSeconds * speed * FlightSeconds * speed).ToArray()
                        : System.Array.Empty<Vector3>();
                    for (var i = 0; i < 200 && near.Length > 0; i++)
                    {
                        var corner = near[pilot.Next(near.Length)];
                        if (world.Physics().Linecast(from, Vector3.Lerp(corner, from, 0.01f), ArenaWorld.Walls))
                            continue;
                        towards = (corner - from).normalized;
                        break;
                    }
                    // Its rotation stays: turning at once would put a wing into the wall.
                    world.Throw(from, world.Ship.Rotation, towards * speed);
                    var before = world.Ship.Velocity;
                    world.RunBetweenWalls(pilot.Input(dash: false), FlightSeconds, () =>
                    {
                        if ((world.Ship.Velocity - before).magnitude > 30f)
                            hits++;
                        before = world.Ship.Velocity;
                    });
                    Assert.That(world.IsOpen(world.Ship.Position), $"In a wall from {from} towards {towards}.");
                }
            }
            TestContext.WriteLine($"{hits} hard hits.");
            Assert.That(hits, Is.GreaterThan(50));
        }

        /// <summary>
        /// A Ship that keeps pushing and turning at a wall used to slip through it after a while. Undoing the
        /// step must not hold it there either.
        /// </summary>
        [Test]
        public void ShipNeverSlipsThroughAWallThatItPushesAgainst(
            [ValueSource(typeof(FlightModels), nameof(FlightModels.Offered))] FlightModel model)
        {
            using var world = ArenaWorld.Create(prefab, model);
            var pilot = new ArenaWorld.Pilot(3);
            var before = Vector3.zero;
            var held = 0;
            var longest = 0;
            foreach (var place in world.Places())
            {
                world.Throw(place, Quaternion.identity, Vector3.zero);
                for (var part = 0; part < 30; part++)
                {
                    world.RunBetweenWalls(pilot.Input(dash: true), 0.5f, () =>
                    {
                        // Not one that rests in a corner: it has speed, and still stays where it was.
                        held = world.Ship.Position == before && world.Ship.Velocity.magnitude > 5f ? held + 1 : 0;
                        longest = Mathf.Max(longest, held);
                        before = world.Ship.Position;
                    });
                    Assert.That(world.IsOpen(world.Ship.Position), $"In a wall at {world.Ship.Position}.");
                }
            }
            TestContext.WriteLine($"Held for {longest} ticks at most.");
            Assert.That(longest, Is.LessThan(FlightWorld.Ticks(0.1f)));
        }

        [Test]
        public void AStepThroughAWallIsUndone()
        {
            using var world = ArenaWorld.Create(prefab, FlightModel.Hover);
            var body = world.Ship.GetComponent<Rigidbody>();
            // Without this, physics does what it does in the rare cases where it fails.
            body.detectCollisions = false;
            var start = world.Ship.Position;
            for (var tick = 0; tick < 240; tick++)
            {
                body.linearVelocity = Vector3.right * 370f;
                var before = world.Ship.Position;
                world.Step(ShipInput.None);
                Assert.That(world.Physics().Linecast(before, world.Ship.Position, ArenaWorld.Walls), Is.False);
                Assert.That(world.IsOpen(world.Ship.Position));
            }
            Assert.That(Vector3.Distance(start, world.Ship.Position), Is.GreaterThan(20f), "It did not get to a wall.");
        }

        [Test]
        public void NothingHidesTheShipFromTheCamera(
            [ValueSource(typeof(FlightModels), nameof(FlightModels.Offered))] FlightModel model)
        {
            using var world = ArenaWorld.Create(prefab, model);
            var pilot = new ArenaWorld.Pilot(5);
            var follow = new GameObject("Camera", typeof(Camera), typeof(FollowCamera)).GetComponent<FollowCamera>();
            SceneManager.MoveGameObjectToScene(follow.gameObject, world.Ship.gameObject.scene);
            var target = new GameObject("Target").transform;
            // Where the camera would be without any walls.
            var empty = EditorSceneManager.NewPreviewScene();
            var usual = new GameObject("Usual", typeof(Camera), typeof(FollowCamera)).GetComponent<FollowCamera>();
            SceneManager.MoveGameObjectToScene(usual.gameObject, empty);
            var physics = world.Physics();
            var closerThanUsual = 0;
            var frames = 0;
            var jumps = 0;
            var swings = 0;
            var inTheShip = 0;
            try
            {
                foreach (var place in world.Places())
                {
                    world.Throw(place, Quaternion.identity, Vector3.zero);
                    target.SetPositionAndRotation(place, Quaternion.identity);
                    follow.Snap(target, FlightWorld.Tuning.Camera);
                    usual.Snap(target, FlightWorld.Tuning.Camera);
                    var before = Vector3.Distance(place, follow.transform.position);
                    var aroundBefore = 0f;
                    for (var frame = 0; frame < 900; frame++)
                    {
                        if (frame % 30 == 0)
                            pilot.Steer(dash: true);
                        world.Run(pilot.Steering, FrameSeconds);
                        target.SetPositionAndRotation(world.Ship.Position, world.Ship.Rotation);
                        foreach (var view in new[] { follow, usual })
                            view.Follow(target, FlightWorld.Tuning, FrameSeconds, false, world.Ship.Velocity, model,
                                flipping: world.Simulation.IsFlipping(0));

                        var camera = follow.transform.position;
                        Assert.That(physics.Linecast(target.position, camera, ArenaWorld.Walls), Is.False, $"{camera} is behind a wall.");
                        Assert.That(world.IsOpen(camera), $"{camera} is in a wall.");
                        var distance = Vector3.Distance(target.position, camera);
                        if (distance < 2.5f)
                            inTheShip++;
                        Assert.That(distance - before, Is.LessThan(1f), "It jumped back.");
                        if (distance < 11f)
                            closerThanUsual++;
                        if (before - distance > 2f)
                            jumps++;
                        Assert.That(
                            Vector3.Angle(follow.transform.forward, target.position - camera),
                            Is.LessThan(follow.View.fieldOfView / 2f), "The Ship is out of the picture.");
                        var around = Vector3.SignedAngle(
                            usual.transform.position - target.position, camera - target.position, usual.transform.right);
                        if (Mathf.Abs(around - aroundBefore) > 15f)
                            swings++;
                        aroundBefore = around;
                        before = distance;
                        frames++;
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(target.gameObject);
                EditorSceneManager.ClosePreviewScene(empty);
            }
            Assert.That(closerThanUsual, Is.GreaterThan(100), "The camera never met any wall.");
            // It has to come closer when a wall comes between, but this must not become a tremble.
            Assert.That(jumps / (frames * FrameSeconds), Is.LessThan(1f), "Jumps per second.");
            // A few crevices are so narrow that there is no other place.
            Assert.That(inTheShip / (float)frames, Is.LessThan(0.005f), "Share of the time in the Ship.");
            TestContext.WriteLine($"{inTheShip} frames in the Ship and {swings} jumps around the Ship in {frames * FrameSeconds:F0} s.");
            Assert.That(swings / (frames * FrameSeconds), Is.LessThan(0.2f), "Jumps around the Ship per second.");
        }

        private GameObject Load() => FlightWorld.Load<GameObject>(prefab);
    }
}
