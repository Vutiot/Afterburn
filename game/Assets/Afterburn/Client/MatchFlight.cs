using System.Linq;
using Afterburn.Net;
using Afterburn.Rules;
using Afterburn.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterburn.Client
{
    /// <summary>
    /// Flies a match with other PCs, in the place of SoloFlight. The host runs the simulation, and a player who
    /// joined shows its snapshots. The rest is the same for both.
    /// </summary>
    public sealed class MatchFlight : MonoBehaviour
    {
        private Session session;
        private MatchSetup setup;
        private HostMatch host;
        private GuestMatch guest;
        private GameTuningData values;
        private PlayerControls controls;
        private TickClock clock;
        private ShipView[] views;
        private ShipState[] ships;
        private FollowCamera followCamera;
        private PilotDisplay display;
        private FlightComparison comparison;
        private PlayerMarkers playerMarkers;
        private MultiplayerPanel multiplayerPanel;
        private CargoView cargoView;
        private RoundDisplay roundDisplay;
        private Explosion explosionPrefab;

        // Only for the host, who chooses them for everyone.
        private SettingsPanel settingsPanel;
        private ArenaChoice arenaChoice;
        private InputAction rematch;
        private PowerEffects powerEffects;

        // From one arena of a session to the next: only the place changes, not how the players chose to fly.
        private static bool mouseSteers;
        private static (FlightModel model, bool speedLimitOn)? chosen;

        /// <summary>The editor keeps static values from one Play to the next, and each starts without a choice.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => (mouseSteers, chosen) = (false, null);

        /// <summary>One per player, as they are shown now.</summary>
        public ShipState[] Ships => ships;

        /// <summary>The Cargo and the score, as they are shown now. Null in a free flight or before the first tick.</summary>
        public RoundView Round => host != null ? RoundView.Of(host.Simulation) : guest.Round;

        /// <summary>Whether the game runs, so whether every player is here.</summary>
        public bool HasBegun => host != null ? host.EveryoneIsHere : guest.HasBegun;

        public void Begin(Multiplayer multiplayer, SoloFlight.Parts parts)
        {
            session = multiplayer.Session;
            setup = session.Setup;
            var starts = StartPlaces.For(
                FindObjectsByType<TeamStart>(), setup.Teams, setup.Tuning.Network.StartSpacing);
            controls = new PlayerControls(parts.ControlsAsset) { MouseCaptured = mouseSteers, InMatch = true };
            comparison = gameObject.AddComponent<FlightComparison>();
            followCamera = parts.FollowCamera;
            display = new PilotDisplay(
                followCamera, parts.FlightStatus, comparison, gameObject.AddComponent<TravelMarker>());
            playerMarkers = gameObject.AddComponent<PlayerMarkers>();
            cargoView = Instantiate(parts.CargoViewPrefab);
            roundDisplay = gameObject.AddComponent<RoundDisplay>();
            explosionPrefab = parts.ExplosionPrefab;
            powerEffects = Instantiate(parts.PowerEffectsPrefab);
            if (session.IsHost)
                Host(parts, starts);
            else
                Join();

            clock = new TickClock(1f / setup.Tuning.TicksPerSecond);
            multiplayerPanel = gameObject.AddComponent<MultiplayerPanel>();
            multiplayerPanel.Begin(parts.ControlsAsset, controls, multiplayer, setup.Arena, setup.Tuning, settingsPanel);
            ships = starts.Select(start => new ShipState
            {
                Position = start.position, Rotation = start.rotation, EnginesOn = true, Hull = 1f,
            }).ToArray();
            views = setup.Teams.Select(team =>
            {
                var view = Instantiate(parts.ShipViewOf(team));
                if (team >= 2)
                    view.Tint(TeamColors.Of(team));
                return view;
            }).ToArray();
            for (var player = 0; player < views.Length; player++)
                views[player].Place(ships[player]);
            followCamera.Snap(views[setup.Player].transform, values.Camera);
        }

        private void Host(SoloFlight.Parts parts, Pose[] starts)
        {
            var bodies = starts.Select(start => Instantiate(parts.ShipPrefab, start.position, start.rotation)).ToArray();
            // Another order in every match, or the players would soon know where to look.
            var routes = CargoRoutes.Of(FindObjectsByType<PointA>(), FindObjectsByType<PointB>())
                .Shuffled(new System.Random());
            var simulation = new MatchSimulation(
                gameObject.scene.GetPhysicsScene(), parts.Tuning.BeginPlay(), bodies, chosen?.model ?? FlightModels.Reference,
                routes.Length > 0 ? new MatchPlan(setup.Teams, routes) : null, chosen?.speedLimitOn ?? true);
            host = new HostMatch(simulation, setup.Match);
            values = simulation.Tuning;
            session.InputArrived += host.Receive;
            settingsPanel = gameObject.AddComponent<SettingsPanel>();
            settingsPanel.Begin(parts.ControlsAsset, controls, simulation, comparison);
            arenaChoice = gameObject.AddComponent<ArenaChoice>();
            arenaChoice.Begin(parts.ControlsAsset, values.Display, setup.Arena);
            rematch = parts.ControlsAsset.FindAction("Rematch", throwIfNotFound: true).Clone();
            rematch.Enable();
        }

        private void Join()
        {
            guest = new GuestMatch(setup);
            values = guest.Tuning;
            session.SnapshotArrived += guest.Receive;
        }

        private void Update()
        {
            // The session may have ended in this frame, and another scene opens after it.
            if (session.Setup != setup || !ReadPanels())
                return;
            var seconds = Time.deltaTime;
            var ticks = clock.Take(seconds);
            if (host != null)
                RunHost(ticks);
            else
                RunGuest(ticks, seconds);
            Show(seconds);
        }

        /// <returns>Whether this flight goes on.</returns>
        private bool ReadPanels()
        {
            multiplayerPanel.HidesLabel = comparison.HidesMenu;
            var busy = multiplayerPanel.Read();
            if (multiplayerPanel.IsOpen)
                controls.ForgetPowers();
            // The player may just have left.
            if (session.Setup != setup)
                return false;
            var clicked = false;
            if (host != null)
            {
                busy |= settingsPanel.Read();
                if (arenaChoice.Read(busy || controls.MouseCaptured, out clicked) is string arena)
                {
                    session.ChangeArena(arena);
                    return false;
                }
                if (rematch.WasPressedThisFrame() && !multiplayerPanel.IsOpen
                    && host.Simulation.Rounds is { Phase: RoundPhase.MatchOver })
                {
                    session.ChangeArena(setup.Arena);
                    return false;
                }
            }
            if (!busy && !clicked)
            {
                var mayCapture = !multiplayerPanel.IsOpen && (settingsPanel == null || !settingsPanel.IsOpen);
                // Only the host has tabs and a button to click.
                if (host != null)
                    controls.UpdateMouse(comparison.ModelTabs, comparison.SpeedLimitButton, mayCapture);
                else
                    controls.UpdateMouse(new Rect[0], default, mayCapture);
            }
            if (controls.TakeControlsListToggle())
            {
                comparison.ToggleControls();
                if (settingsPanel != null)
                    settingsPanel.Close();
            }
            if (controls.TakeMenuToggle())
                comparison.ToggleMenu();
            return true;
        }

        private void RunHost(int ticks)
        {
            if (ticks == 0)
                return;
            var simulation = host.Simulation;
            var input = controls.Read(
                values, ticks * simulation.TickSeconds, simulation.Model, simulation.Ships[0].Velocity.magnitude);
            if (host.EveryoneIsHere)
            {
                for (; ticks > 0; ticks--)
                {
                    host.Step(input);
                    input = input.WithoutPresses();
                    for (var player = 0; player < ships.Length; player++)
                        Record(player, ShipState.Of(simulation, player));
                    RecordSpeed();
                }
            }
            else
            {
                // What the player adjusted last time must not get lost while the game waits.
                if (input.Settings != null)
                    controls.AskFor(input.Settings);
                RecordSpeed();
            }
            session.SendSnapshot(host.Describe());

            void RecordSpeed() => comparison.Record(
                simulation.Model, simulation.SpeedLimitOn, ships[0].Velocity.magnitude, values.Display);
        }

        private void RunGuest(int ticks, float seconds)
        {
            if (ticks > 0)
            {
                var input = controls.Read(
                    values, ticks * guest.TickSeconds, guest.Model, ships[setup.Player].Velocity.magnitude);
                for (; ticks > 0; ticks--)
                {
                    guest.Add(input);
                    input = input.WithoutPresses();
                }
                session.SendInput(guest.ToSend());
            }
            guest.Advance(seconds);
            // Before the first message of the host, nobody knows how this match flies.
            if (!guest.HasBegun)
                return;
            for (var player = 0; player < ships.Length; player++)
                Record(player, guest.ShipOf(player));
            comparison.Record(
                guest.Model, guest.SpeedLimitOn, ships[setup.Player].Velocity.magnitude, values.Display);
        }

        private void Record(int player, in ShipState ship)
        {
            var (view, before) = (views[player], ships[player]);
            ships[player] = ship;
            view.gameObject.SetActive(!ship.Destroyed);
            if (ship.Destroyed && !before.Destroyed)
                Instantiate(explosionPrefab, ship.Position, Quaternion.identity);
            if (ship.Returns == before.Returns)
            {
                view.Record(ship);
                return;
            }
            view.Place(ship);
            if (player == setup.Player)
                followCamera.Snap(view.transform, values.Camera);
        }

        private void Show(float seconds)
        {
            // Snapshots are already blended for this very moment.
            var blend = host != null ? clock.Blend : 1f;
            var model = host != null ? host.Simulation.Model : guest.Model;
            for (var player = 0; player < views.Length; player++)
                PilotDisplay.ShowShip(views[player], ships[player], blend, values, model, seconds);
            var own = views[setup.Player];
            display.ShowAround(own, ships[setup.Player], values, model, seconds, controls.MouseCaptured);

            var round = Round;
            var screen = new Vector2(Screen.width, Screen.height);
            cargoView.Show(
                round, round?.Carrier is int carrier ? views[carrier].transform : null, round?.Carrier == setup.Player,
                followCamera.View.transform.position, values.Round, seconds);
            powerEffects.Show(ships, views, values.ForceField.Range);
            roundDisplay.enabled = !multiplayerPanel.IsOpen;
            roundDisplay.Show(
                round, ships[setup.Player], setup.Player, setup.Teams, host != null,
                multiplayerPanel.LayoutFor(screen).Label.yMin / screen.y, values.Display, seconds);
            Mark(round, own.transform.position);
        }

        private void Mark(RoundView round, Vector3 own)
        {
            playerMarkers.Begin(values.Display);
            var view = followCamera.View;
            if (round != null)
            {
                if (round.Phase != RoundPhase.Hunt)
                    return;
                for (var player = 0; player < views.Length; player++)
                {
                    if (player != setup.Player && player != round.Carrier && !ships[player].Destroyed
                        && setup.Teams[player] == setup.Teams[setup.Player])
                        playerMarkers.AddShip(view, own, views[player].transform.position, "Allié ", setup.Teams[player]);
                }
                if (!round.Found)
                {
                    // Until somebody finds the Cargo, only the eyes of the player may help to find it.
                    var camera = view.transform.position;
                    if (PlayerMarkers.IsInPicture(view, round.Cargo) && CargoView.IsInSight(
                            gameObject.scene.GetPhysicsScene(), camera, round.Cargo, values.Display.CargoSightDistance))
                        playerMarkers.Add(view, own, round.Cargo, "Marchandise ", ScreenDrawing.Cargo);
                    return;
                }
                playerMarkers.Add(view, own, round.PointB, "Livraison ", ScreenDrawing.Cargo);
                if (round.Carrier is not int carrier)
                    playerMarkers.Add(view, own, round.Cargo, "Marchandise ", ScreenDrawing.Cargo);
                else if (carrier != setup.Player)
                    playerMarkers.AddShip(view, own, views[carrier].transform.position, "Porteur ", setup.Teams[carrier]);
                return;
            }
            if (!values.Network.ShowsPlayers)
                return;
            for (var player = 0; player < views.Length; player++)
            {
                if (player != setup.Player)
                {
                    playerMarkers.AddShip(view, own, views[player].transform.position, "", setup.Teams[player]);
                }
            }
        }

        private void OnDestroy()
        {
            if (session != null && host != null)
                session.InputArrived -= host.Receive;
            if (session != null && guest != null)
                session.SnapshotArrived -= guest.Receive;
            // An open panel has the mouse, and gives it back first. Both are null when Begin did not get that far.
            multiplayerPanel?.Close();
            settingsPanel?.Close();
            rematch?.Dispose();
            // Another match of the same session comes next, or none.
            var goesOn = session != null && session.Setup != null;
            mouseSteers = goesOn && controls != null && controls.MouseCaptured;
            if (!goesOn)
                chosen = null;
            else if (host != null && host.Simulation.Tick > 0)
                chosen = (host.Simulation.Model, host.Simulation.SpeedLimitOn);
            controls?.Dispose();
        }
    }
}
