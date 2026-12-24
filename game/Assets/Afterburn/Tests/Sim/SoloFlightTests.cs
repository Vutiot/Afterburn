using System;
using System.Linq;
using System.Reflection;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Afterburn.Sim.Tests
{
    public sealed class SoloFlightTests : InputTestFixture
    {
        [Test]
        public void KeysAndClicksReachTheDisplayAndTheGame()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            WithFlight((solo, comparison, _) =>
            {
                Assert.That(comparison.ShowsControls, Is.True);
                foreach (var shown in new[] { false, true, false })
                {
                    PressAndRelease(keyboard.hKey);
                    RunFrame(solo);
                    Assert.That(comparison.ShowsControls, Is.EqualTo(shown));
                }

                Click(comparison.ModelTabs[FlightModels.PlaceOf(FlightModel.Rocket)].center);
                Assert.That(solo.Simulation.Model, Is.EqualTo(FlightModel.Rocket));
                Assert.That(comparison.ShowsControls, Is.True);
                Click(comparison.SpeedLimitButton.center);
                Assert.That(solo.Simulation.Model, Is.EqualTo(FlightModel.Rocket));
                Assert.That(solo.Simulation.SpeedLimitOn, Is.False);

                void Click(Vector2 position)
                {
                    Move(mouse.position, position);
                    Press(mouse.leftButton);
                    RunFrame(solo);
                    Release(mouse.leftButton);
                    RunFrame(solo);
                }
            });
        }

        [Test]
        public void FlightStartsInGripAndDrift()
        {
            WithFlight((solo, comparison, _) =>
            {
                Assert.That(solo.Simulation.Model, Is.EqualTo(FlightModel.GripDrift));
                Assert.That(comparison.LayoutFor(new Vector2(1920f, 1080f)).Drawing.Texts.Select(text => text.Words),
                    Has.Exactly(1).EqualTo("MODE 4 : GRIP + DRIFT"));
            });
        }

        [Test]
        public void DisplayShowsTheDriftOfTheGameAndNotTheTrigger()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            WithFlight((solo, _, status) =>
            {
                Set(gamepad.leftTrigger, 0.4f);
                Assert.That(Words(), Has.Some.EqualTo("Drift ON"));
                PressAndRelease(gamepad.leftShoulder);
                Assert.That(Words(), Is.SupersetOf(new[] { "Moteurs OFF", "Drift OFF" }));
                PressAndRelease(gamepad.dpad.right);
                Assert.That(Words(), Has.None.Contains("Drift"), "Hover has no drift.");

                string[] Words()
                {
                    RunFrame(solo);
                    return status.DrawingFor(new Vector2(1920f, 1080f)).Texts.Select(text => text.Words).ToArray();
                }
            });
        }

        [Test]
        public void DashShowsThatTheShipIsSupersonic()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            WithFlight((solo, _, status) =>
            {
                var camera = Object.FindAnyObjectByType<FollowCamera>().View;
                Assert.That(Words(), Has.None.EqualTo("SUPERSONIC"));
                Set(gamepad.rightTrigger, 1f);
                for (var frame = 0; frame < 200 && solo.Simulation.Ships[0].Velocity.magnitude < 75f; frame++)
                    RunFrame(solo);
                var usual = camera.fieldOfView;
                PressAndRelease(gamepad.rightShoulder);
                Assert.That(Words(), Has.Exactly(1).EqualTo("SUPERSONIC"));
                for (var tick = solo.Simulation.Tick; solo.Simulation.Tick < tick + 120;)
                    RunFrame(solo);
                Assert.That(Words(), Has.Exactly(1).EqualTo("SUPERSONIC"), "It stays while the player pushes.");
                Assert.That(camera.fieldOfView, Is.GreaterThan(usual + 1f));

                string[] Words()
                {
                    RunFrame(solo);
                    return status.DrawingFor(new Vector2(1920f, 1080f)).Texts.Select(text => text.Words).ToArray();
                }
            });
        }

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

                var failure = Assert.Throws<TargetInvocationException>(() => Call(solo, "Start"));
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

        /// <summary>The flight of the test room, without the room.</summary>
        internal static void WithFlight(Action<SoloFlight, FlightComparison, FlightStatus> test)
        {
            var before = SceneManager.GetActiveScene().GetRootGameObjects();
            var solo = new GameObject("Solo Flight").AddComponent<SoloFlight>();
            try
            {
                new GameObject("Start", typeof(TeamStart));
                var status = new GameObject("Flight Status").AddComponent<FlightStatus>();
                var fields = new SerializedObject(solo);
                fields.FindProperty("tuning").objectReferenceValue = FlightWorld.Load<GameTuning>("Tuning/GameTuning.asset");
                fields.FindProperty("controlsAsset").objectReferenceValue =
                    FlightWorld.Load<InputActionAsset>("Client/FlightControls.inputactions");
                fields.FindProperty("shipPrefab").objectReferenceValue =
                    FlightWorld.Load<GameObject>("Sim/Ship.prefab").GetComponent<ShipBody>();
                fields.FindProperty("shipViewPrefab").objectReferenceValue =
                    FlightWorld.Load<GameObject>("Client/ShipView.prefab").GetComponent<ShipView>();
                fields.FindProperty("followCamera").objectReferenceValue =
                    new GameObject("Camera").AddComponent<FollowCamera>();
                fields.FindProperty("flightStatus").objectReferenceValue = status;
                fields.ApplyModifiedPropertiesWithoutUndo();

                Call(solo, "Start");
                RunFrame(solo);
                test(solo, solo.GetComponent<FlightComparison>(), status);
            }
            finally
            {
                Call(solo, "OnDestroy");
                foreach (var created in SceneManager.GetActiveScene().GetRootGameObjects().Except(before))
                    Object.DestroyImmediate(created);
            }
        }

        /// <summary>At least one tick, whatever Unity's time does in edit mode.</summary>
        internal static void RunFrame(SoloFlight solo)
        {
            var tick = solo.Simulation.Tick;
            for (var update = 0; update < 100 && solo.Simulation.Tick == tick; update++)
                Call(solo, "Update");
            Assert.That(solo.Simulation.Tick, Is.GreaterThan(tick), "Time stands still.");
        }

        /// <summary>Edit mode does not call these by itself.</summary>
        private static void Call(SoloFlight solo, string method) =>
            typeof(SoloFlight).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(solo, null);
    }
}
