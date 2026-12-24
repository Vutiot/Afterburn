using System.Linq;
using Afterburn.Rules;
using Afterburn.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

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

        private GameTuningData values;
        private MatchSimulation simulation;
        private PlayerControls controls;
        private TickRunner runner;
        private ShipView shipView;
        private FlightComparison comparison;
        private TravelMarker travelMarker;
        private SettingsPanel settingsPanel;
        private ArenaChoice arenaChoice;

        // From one arena to the next: only the place changes, not how the player chose to fly.
        private static (FlightModel model, bool speedLimitOn, bool mouseSteers)? chosen;

        public MatchSimulation Simulation => simulation;

        private void Start()
        {
            // Update must not run with half a set-up, for instance when the simulation refuses the tuning.
            enabled = false;
            var start = FindObjectsByType<TeamStart>().OrderBy(marker => marker.TeamId).First().transform;
            var ship = Instantiate(shipPrefab, start.position, start.rotation);
            simulation = new MatchSimulation(
                gameObject.scene.GetPhysicsScene(), tuning.BeginPlay(), new[] { ship }, FlightModels.Reference);
            // The same values as the game, so with what the player adjusted.
            values = simulation.Tuning;
            controls = new PlayerControls(controlsAsset);
            ChooseAgain();
            runner = new TickRunner(simulation, controls, values);
            shipView = Instantiate(shipViewPrefab);
            shipView.Place(ship);
            followCamera.Snap(shipView.transform, values.Camera);
            comparison = gameObject.AddComponent<FlightComparison>();
            travelMarker = gameObject.AddComponent<TravelMarker>();
            settingsPanel = gameObject.AddComponent<SettingsPanel>();
            settingsPanel.Begin(controlsAsset, controls, simulation, comparison);
            arenaChoice = gameObject.AddComponent<ArenaChoice>();
            arenaChoice.Begin(controlsAsset, values.Display, gameObject.scene.path);
            enabled = true;
        }

        /// <summary>Flies like before the change of arena, if there was one. SavedSettings keeps the sliders.</summary>
        private void ChooseAgain()
        {
            if (chosen is var (model, speedLimitOn, mouseSteers))
            {
                simulation.Step(new[]
                {
                    new ShipInput(default, toggleSpeedLimit: simulation.SpeedLimitOn != speedLimitOn, chosenModel: model),
                });
                controls.MouseCaptured = mouseSteers;
            }
            chosen = null;
        }

        private void Update()
        {
            var busy = settingsPanel.Read();
            if (arenaChoice.Read(busy || controls.MouseCaptured, out var clicked) is string arena)
            {
                chosen = (simulation.Model, simulation.SpeedLimitOn, controls.MouseCaptured);
                SceneManager.LoadScene(arena);
                return;
            }
            if (!busy && !clicked)
                controls.UpdateMouse(comparison.ModelTabs, comparison.SpeedLimitButton, !settingsPanel.IsOpen);
            if (controls.TakeControlsListToggle())
            {
                comparison.ToggleControls();
                settingsPanel.Close();
            }

            // deltaTime is capped by Unity's Maximum Allowed Timestep, so a freeze cannot
            // cause an ever-growing backlog of ticks.
            var ship = simulation.Ships[0];
            runner.RunFrame(Time.deltaTime, () =>
            {
                shipView.Record(ship);
                comparison.Record(simulation.Model, simulation.SpeedLimitOn, ship.Velocity.magnitude, values.Display);
            });

            var dashSecondsLeft = simulation.DashSecondsLeft(0);
            var dashing = HasJustDashed(dashSecondsLeft, values);
            shipView.UpdateLean(values, Time.deltaTime, simulation.Model);
            shipView.Show(runner.Blend);
            shipView.ShowFlames(dashing, values.Flames, Time.deltaTime);
            shipView.ShowDash(dashing, values.DashEffect);
            var supersonic = simulation.IsSupersonic(0);
            shipView.ShowSupersonic(supersonic, values.SupersonicEffect);
            followCamera.Follow(
                shipView.transform, values, Time.deltaTime, dashing, ship.Velocity, simulation.Model, supersonic,
                simulation.IsFlipping(0));
            var drifting = simulation.Model == FlightModel.GripDrift ? ship.Drifting : (bool?)null;
            flightStatus.Show(ship.EnginesOn, dashSecondsLeft, drifting, supersonic, values.Display);
            comparison.Show(values, Time.deltaTime, controls.MouseCaptured);
            travelMarker.Show(followCamera.View, shipView.transform.position, ship.Velocity, values.Display);
        }

        /// <summary>The cooldown tells when the last Dash was, so the view needs no memory of its own.</summary>
        public static bool HasJustDashed(float dashSecondsLeft, GameTuningData tuning) =>
            dashSecondsLeft > 0f && dashSecondsLeft > tuning.Dash.Cooldown - tuning.DashEffect.Seconds;

        private void OnDestroy() => controls?.Dispose();
    }
}
