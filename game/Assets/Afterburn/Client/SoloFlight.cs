using System.Linq;
using Afterburn.Net;
using Afterburn.Rules;
using Afterburn.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Afterburn.Client
{
    /// <summary>
    /// Runs the simulation in real time for one local player, and shows it. In a match with other PCs it leaves
    /// the arena to MatchFlight.
    /// </summary>
    public sealed class SoloFlight : MonoBehaviour
    {
        [SerializeField] private GameTuning tuning;
        [SerializeField] private InputActionAsset controlsAsset;
        [SerializeField] private ShipBody shipPrefab;
        [SerializeField] private ShipView shipViewPrefab;
        [SerializeField] private ShipView blueShipViewPrefab;
        [SerializeField] private FollowCamera followCamera;
        [SerializeField] private FlightStatus flightStatus;
        [SerializeField] private CargoView cargoViewPrefab;
        [SerializeField] private Explosion explosionPrefab;
        [SerializeField] private PowerEffects powerEffectsPrefab;

        private GameTuningData values;
        private MatchSimulation simulation;
        private PlayerControls controls;
        private TickRunner runner;
        private ShipView shipView;
        private FlightComparison comparison;
        private PilotDisplay display;
        private SettingsPanel settingsPanel;
        private ArenaChoice arenaChoice;
        private MultiplayerPanel multiplayerPanel;

        public MatchSimulation Simulation => simulation;

        /// <summary>What an arena scene holds for a flight, alone or in a match.</summary>
        public readonly struct Parts
        {
            private readonly SoloFlight flight;

            public Parts(SoloFlight flight) => this.flight = flight;

            public GameTuning Tuning => flight.tuning;
            public InputActionAsset ControlsAsset => flight.controlsAsset;
            public ShipBody ShipPrefab => flight.shipPrefab;
            public FollowCamera FollowCamera => flight.followCamera;
            public FlightStatus FlightStatus => flight.flightStatus;
            public CargoView CargoViewPrefab => flight.cargoViewPrefab;
            public Explosion ExplosionPrefab => flight.explosionPrefab;
            public PowerEffects PowerEffectsPrefab => flight.powerEffectsPrefab;

            /// <summary>Team 0 is orange and team 1 is blue. The next ones are those two, tinted green and violet.</summary>
            public ShipView ShipViewOf(int team) => team % 2 == 0 ? flight.shipViewPrefab : flight.blueShipViewPrefab;
        }

        private void Start()
        {
            // Update must not run with half a set-up, for instance when the simulation refuses the tuning.
            enabled = false;
            var multiplayer = Multiplayer.Here;
            if (multiplayer.Session.Setup != null)
            {
                gameObject.AddComponent<MatchFlight>().Begin(multiplayer, new Parts(this));
                return;
            }
            var start = FindObjectsByType<TeamStart>().OrderBy(marker => marker.TeamId).First().transform;
            var ship = Instantiate(shipPrefab, start.position, start.rotation);
            simulation = new MatchSimulation(
                gameObject.scene.GetPhysicsScene(), tuning.BeginPlay(), new[] { ship }, FlightModels.Reference);
            // The same values as the game, so with what the player adjusted.
            values = simulation.Tuning;
            controls = new PlayerControls(controlsAsset);
            FlightChoices.GiveBack(simulation, controls);
            runner = new TickRunner(simulation, controls, values);
            shipView = Instantiate(shipViewPrefab);
            shipView.Place(ship);
            followCamera.Snap(shipView.transform, values.Camera);
            comparison = gameObject.AddComponent<FlightComparison>();
            display = new PilotDisplay(
                followCamera, flightStatus, comparison, gameObject.AddComponent<TravelMarker>());
            settingsPanel = gameObject.AddComponent<SettingsPanel>();
            settingsPanel.Begin(controlsAsset, controls, simulation, comparison);
            arenaChoice = gameObject.AddComponent<ArenaChoice>();
            arenaChoice.Begin(controlsAsset, values.Display, gameObject.scene.path);
            multiplayerPanel = gameObject.AddComponent<MultiplayerPanel>();
            multiplayerPanel.Begin(
                controlsAsset, controls, multiplayer, gameObject.scene.path, simulation.Originals, settingsPanel);
            // The host can look for a good arena while waiting for the other player.
            multiplayer.Session.ChangeArena(gameObject.scene.path);
            multiplayer.FollowCommandLine(gameObject.scene.path, simulation.Originals);
            enabled = true;
        }

        private void Update()
        {
            // A match has just begun, and its arena opens after this frame.
            if (Multiplayer.Here.Session.Setup != null)
                return;
            multiplayerPanel.HidesLabel = comparison.HidesMenu;
            var busy = multiplayerPanel.Read() | settingsPanel.Read();
            if (arenaChoice.Read(busy || controls.MouseCaptured, out var clicked) is string arena)
            {
                multiplayerPanel.Close();
                FlightChoices.Keep(simulation, controls, settingsPanel);
                SceneManager.LoadScene(arena);
                return;
            }
            if (!busy && !clicked)
                controls.UpdateMouse(comparison.ModelTabs, comparison.SpeedLimitButton,
                    !settingsPanel.IsOpen && !multiplayerPanel.IsOpen);
            if (controls.TakeControlsListToggle())
            {
                comparison.ToggleControls();
                settingsPanel.Close();
            }
            if (controls.TakeMenuToggle())
                comparison.ToggleMenu();

            // deltaTime is capped by Unity's Maximum Allowed Timestep, so a freeze cannot
            // cause an ever-growing backlog of ticks.
            var ship = simulation.Ships[0];
            runner.RunFrame(Time.deltaTime, () =>
            {
                shipView.Record(ship);
                comparison.Record(simulation.Model, simulation.SpeedLimitOn, ship.Velocity.magnitude, values.Display);
            });

            var state = ShipState.Of(simulation, 0);
            PilotDisplay.ShowShip(shipView, state, runner.Blend, values, simulation.Model, Time.deltaTime);
            display.ShowAround(shipView, state, values, simulation.Model, Time.deltaTime, controls.MouseCaptured);
        }

        /// <summary>The cooldown tells when the last Dash was, so the view needs no memory of its own.</summary>
        public static bool HasJustDashed(float dashSecondsLeft, GameTuningData tuning) =>
            dashSecondsLeft > 0f && dashSecondsLeft > tuning.Dash.Cooldown - tuning.DashEffect.Seconds;

        private void OnDestroy() => controls?.Dispose();
    }
}
