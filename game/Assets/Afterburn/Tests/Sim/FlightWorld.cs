using System;
using Afterburn.Rules;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterburn.Sim.Tests
{
    /// <summary>A real Ship with the real tuning, in its own physics scene, with nothing to render it.</summary>
    internal sealed class FlightWorld : IDisposable
    {
        private const string Root = "Assets/Afterburn/";
        private readonly Scene scene;
        private readonly ShipInput[] inputs = new ShipInput[1];

        /// <param name="tuning">The game's own by default.</param>
        public FlightWorld(Quaternion? rotation = null, bool inTestRoom = false, GameTuningData tuning = null)
        {
            scene = EditorSceneManager.NewPreviewScene();
            var position = Vector3.zero;
            if (inTestRoom)
            {
                Room = UnityEngine.Object.Instantiate(Load<GameObject>("Arenas/TestRoom.prefab"));
                SceneManager.MoveGameObjectToScene(Room, scene);
                position = Room.GetComponentInChildren<TeamStart>().transform.position;
            }

            Ship = UnityEngine.Object.Instantiate(
                Load<GameObject>("Sim/Ship.prefab"), position, rotation ?? Quaternion.identity).GetComponent<ShipBody>();
            SceneManager.MoveGameObjectToScene(Ship.gameObject, scene);
            Simulation = new MatchSimulation(scene.GetPhysicsScene(), tuning ?? Tuning, new[] { Ship });
        }

        public static GameTuningData Tuning => Load<GameTuning>("Tuning/GameTuning.asset").Values;

        /// <summary>A copy that a test may change.</summary>
        public static GameTuningData TuningWith(Action<GameTuningData> change)
        {
            var copy = JsonUtility.FromJson<GameTuningData>(JsonUtility.ToJson(Tuning));
            change(copy);
            return copy;
        }

        public MatchSimulation Simulation { get; }
        public ShipBody Ship { get; }
        public GameObject Room { get; }

        public static int Ticks(float seconds) => Mathf.RoundToInt(seconds * Tuning.TicksPerSecond);

        public void Step(ShipInput input)
        {
            inputs[0] = input;
            Simulation.Step(inputs);
        }

        public void Run(ShipInput input, float seconds, Action afterEachTick = null)
        {
            for (var i = Ticks(seconds); i > 0; i--)
            {
                Step(input);
                afterEachTick?.Invoke();
            }
        }

        /// <summary>Sets up a situation that would take long to fly into. Only tests may do this.</summary>
        public void Throw(Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            var body = Ship.GetComponent<Rigidbody>();
            body.position = position;
            body.rotation = rotation;
            body.linearVelocity = velocity;
            body.angularVelocity = Vector3.zero;
        }

        public void Dispose() => EditorSceneManager.ClosePreviewScene(scene);

        public static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Root + path);
            return asset != null ? asset : throw new InvalidOperationException("Missing asset: " + Root + path);
        }
    }
}
