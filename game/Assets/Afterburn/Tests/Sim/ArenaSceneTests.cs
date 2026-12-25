using System.Collections.Generic;
using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterburn.Sim.Tests
{
    /// <summary>Every arena that the player can choose. A new one is tested as soon as it can be chosen.</summary>
    [TestFixtureSource(nameof(Scenes))]
    public sealed class ArenaSceneTests
    {
        private readonly string path;
        private Scene scene;

        public ArenaSceneTests(string path) => this.path = path;

        private static IEnumerable<string> Scenes() =>
            ArenaScenes.All.Where(arena => arena.Exists).Select(arena => arena.Scene);

        [OneTimeSetUp]
        public void OpenScene() => scene = EditorSceneManager.OpenPreviewScene(path);

        [OneTimeTearDown]
        public void CloseScene() => EditorSceneManager.ClosePreviewScene(scene);

        [Test]
        public void EveryReferenceOfSoloFlightIsSet()
        {
            var property = new SerializedObject(Find<SoloFlight>()).GetIterator();
            while (property.NextVisible(enterChildren: true))
            {
                if (property.propertyType == SerializedPropertyType.ObjectReference)
                    Assert.That(property.objectReferenceValue, Is.Not.Null, property.name + " is not set.");
            }
        }

        [Test]
        public void CameraSeesFromOneCornerOfTheArenaToTheOther()
        {
            var arena = new Bounds(All<TeamStart>().First().transform.position, Vector3.zero);
            foreach (var part in All<Renderer>())
                arena.Encapsulate(part.bounds);
            Assert.That(Find<Camera>().farClipPlane, Is.GreaterThan(arena.size.magnitude));
        }

        [Test]
        public void EveryTeamStartsInOpenSpaceWithRoomAhead()
        {
            var physics = scene.GetPhysicsScene();
            var starts = All<TeamStart>().ToArray();
            Assert.That(starts, Is.Not.Empty);
            Assert.That(starts.Select(start => start.TeamId), Is.Unique);
            foreach (var start in starts.Select(marker => marker.transform))
            {
                Assert.That(physics.OverlapSphere(
                    start.position, 10f, new Collider[1], Physics.AllLayers, QueryTriggerInteraction.Ignore), Is.Zero);
                Assert.That(physics.Raycast(start.position, start.forward, out var ahead), start.name);
                Assert.That(ahead.distance, Is.GreaterThan(100f));
                Assert.That(start.up.y, Is.EqualTo(1f).Within(0.001f));
            }
        }

        [Test]
        public void NoTeamOfAnyModeStartsBesideAnother()
        {
            foreach (var mode in GameMode.All)
            {
                var teams = mode.TeamOfEach();
                var places = StartPlaces.For(All<TeamStart>(), teams, 6f);
                for (var one = 0; one < teams.Length; one++)
                for (var other = 0; other < one; other++)
                {
                    var apart = Vector3.Distance(places[one].position, places[other].position);
                    // Further than the hook reaches.
                    Assert.That(apart, teams[one] == teams[other] ? Is.EqualTo(6f).Within(0.01f) : Is.GreaterThan(180f),
                        $"{mode.Name}, players {other} and {one}");
                }
            }
        }

        [Test]
        public void EveryVisiblePartHasItsMaterial()
        {
            foreach (var part in All<Renderer>())
            {
                Assert.That(part.sharedMaterials, Is.Not.Empty.And.None.Null, part.name);
                foreach (var material in part.sharedMaterials)
                    Assert.That(material.shader.name, Does.StartWith("Universal Render Pipeline/"), part.name);
            }
        }

        private T Find<T>() where T : Component => All<T>().Single();

        private IEnumerable<T> All<T>() where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>());
    }
}
