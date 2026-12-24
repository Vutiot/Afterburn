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
        private readonly ShipInput[] inputs;

        /// <param name="tuning">The game's own by default.</param>
        /// <param name="ships">Side by side, far enough apart never to touch by accident.</param>
        /// <param name="model">How the Ships fly from the start.</param>
        /// <param name="arena">A prefab to fly in instead of the test room.</param>
        public FlightWorld(
            Quaternion? rotation = null, bool inTestRoom = false, GameTuningData tuning = null, int ships = 1,
            FlightModel model = FlightModel.Hover, string arena = null)
        {
            scene = EditorSceneManager.NewPreviewScene();
            var position = Vector3.zero;
            if (inTestRoom || arena != null)
            {
                Room = UnityEngine.Object.Instantiate(Load<GameObject>(arena ?? "Arenas/TestRoom.prefab"));
                SceneManager.MoveGameObjectToScene(Room, scene);
                position = Room.GetComponentInChildren<TeamStart>().transform.position;
            }

            inputs = new ShipInput[ships];
            var bodies = new ShipBody[ships];
            for (var player = 0; player < ships; player++)
            {
                bodies[player] = UnityEngine.Object.Instantiate(
                    Load<GameObject>("Sim/Ship.prefab"), position + Vector3.right * (1000f * player),
                    rotation ?? Quaternion.identity).GetComponent<ShipBody>();
                SceneManager.MoveGameObjectToScene(bodies[player].gameObject, scene);
            }
            Ship = bodies[0];
            Simulation = new MatchSimulation(scene.GetPhysicsScene(), tuning ?? Tuning, bodies);
            if (model != FlightModel.Hover)
            {
                SwitchTo(model);
                // Whatever the switch itself does is over before the test starts.
                Run(ShipInput.None, 0.5f);
                Throw(position, rotation ?? Quaternion.identity, Vector3.zero);
            }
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

        /// <summary>Only the first player does anything.</summary>
        public void Step(ShipInput input)
        {
            inputs[0] = input;
            Simulation.Step(inputs);
        }

        /// <summary>Asks for the next flight model, like a player, until this one is active.</summary>
        public void SwitchTo(FlightModel model)
        {
            while (Simulation.Model != model)
                Step(new ShipInput(default, nextModel: true));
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
