using System.Collections.Generic;
using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterburn.Sim.Tests
{
    /// <summary>What only the wreck graveyard has: thin plates, clouds, and an edge that nobody sees.</summary>
    public sealed class WreckTests
    {
        private const string Prefab = "Arenas/Arena Wrecks.prefab";

        // In metres. The invisible edge is a cylinder under a dome.
        private const float EdgeRadius = 660f;
        private const float EdgeHeight = 300f;

        /// <summary>
        /// The open loop around the wrecks, one place every 15 degrees: 3.3 km, with 22 m of room and no turn
        /// sharper than a radius of 137 m.
        /// </summary>
        private static readonly Vector3[] OpenLoop =
        {
            new Vector3(522f, 72f, 0f), new Vector3(509f, 68f, 136f), new Vector3(456f, 78f, 263f),
            new Vector3(371f, 82f, 371f), new Vector3(260f, 74f, 450f), new Vector3(133f, 65f, 496f),
            new Vector3(0f, 66f, 509f), new Vector3(-133f, 74f, 498f), new Vector3(-260f, 82f, 451f),
            new Vector3(-372f, 90f, 372f), new Vector3(-456f, 87f, 263f), new Vector3(-506f, 80f, 136f),
            new Vector3(-521f, 72f, 0f), new Vector3(-506f, 47f, -135f), new Vector3(-456f, 34f, -263f),
            new Vector3(-372f, 83f, -372f), new Vector3(-263f, 97f, -456f), new Vector3(-136f, 88f, -506f),
            new Vector3(0f, 79f, -522f), new Vector3(135f, 73f, -502f), new Vector3(255f, 54f, -441f),
            new Vector3(364f, 35f, -364f), new Vector3(450f, 44f, -260f), new Vector3(507f, 52f, -136f),
        };

        /// <summary>Places in the middle of ducts and of a gallery, each with one a little further along.</summary>
        private static readonly (Vector3 from, Vector3 to)[] InTheDucts =
        {
            (new Vector3(-190.1f, -40.5f, -1.5f), new Vector3(-192.6f, -39.6f, 4.5f)),
            (new Vector3(471.9f, 24.2f, 150f), new Vector3(470.1f, 28.5f, 156f)),
            (new Vector3(436.5f, 63.2f, 198.3f), new Vector3(430.5f, 64.4f, 198.1f)),
            (new Vector3(-186f, 48f, 389.1f), new Vector3(-192f, 47.9f, 392.2f)),
            (new Vector3(-246f, 18.9f, 358.5f), new Vector3(-249f, 17.4f, 355.5f)),
            (new Vector3(73.4f, -139.5f, 115.5f), new Vector3(76.2f, -136.1f, 121.5f)),
        };

        // The same for every flight model and speed, and slow to find.
        private (Vector3 middle, Vector3 normal)[] thinPlates;

        /// <summary>The room that the arena has for speed: a pilot who follows the loop never has to slow down.</summary>
        [Test]
        public void ShipStaysSupersonicAroundTheOpenLoop()
        {
            const float DashBelow = 170f;
            using var world = ArenaWorld.Create(Prefab, FlightModel.GripDrift, FlightWorld.Tuning.SpeedLimit);
            var along = 0f;
            var dashes = 0;
            var before = OnLoop(0.2f) - OnLoop(0f);
            world.Throw(OnLoop(0f), Quaternion.LookRotation(before), before.normalized * FlightWorld.Tuning.GripDrift.MaxSpeed);
            for (var tick = 0; tick < FlightWorld.Ticks(30f) && along < OpenLoop.Length; tick++)
            {
                var ship = world.Ship;
                while (Vector3.Distance(OnLoop(along + 0.02f), ship.Position) < Vector3.Distance(OnLoop(along), ship.Position))
                    along += 0.02f;
                var speed = ship.Velocity.magnitude;
                // Looks about 0.4 s ahead, and steers as hard as the place is off.
                var aim = Quaternion.Inverse(ship.Rotation) * (OnLoop(along + speed * 0.4f / 137f) - ship.Position);
                var dash = speed < DashBelow && world.Simulation.DashSecondsLeft(0) <= 0f;
                dashes += dash ? 1 : 0;
                world.RunBetweenWalls(new ShipInput(
                    default, 0f, Steer(aim.y, aim.z), dash: dash, rightTrigger: 1f,
                    stick: new System.Numerics.Vector2(Steer(aim.x, aim.z), dash ? 1f : 0f)), 1f / FlightWorld.Tuning.TicksPerSecond);
                Assert.That(world.Simulation.IsSupersonic(0), $"Too slow at {ship.Position}.");
                Assert.That(world.Physics().OverlapSphere(
                    ship.Position, 10f, new Collider[1], ArenaWorld.Walls, QueryTriggerInteraction.Ignore), Is.Zero, $"Too close to a wall at {ship.Position}.");
            }
            Assert.That(along, Is.GreaterThanOrEqualTo(OpenLoop.Length), "It did not get around.");
            Assert.That(dashes, Is.InRange(1, 4), "A Dash lasts long here.");

            static float Steer(float aside, float ahead) => Mathf.Clamp(Mathf.Atan2(aside, ahead) * Mathf.Rad2Deg / 12f, -1f, 1f);
        }

        /// <summary>A smooth line through the places. At 1 it is at the second one.</summary>
        private static Vector3 OnLoop(float place)
        {
            var from = Mathf.FloorToInt(place);
            var t = place - from;
            var (a, b, c, d) = (At(from - 1), At(from), At(from + 1), At(from + 2));
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));

            static Vector3 At(int index) => OpenLoop[(index % OpenLoop.Length + OpenLoop.Length) % OpenLoop.Length];
        }

        /// <summary>
        /// A flip in a tube of 17 m: the walls bring the camera closer, but the player keeps seeing where the Ship
        /// goes, even when it touches a wall on the way.
        /// </summary>
        [Test]
        public void ViewStaysStillDuringAFlipInADuct([Values(-1f, 0f, 1f)] float side, [Values(-1f, 1f)] float front)
        {
            const float FrameSeconds = 1f / 60f;
            using var world = ArenaWorld.Create(Prefab, FlightModel.Rocket);
            var follow = new GameObject("Camera", typeof(Camera), typeof(FollowCamera)).GetComponent<FollowCamera>();
            SceneManager.MoveGameObjectToScene(follow.gameObject, world.Ship.gameObject.scene);
            var target = new GameObject("Target").transform;
            try
            {
                var narrow = InTheDucts.Count(place => world.Physics().OverlapSphere(
                    place.from, 8.5f, new Collider[1], ArenaWorld.Walls, QueryTriggerInteraction.Ignore) > 0);
                Assert.That(narrow, Is.GreaterThan(InTheDucts.Length / 2), "Most of these places are not in a duct.");
                foreach (var (from, to) in InTheDucts)
                {
                    var along = Quaternion.LookRotation(to - from);
                    world.Throw(from, along, Vector3.zero);
                    world.Run(ShipInput.None, FlightWorld.Tuning.Rocket.FlipCooldown);
                    world.Throw(from, along, along * Vector3.forward * FlightWorld.Tuning.Rocket.MaxSpeed);
                    target.SetPositionAndRotation(from, along);
                    follow.Snap(target, FlightWorld.Tuning.Camera);
                    var view = follow.transform.rotation;
                    world.Step(new ShipInput(
                        default, stick: new System.Numerics.Vector2(side, side == 0f ? front : 0f), flip: true));
                    Assert.That(world.Simulation.IsFlipping(0));
                    var turned = 0f;
                    while (world.Simulation.IsFlipping(0))
                    {
                        world.Run(ShipInput.None, FrameSeconds);
                        target.SetPositionAndRotation(world.Ship.Position, world.Ship.Rotation);
                        turned = Mathf.Max(turned, Quaternion.Angle(along, target.rotation));
                        follow.Follow(target, FlightWorld.Tuning, FrameSeconds, false, world.Ship.Velocity,
                            FlightModel.Rocket, flipping: true);
                        var camera = follow.transform.position;
                        Assert.That(Quaternion.Angle(view, follow.transform.rotation), Is.LessThan(8f), $"At {camera}.");
                        Assert.That(world.Physics().Linecast(target.position, camera, ArenaWorld.Walls), Is.False, $"{camera} is behind a wall.");
                    }
                    Assert.That(turned, Is.GreaterThan(170f), $"It did not flip at {from}.");
                    Assert.That(Quaternion.Angle(along, world.Ship.Rotation), Is.LessThan(10f), $"It did not come back at {from}.");
                }
            }
            finally
            {
                Object.DestroyImmediate(target.gameObject);
            }
        }

        /// <summary>
        /// A Dash straight at a plate, as fast as it gets with and without the speed limit. A Ship moves up to
        /// 4 m per tick here, and many plates are thinner than that.
        /// </summary>
        [Test]
        public void ThinPlateStopsADash(
            [ValueSource(typeof(FlightModels), nameof(FlightModels.Offered))] FlightModel model,
            [Values(0f, 150f, 285f)] float speedBefore)
        {
            const float Run = 45f;
            const float FlightSeconds = 0.6f;
            using var world = ArenaWorld.Create(Prefab, model, dashCooldown: FlightSeconds);
            var pilot = new ArenaWorld.Pilot(23);
            thinPlates ??= ThinPlates(world, Run + 10f).OrderBy(_ => pilot.Next(int.MaxValue)).Take(60).ToArray();
            var tested = 0;
            foreach (var (middle, normal) in thinPlates)
            {
                world.Throw(middle + normal * Run, Quaternion.LookRotation(-normal), -normal * speedBefore);
                Assert.That(world.Simulation.DashSecondsLeft(0), Is.Zero, "The Dash has to be ready again.");
                var forward = new ShipInput(
                    new System.Numerics.Vector3(0f, 0f, 1f), 0f, 0f, dash: true, rightTrigger: 1f,
                    stick: new System.Numerics.Vector2(0f, 1f));
                world.RunBetweenWalls(forward, 1f / 120f);
                world.RunBetweenWalls(forward.WithoutPresses(), FlightSeconds);
                Assert.That(world.IsOpen(world.Ship.Position), $"In the plate at {middle}.");
                tested++;
            }
            Assert.That(tested, Is.EqualTo(60));
        }

        /// <summary>
        /// Two wrecks lean against each other here and leave a crevice. A Ship that is pressed into it can go
        /// through neither of them, but along both.
        /// </summary>
        [Test]
        public void ShipSlidesAlongACrevice()
        {
            using var world = ArenaWorld.Create(Prefab, FlightModel.Hover);
            var start = new Vector3(32.43f, 6.91f, 369.32f);
            var body = world.Ship.GetComponent<Rigidbody>();
            // Only the rule against steps through a wall is left.
            body.detectCollisions = false;
            world.Throw(start, Quaternion.identity, Vector3.zero);
            var into = new Vector3(10f, 21f, 64f);
            for (var tick = 0; tick < 12; tick++)
            {
                body.linearVelocity = into;
                var before = world.Ship.Position;
                Assert.That(
                    world.Physics().Linecast(before, before + into * world.Simulation.TickSeconds, ArenaWorld.Walls),
                    $"No wall in the way at {before}.");
                world.Step(ShipInput.None);
                Assert.That(world.Physics().Linecast(before, world.Ship.Position, ArenaWorld.Walls), Is.False);
            }
            Assert.That(Vector3.Distance(start, world.Ship.Position), Is.GreaterThan(4f));
        }

        [Test]
        public void NobodyLeavesThroughTheInvisibleEdge(
            [ValueSource(typeof(FlightModels), nameof(FlightModels.Offered))] FlightModel model,
            [Values(215f, 500f)] float speed)
        {
            using var world = ArenaWorld.Create(Prefab, model);
            var pilot = new ArenaWorld.Pilot(29);
            var limit = world.Room.GetComponentsInChildren<Collider>().Single(part => part.name == "Collider_Limit");
            var near = new Collider[4];
            var arrived = 0;
            for (var flight = 0; flight < 60; flight++)
            {
                var around = Quaternion.Euler(0f, flight * 6f, 0f);
                // Close to the edge, then outwards, and every third time up into the dome.
                var from = around * new Vector3(0f, 100f, limit.bounds.extents.x - 90f);
                var towards = around * (flight % 3 == 0 ? new Vector3(0f, 1f, 0.4f) : new Vector3(0f, -0.1f, 1f)).normalized;
                if (!world.IsOpen(from))
                    continue;
                world.Throw(from, around, towards * speed);
                var gotThere = false;
                world.RunBetweenWalls(pilot.Input(dash: true), 1f, () =>
                {
                    var place = world.Ship.Position;
                    var count = world.Physics().OverlapSphere(place, 5f, near, ArenaWorld.Walls, QueryTriggerInteraction.Ignore);
                    gotThere |= near.Take(count).Contains(limit);
                    Assert.That(new Vector2(place.x, place.z).magnitude, Is.LessThan(EdgeRadius));
                    Assert.That(place.y, Is.LessThan(EdgeHeight));
                });
                arrived += gotThere ? 1 : 0;
            }
            TestContext.WriteLine($"{arrived} flights got to the edge.");
            Assert.That(arrived, Is.GreaterThan(45));
        }

        [Test]
        public void NobodySeesTheEdgeAndNothingStopsAShipInACloud()
        {
            var arena = FlightWorld.Load<GameObject>(Prefab);
            var parts = arena.GetComponentsInChildren<Transform>();
            Assert.That(parts.Single(part => part.name == "Collider_Limit").GetComponent<Renderer>(), Is.Null);
            var cloud = parts.Single(part => part.name == "Cloud");
            Assert.That(cloud.GetComponent<Renderer>(), Is.Not.Null);
            Assert.That(cloud.GetComponent<Collider>(), Is.Null);
        }

        /// <summary>The middle of every plate that is at most 3 m thick, has some size, and room in front.</summary>
        private static List<(Vector3 middle, Vector3 normal)> ThinPlates(FlightWorld world, float room)
        {
            var mesh = world.Room.GetComponentsInChildren<MeshCollider>().Single(part => part.name == "Collider_Walls").sharedMesh;
            var corners = mesh.vertices;
            var faces = mesh.triangles;
            var plates = new List<(Vector3, Vector3)>();
            for (var i = 0; i < faces.Length; i += 3)
            {
                var a = corners[faces[i]];
                var cross = Vector3.Cross(corners[faces[i + 1]] - a, corners[faces[i + 2]] - a);
                if (cross.magnitude < 20f)
                    continue;
                var normal = cross.normalized;
                var middle = (a + corners[faces[i + 1]] + corners[faces[i + 2]]) / 3f;
                if (!world.Physics().SphereCast(middle + normal * 4f, 3f, normal, out _, room, ArenaWorld.Walls)
                    && world.IsOpen(middle + normal) && world.IsOpen(middle - normal * 3f))
                    plates.Add((middle, normal));
            }
            return plates;
        }
    }
}
