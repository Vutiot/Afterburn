using System;
using System.Linq;
using System.Reflection;
using Afterburn.Client;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Afterburn.Sim.Tests
{
    public sealed class SoloFlightTests
    {
        [Test]
        public void RefusedTuningIsExplainedOnceAndStopsTheFlight()
        {
            var tuning = ScriptableObject.CreateInstance<GameTuning>();
            var start = new GameObject("Start", typeof(TeamStart));
            var solo = new GameObject("Solo Flight").AddComponent<SoloFlight>();
            var before = Object.FindObjectsByType<ShipBody>();
            try
            {
                var fields = new SerializedObject(solo);
                fields.FindProperty("tuning").objectReferenceValue = tuning;
                fields.FindProperty("shipPrefab").objectReferenceValue =
                    FlightWorld.Load<GameObject>("Sim/Ship.prefab").GetComponent<ShipBody>();
                fields.ApplyModifiedPropertiesWithoutUndo();

                // Edit mode does not call Start by itself.
                var begin = typeof(SoloFlight).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic);
                var failure = Assert.Throws<TargetInvocationException>(() => begin.Invoke(solo, null));
                Assert.That(failure.InnerException, Is.TypeOf<ArgumentException>());
                Assert.That(failure.InnerException.Message, Does.Contain("must be"));
                Assert.That(solo.enabled, Is.False, "Update would fail in every frame.");
            }
            finally
            {
                foreach (var ship in Object.FindObjectsByType<ShipBody>().Except(before))
                    Object.DestroyImmediate(ship.gameObject);
                Object.DestroyImmediate(solo.gameObject);
                Object.DestroyImmediate(start);
                Object.DestroyImmediate(tuning);
            }
        }
    }
}
