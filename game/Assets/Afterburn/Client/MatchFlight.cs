using System.Linq;
using Afterburn.Net;
using Afterburn.Rules;
using Afterburn.Sim;
using UnityEngine;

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

        // Only for the host, who chooses them for everyone.
        private SettingsPanel settingsPanel;
        private ArenaChoice arenaChoice;

        // From one arena of a session to the next: only the place changes, not how the players chose to fly.
        private static bool mouseSteers;
        private static (FlightModel model, bool speedLimitOn)? chosen;

        /// <summary>The editor keeps static values from one Play to the next, and each starts without a choice.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => (mouseSteers, chosen) = (false, null);

        /// <summary>One per player, as they are shown now.</summary>
        public ShipState[] Ships => ships;

        /// <summary>Whether the game runs, so whether every player is here.</summary>
        public bool HasBegun => host != null ? host.EveryoneIsHere : guest.HasBegun;

        public void Begin(Multiplayer multiplayer, SoloFlight.Parts parts)
        {
            session = multiplayer.Session;
            setup = session.Setup;
            var starts = StartPlaces.For(
                FindObjectsByType<TeamStart>(), setup.Teams, setup.Tuning.Network.StartSpacing);
            controls = new PlayerControls(parts.ControlsAsset) { MouseCaptured = mouseSteers };
            comparison = gameObject.AddComponent<FlightComparison>();
            followCamera = parts.FollowCamera;
            display = new PilotDisplay(
                followCamera, parts.FlightStatus, comparison, gameObject.AddComponent<TravelMarker>());
            playerMarkers = gameObject.AddComponent<PlayerMarkers>();
            if (session.IsHost)
                Host(parts, starts);
            else
                Join();

            clock = new TickClock(1f / setup.Tuning.TicksPerSecond);
            multiplayerPanel = gameObject.AddComponent<MultiplayerPanel>();
            multiplayerPanel.Begin(parts.ControlsAsset, controls, multiplayer, setup.Arena, setup.Tuning, settingsPanel);
            ships = starts.Select(start => new ShipState
            {
                Position = start.position, Rotation = start.rotation, EnginesOn = true,
            }).ToArray();
            views = setup.Teams.Select(team => Instantiate(parts.ShipViewOf(team))).ToArray();
            for (var player = 0; player < views.Length; player++)
                views[player].Place(ships[player]);
            followCamera.Snap(views[setup.Player].transform, values.Camera);
        }

        private void Host(SoloFlight.Parts parts, Pose[] starts)
        {
            var bodies = starts.Select(start => Instantiate(parts.ShipPrefab, start.position, start.rotation)).ToArray();
            var simulation = new MatchSimulation(
                gameObject.scene.GetPhysicsScene(), parts.Tuning.BeginPlay(), bodies, chosen?.model ?? FlightModels.Reference);
            host = new HostMatch(simulation, setup.Match);
            values = simulation.Tuning;
            session.InputArrived += host.Receive;
            settingsPanel = gameObject.AddComponent<SettingsPanel>();
            settingsPanel.Begin(parts.ControlsAsset, controls, simulation, comparison);
            arenaChoice = gameObject.AddComponent<ArenaChoice>();
            arenaChoice.Begin(parts.ControlsAsset, values.Display, setup.Arena);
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
            var busy = multiplayerPanel.Read();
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
                if (simulation.Tick == 0 && chosen is var (_, speedLimitOn) && speedLimitOn != simulation.SpeedLimitOn)
                    input = InputQueue.Together(new ShipInput(default, toggleSpeedLimit: true), input);
                for (; ticks > 0; ticks--)
                {
                    host.Step(input);
                    input = input.WithoutPresses();
                    for (var player = 0; player < ships.Length; player++)
                    {
                        ships[player] = ShipState.Of(simulation, player);
                        views[player].Record(ships[player]);
                    }
                    Record();
                }
            }
            else
            {
                // What the player adjusted last time must not get lost while the game waits.
                if (input.Settings != null)
                    controls.AskFor(input.Settings);
                Record();
            }
            session.SendSnapshot(host.Describe());

            void Record() => comparison.Record(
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
            if (guest.HasBegun)
            {
                for (var player = 0; player < ships.Length; player++)
                {
                    ships[player] = guest.ShipOf(player);
                    views[player].Record(ships[player]);
                }
            }
            comparison.Record(
                guest.Model, guest.SpeedLimitOn, ships[setup.Player].Velocity.magnitude, values.Display);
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

            playerMarkers.Begin(values.Display);
            if (!values.Network.ShowsPlayers)
                return;
            for (var player = 0; player < views.Length; player++)
            {
                if (player != setup.Player)
                {
                    playerMarkers.Add(
                        followCamera.View, own.transform.position, views[player].transform.position,
                        setup.Teams[player]);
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
