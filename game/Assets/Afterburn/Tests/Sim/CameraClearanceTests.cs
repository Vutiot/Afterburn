using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterburn.Sim.Tests
{
    /// <summary>The Ship looks along +Z, with the camera behind it. Real walls are in ArenaTests.</summary>
    public sealed class CameraClearanceTests
    {
        private const float FrameSeconds = 1f / 60f;
        private Scene scene;
        private FollowCamera follow;
        private Transform ship;

        private static GameTuningData Tuning => FlightWorld.Tuning;

        private Vector3 Camera => follow.transform.position;

        private float Distance => Vector3.Distance(Camera, ship.position);

        [SetUp]
        public void Create()
        {
            scene = EditorSceneManager.NewPreviewScene();
            follow = Add(new GameObject("Camera", typeof(Camera), typeof(FollowCamera))).GetComponent<FollowCamera>();
            follow.View.aspect = 16f / 9f;
            ship = Add(new GameObject("Ship")).transform;
        }

        [TearDown]
        public void Destroy() => EditorSceneManager.ClosePreviewScene(scene);

        [Test]
        public void WallBehindTheShipBringsTheCameraCloserOnTheSameLine()
        {
            follow.Snap(ship, Tuning.Camera);
            var usual = Camera - ship.position;
            var inPicture = (Vector2)follow.View.WorldToViewportPoint(ship.position);
            Wall(new Vector3(0f, 0f, -8f), new Vector3(100f, 100f, 1f));

            Follow(1);

            Assert.That(Camera.z, Is.GreaterThan(-7.5f), "It is in the wall.");
            Assert.That(Vector3.Angle(usual, Camera - ship.position), Is.LessThan(0.1f));
            Assert.That(
                Vector2.Distance(follow.View.WorldToViewportPoint(ship.position), inPicture), Is.LessThan(0.01f));
        }

        [Test]
        public void BackAgainstAWallTheCameraLooksAtTheShipFromAbove()
        {
            Wall(new Vector3(0f, 0f, -3f), new Vector3(100f, 100f, 1f));
            Follow(120);
            Assert.That(Camera.z, Is.GreaterThan(-2.5f));
            Assert.That(Camera.y, Is.GreaterThan(3f));
            ShipIsSeenFromFarEnough();
        }

        [Test]
        public void UnderACeilingTheCameraGoesLower()
        {
            Wall(new Vector3(0f, 1.2f, 0f), new Vector3(100f, 1f, 100f));
            // The usual place is above the Ship, so it is behind this ceiling.
            Follow(120);
            Assert.That(Camera.y, Is.LessThan(0.7f));
            ShipIsSeenFromFarEnough();
        }

        [Test]
        public void CameraSwingsAroundTheShipWithoutAJump()
        {
            follow.Snap(ship, Tuning.Camera);
            Wall(new Vector3(0f, 0f, -4f), new Vector3(100f, 100f, 1f));
            var before = Camera - ship.position;
            for (var frame = 0; frame < 60; frame++)
            {
                Follow(1);
                Assert.That(Vector3.Angle(before, Camera - ship.position), Is.LessThan(12f), "That is a jump.");
                var place = follow.View.WorldToViewportPoint(ship.position);
                Assert.That(place.z, Is.GreaterThan(0f));
                Assert.That(place.y, Is.InRange(0.05f, 0.95f), "The Ship is out of the picture.");
                before = Camera - ship.position;
            }
            ShipIsSeenFromFarEnough();
        }

        /// <summary>A Ship that rests next to a wall gives the camera no other way around a bar.</summary>
        [Test]
        public void CameraDoesNotWaitForGoodInFrontOfABar([Values(30f, 60f, 144f)] float framesPerSecond)
        {
            follow.Snap(ship, Tuning.Camera);
            Wall(new Vector3(0f, 0f, -4f), new Vector3(100f, 100f, 1f));
            // Between the place where the camera is and the first one with room.
            Wall(new Vector3(0f, 1.15f, -1.6f), new Vector3(100f, 0.3f, 0.3f));

            Follow(0.15f);
            Assert.That(Distance, Is.LessThan(4f), "Most bars are gone sooner, and need no jump.");
            Follow(1f);
            ShipIsSeenFromFarEnough();

            void Follow(float seconds)
            {
                for (var frame = Mathf.RoundToInt(seconds * framesPerSecond); frame > 0; frame--)
                    follow.Follow(ship, Tuning, 1f / framesPerSecond, false, Vector3.zero, FlightModel.Hover);
            }
        }

        /// <summary>There is room above and below, and the camera must not go from one to the other.</summary>
        [Test]
        public void CameraStaysOnTheSideWhereItIs()
        {
            var ceiling = Wall(new Vector3(0f, 1.2f, 0f), new Vector3(100f, 1f, 100f));
            Follow(120);
            Assert.That(Camera.y, Is.LessThan(0.7f));

            Object.DestroyImmediate(ceiling);
            Wall(new Vector3(0f, 0f, -4f), new Vector3(100f, 100f, 1f));
            Follow(1);
            var side = Camera.y;
            Follow(120);
            Assert.That(Camera.y, side < 0f ? Is.LessThan(0f) : Is.GreaterThan(0f));
            ShipIsSeenFromFarEnough();
        }

        [Test]
        public void CameraComesBackSlowlyAfterAColumn()
        {
            follow.Snap(ship, Tuning.Camera);
            var usual = Distance;
            var column = Wall(new Vector3(0f, 0f, -7f), new Vector3(2f, 100f, 2f));
            Follow(1);
            Assert.That(Distance, Is.LessThan(6.5f));

            Object.DestroyImmediate(column);
            var before = Distance;
            for (var frame = 0; frame < 120; frame++)
            {
                Follow(1);
                Assert.That(Distance, Is.GreaterThanOrEqualTo(before - 0.001f));
                Assert.That(Distance - before, Is.LessThan(0.6f), "This would be a jump.");
                before = Distance;
            }
            Assert.That(Distance, Is.EqualTo(usual).Within(0.01f));
        }

        [Test]
        public void OtherShipsDoNotPushTheCamera()
        {
            follow.Snap(ship, Tuning.Camera);
            var usual = Camera;
            Wall(new Vector3(0f, 1f, -6f), Vector3.one * 3f).AddComponent<Rigidbody>().isKinematic = true;
            Follow(10);
            Assert.That(Vector3.Distance(Camera, usual), Is.LessThan(0.001f));
        }

        private void ShipIsSeenFromFarEnough()
        {
            Assert.That(Distance, Is.GreaterThan(4f));
            var place = follow.View.WorldToViewportPoint(ship.position);
            Assert.That(place.z, Is.GreaterThan(0f));
            Assert.That(place.x, Is.EqualTo(0.5f).Within(0.05f));
            Assert.That(place.y, Is.InRange(0.05f, 0.95f));
        }

        private void Follow(int frames)
        {
            for (var frame = 0; frame < frames; frame++)
                follow.Follow(ship, Tuning, FrameSeconds, false, Vector3.zero, FlightModel.Hover);
        }

        private GameObject Wall(Vector3 position, Vector3 size)
        {
            var wall = Add(new GameObject("Wall", typeof(BoxCollider)));
            wall.transform.position = position;
            wall.transform.localScale = size;
            Physics.SyncTransforms();
            return wall;
        }

        private GameObject Add(GameObject thing)
        {
            SceneManager.MoveGameObjectToScene(thing, scene);
            return thing;
        }
    }
}
