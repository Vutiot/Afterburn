using System.Linq;
using Afterburn.Client;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Afterburn.Sim.Tests
{
    public sealed class TestRoomSceneTests
    {
        [Test]
        public void EveryReferenceOfSoloFlightIsSet()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Afterburn/Client/TestRoom.unity");
            try
            {
                var soloFlight = scene.GetRootGameObjects()
                    .Select(root => root.GetComponentInChildren<SoloFlight>()).Single(found => found != null);
                var property = new SerializedObject(soloFlight).GetIterator();
                while (property.NextVisible(enterChildren: true))
                {
                    if (property.propertyType == SerializedPropertyType.ObjectReference)
                        Assert.That(property.objectReferenceValue, Is.Not.Null, property.name + " is not set.");
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
