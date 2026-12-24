using System;
using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Afterburn.Sim.Tests
{
    /// <summary>What the tests of the real arenas ask of a <see cref="FlightWorld"/>.</summary>
    internal static class ArenaWorld
    {
        // The arena only. Ships are on another layer here.
        public const int Walls = 1;
        private const int ShipLayer = 2;

        // Odd directions, not along any edge. One of them may still meet one.
        private static readonly Vector3[] LookAround =
        {
            new Vector3(0.31f, 0.93f, 0.17f), new Vector3(-0.83f, 0.29f, 0.47f), new Vector3(0.13f, -0.89f, -0.43f),
        };

        /// <summary>Without the speed limit, unless a test sets one.</summary>
        /// <param name="dashCooldown">The game's own by default. In seconds.</param>
        public static FlightWorld Create(string prefab, FlightModel model, float speedLimit = 0f, float? dashCooldown = null)
        {
            var world = new FlightWorld(arena: prefab, model: model, tuning: FlightWorld.TuningWith(tuning =>
            {
                tuning.SpeedLimit = speedLimit;
                tuning.Dash.Cooldown = dashCooldown ?? tuning.Dash.Cooldown;
            }));
            world.Ship.gameObject.layer = ShipLayer;
            return world;
        }

        public static Vector3[] Places(this FlightWorld world) => world.Room
            .GetComponentsInChildren<MonoBehaviour>().Where(marker => marker is TeamStart || marker is PointA || marker is PointB)
            .Select(marker => marker.transform.position).ToArray();

        /// <summary>In open space, the first face in any direction looks here. In a wall, it looks away.</summary>
        public static bool IsOpen(this FlightWorld world, Vector3 place) => LookAround.Count(direction =>
        {
            UnityEngine.Physics.queriesHitBackfaces = true;
            var found = world.Physics().Raycast(place, direction, out var nearest, 5000f, Walls);
            UnityEngine.Physics.queriesHitBackfaces = false;
            return found && world.Physics().Raycast(place, direction, out var facing, 5000f, Walls)
                && facing.distance - nearest.distance < 0.001f;
        }) >= 2;

        /// <summary>
        /// Fails as soon as the Ship crosses a face. Behind a thin plate it would be in open space again.
        /// </summary>
        public static void RunBetweenWalls(this FlightWorld world, ShipInput input, float seconds, Action afterEachTick = null)
        {
            var before = world.Ship.Position;
            world.Run(input, seconds, () =>
            {
                var now = world.Ship.Position;
                Assert.That(world.Physics().Linecast(before, now, Walls), Is.False, $"Went through a wall from {before} to {now}.");
                before = now;
                afterEachTick?.Invoke();
            });
        }

        public static PhysicsScene Physics(this FlightWorld world) => world.Ship.gameObject.scene.GetPhysicsScene();

        public static bool Linecast(this PhysicsScene physics, Vector3 from, Vector3 to, int layers) =>
            physics.Raycast(from, (to - from).normalized, (to - from).magnitude, layers);

        /// <summary>The corners in millimetres. Each part has its own, so equal places count as one.</summary>
        public static IEnumerable<(Vector3Int a, Vector3Int b, Vector3Int c)> Faces(IEnumerable<Mesh> meshes)
        {
            foreach (var mesh in meshes)
            {
                var places = mesh.vertices.Select(place => Vector3Int.RoundToInt(place * 1000f)).ToArray();
                var corners = mesh.triangles;
                for (var i = 0; i < corners.Length; i += 3)
                    yield return (places[corners[i]], places[corners[i + 1]], places[corners[i + 2]]);
            }
        }

        /// <summary>Pushes hard and turns in all directions, the same way every time.</summary>
        public sealed class Pilot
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
                rightTrigger: 1f, leftTrigger: Next(3) == 0 ? 0.4f : 0f, stick: new System.Numerics.Vector2(Side(), 1f),
                flip: dash && Next(2) == 0);

            private float Side() => Next(3) - 1;

            private float Between(float least, float most) => Mathf.Lerp(least, most, (float)random.NextDouble());
        }
    }
}
