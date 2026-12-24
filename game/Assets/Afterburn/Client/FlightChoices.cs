using Afterburn.Rules;
using Afterburn.Sim;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// What comes along from one arena to the next: only the place changes, not how the player chose to fly.
    /// SavedSettings keeps the sliders.
    /// </summary>
    public static class FlightChoices
    {
        private static (FlightModel model, bool speedLimitOn, bool mouseSteers)? kept;

        /// <summary>The editor keeps static values from one Play to the next, and each starts without a choice.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Forget() => kept = null;

        /// <summary>Call before leaving an arena. An open panel has the mouse, and gives it back first.</summary>
        public static void Keep(MatchSimulation simulation, PlayerControls controls, SettingsPanel panel)
        {
            panel.Close();
            kept = (simulation.Model, simulation.SpeedLimitOn, controls.MouseCaptured);
        }

        /// <summary>Call once at the start of a flight. Without a change of arena before, it does nothing.</summary>
        public static void GiveBack(MatchSimulation simulation, PlayerControls controls)
        {
            if (kept is var (model, speedLimitOn, mouseSteers))
            {
                simulation.Step(new[]
                {
                    new ShipInput(default, toggleSpeedLimit: simulation.SpeedLimitOn != speedLimitOn, chosenModel: model),
                });
                controls.MouseCaptured = mouseSteers;
            }
            Forget();
        }
    }
}
