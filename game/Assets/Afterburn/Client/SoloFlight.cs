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
        [SerializeField] private FlightStatus flightStatus;

        private MatchSimulation simulation;
        private PlayerControls controls;
        private TickRunner runner;
        private ShipView shipView;

        public MatchSimulation Simulation => simulation;

        private void Start()
        {
            var start = FindObjectsByType<TeamStart>().OrderBy(marker => marker.TeamId).First().transform;
            var ship = Instantiate(shipPrefab, start.position, start.rotation);
            simulation = new MatchSimulation(gameObject.scene.GetPhysicsScene(), tuning.Values, new[] { ship });
            controls = new PlayerControls(controlsAsset);
            runner = new TickRunner(simulation, controls, tuning.Values);
            shipView = Instantiate(shipViewPrefab);
            shipView.Place(ship);
            followCamera.Snap(shipView.transform, tuning.Values.Camera);
        }

        private void Update()
        {
            controls.UpdateMouse();

            // deltaTime is capped by Unity's Maximum Allowed Timestep, so a freeze cannot
            // cause an ever-growing backlog of ticks.
            runner.RunFrame(Time.deltaTime, () => shipView.Record(simulation.Ships[0]));

            var dashSecondsLeft = simulation.DashSecondsLeft(0);
            var dashing = HasJustDashed(dashSecondsLeft, tuning.Values);
            shipView.UpdateLean(tuning.Values, Time.deltaTime);
            shipView.Show(runner.Blend);
            shipView.ShowDash(dashing, tuning.Values.DashEffect);
            followCamera.Follow(shipView.transform, tuning.Values, Time.deltaTime, dashing);
            flightStatus.Show(simulation.Ships[0].EnginesOn, dashSecondsLeft, tuning.Values.Display);
        }

        /// <summary>The cooldown tells when the last Dash was, so the view needs no memory of its own.</summary>
        public static bool HasJustDashed(float dashSecondsLeft, GameTuningData tuning) =>
            dashSecondsLeft > 0f && dashSecondsLeft > tuning.Dash.Cooldown - tuning.DashEffect.Seconds;

        private void OnDestroy() => controls?.Dispose();
    }
}
