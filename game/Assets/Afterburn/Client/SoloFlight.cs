using System.Linq;
using Afterburn.Rules;
using Afterburn.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterburn.Client
{
    /// <summary>Runs the simulation in real time for one local player, and shows it.</summary>
    public sealed class SoloFlight : MonoBehaviour
    {
        [SerializeField] private GameTuning tuning;
        [SerializeField] private InputActionAsset controlsAsset;
        [SerializeField] private ShipBody shipPrefab;
        [SerializeField] private ShipView shipViewPrefab;
        [SerializeField] private FollowCamera followCamera;

        private readonly ShipInput[] inputs = new ShipInput[1];
        private MatchSimulation simulation;
        private PlayerControls controls;
        private ShipView shipView;
        private float unspentSeconds;

        public MatchSimulation Simulation => simulation;

        private void Start()
        {
            var start = FindObjectsByType<TeamStart>().OrderBy(marker => marker.TeamId).First().transform;
            var ship = Instantiate(shipPrefab, start.position, start.rotation);
            simulation = new MatchSimulation(gameObject.scene.GetPhysicsScene(), tuning.Values, new[] { ship });
            controls = new PlayerControls(controlsAsset);
            shipView = Instantiate(shipViewPrefab);
            shipView.Place(ship);
            followCamera.Snap(shipView.transform, tuning.Values.Camera);
        }

        private void Update()
        {
            controls.UpdateMouse();

            // deltaTime is capped by Unity's Maximum Allowed Timestep, so a freeze cannot
            // cause an ever-growing backlog of ticks.
            unspentSeconds += Time.deltaTime;
            var ticks = Mathf.FloorToInt(unspentSeconds / simulation.TickSeconds);
            if (ticks > 0)
            {
                inputs[0] = controls.Read(tuning.Values, ticks * simulation.TickSeconds);
                for (var i = 0; i < ticks; i++)
                {
                    simulation.Step(inputs);
                    shipView.Record(simulation.Ships[0]);
                }
                unspentSeconds -= ticks * simulation.TickSeconds;
            }

            shipView.UpdateLean(tuning.Values, Time.deltaTime);
            shipView.Show(Mathf.Clamp01(unspentSeconds / simulation.TickSeconds));
            followCamera.Follow(shipView.transform, tuning.Values.Camera, Time.deltaTime);
        }

        private void OnDestroy() => controls?.Dispose();
    }
}
