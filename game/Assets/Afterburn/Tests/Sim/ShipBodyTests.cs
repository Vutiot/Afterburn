using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterburn.Sim.Tests
{
    /// <summary>
    /// The rule against steps through a wall. In all of these the Ship feels no collisions, as in the rare
    /// cases where physics fails.
    /// </summary>
    public sealed class ShipBodyTests
    {
        private FlightWorld world;

        [SetUp]
        public void Create()
        {
            world = new FlightWorld();
            world.Ship.GetComponent<Rigidbody>().detectCollisions = false;
        }

        [TearDown]
        public void Destroy() => world.Dispose();

        [Test]
        public void NoSpeedIntoTheWallsOfACreviceIsLeft([Values(20f, 60f, 120f)] float angle, [Values(-1f, 1f)] float side)
        {
            // The crevice goes along X and becomes narrower towards +Z.
            var walls = new[] { Wall(Vector3.zero, Leaning(-1f)), Wall(Vector3.zero, Leaning(1f)) };
            world.Throw(Vector3.back * 3f, Quaternion.identity, Vector3.zero);
            for (var tick = 0; tick < 60; tick++)
            {
                world.Ship.GetComponent<Rigidbody>().linearVelocity = new Vector3(20f, 10f * side, 60f);
                world.Step(ShipInput.None);
                foreach (var wall in walls)
                    Assert.That(Vector3.Dot(world.Ship.Position, wall), Is.GreaterThan(0f), $"Went through a wall at tick {tick}.");
            }
            Assert.That(world.Ship.Position.x, Is.GreaterThan(5f));
            Assert.That(
                Vector3.ProjectOnPlane(world.Ship.Position, Vector3.right).magnitude, Is.LessThan(1f), "It is not in the crevice.");
            foreach (var wall in walls)
                Assert.That(Vector3.Dot(world.Ship.Velocity, wall), Is.GreaterThan(-0.1f), "It still flies into the wall.");
            Assert.That(world.Ship.Velocity.x, Is.GreaterThan(15f));

            Vector3 Leaning(float up) => Quaternion.Euler(angle / 2f * up, 0f, 0f) * Vector3.up * -up;
        }

        /// <summary>A bend is a crevice too, but across the flight.</summary>
        [Test]
        public void ShipKeepsItsSpeedWhereAWallBends()
        {
            Wall(Vector3.zero, Vector3.up);
            Wall(Vector3.zero, Quaternion.Euler(-10f, 0f, 0f) * Vector3.up);
            world.Throw(new Vector3(0f, 0.01f, -3f), Quaternion.identity, Vector3.zero);
            for (var tick = 0; tick < 12; tick++)
            {
                // Until it gets there, so that one step crosses both walls.
                if (world.Ship.Position.z < -0.6f)
                    world.Ship.GetComponent<Rigidbody>().linearVelocity = new Vector3(0f, -20f, 100f);
                world.Step(ShipInput.None);
                Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(80f), $"Tick {tick}.");
            }
            Assert.That(world.Ship.Position.z, Is.GreaterThan(3f));
            Assert.That(world.Ship.Position.y, Is.GreaterThan(0.5f), "It did not get to the second wall.");
        }

        /// <summary>Far from the middle a position is only exact to 0.06 mm, and behind the wall nothing would stop it.</summary>
        [Test]
        public void ShipThatIsPressedAlongAWallStaysOnItsSide([Values(7f, 33f, 61f)] float leaning)
        {
            var middle = new Vector3(570f, 240f, -610f);
            var normal = Quaternion.Euler(leaning, 40f, 0f) * Vector3.back;
            Wall(middle, normal);
            world.Throw(middle + normal, Quaternion.identity, Vector3.zero);
            for (var tick = 0; tick < 240; tick++)
            {
                var along = Vector3.ProjectOnPlane(new Vector3(tick % 7 - 3f, tick % 5 - 2f, tick % 3 - 1f), normal);
                world.Ship.GetComponent<Rigidbody>().linearVelocity = along * 5f - normal * 200f;
                world.Step(ShipInput.None);
                Assert.That(Vector3.Dot(world.Ship.Position - middle, normal), Is.GreaterThan(0f), $"Tick {tick}.");
            }
        }

        /// <returns>The way it looks, away from the wall.</returns>
        private Vector3 Wall(Vector3 place, Vector3 normal)
        {
            var wall = new GameObject("Wall", typeof(BoxCollider));
            SceneManager.MoveGameObjectToScene(wall, world.Ship.gameObject.scene);
            wall.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);
            wall.transform.localScale = new Vector3(400f, 1f, 400f);
            wall.transform.position = place - normal * 0.5f;
            Physics.SyncTransforms();
            return normal;
        }
    }
}
