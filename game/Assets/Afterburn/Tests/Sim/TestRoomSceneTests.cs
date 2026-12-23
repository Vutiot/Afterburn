using System.Linq;
using Afterburn.Client;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterburn.Sim.Tests
{
    public sealed class TestRoomSceneTests
    {
        private Scene scene;

        [SetUp]
        public void OpenScene() => scene = EditorSceneManager.OpenPreviewScene("Assets/Afterburn/Client/TestRoom.unity");

        [TearDown]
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
        public void CameraSeesFromOneCornerOfTheRoomToTheOther()
        {
            var room = new Bounds(Find<TeamStart>().transform.position, Vector3.zero);
            foreach (var part in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Renderer>()))
                room.Encapsulate(part.bounds);
            Assert.That(Find<Camera>().farClipPlane, Is.GreaterThan(room.size.magnitude));
        }

        private T Find<T>() where T : Component => scene.GetRootGameObjects()
            .Select(root => root.GetComponentInChildren<T>()).Single(found => found != null);
    }
}
