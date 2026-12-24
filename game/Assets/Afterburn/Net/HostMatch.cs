using System;
using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using Afterburn.Sim;

namespace Afterburn.Net
{
    /// <summary>
    /// A match on the PC that decides everything. It gives the simulation one input per player in every tick, and
    /// describes the result for the other PCs. It knows nothing about connections.
    /// </summary>
    public sealed class HostMatch
    {
        private readonly int match;
        private readonly NetworkTuning tuning;
        private readonly LocalPilot local = new LocalPilot();
        private readonly RemotePilot[] remotes;
        private readonly ShipInput[] inputs;
        private FlightSettings inUse = FlightSettings.None;
        private (FlightSettings settings, FlightSettings leftOut) inUseFrom;

        /// <param name="match">The number in its MatchSetup.</param>
        public HostMatch(MatchSimulation simulation, int match)
        {
            Simulation = simulation;
            this.match = match;
            tuning = simulation.Originals.Network;
            inputs = new ShipInput[simulation.Ships.Count];
            remotes = Enumerable.Range(1, inputs.Length - 1)
                .Select(_ => new RemotePilot(tuning.SpareInputs, simulation.Originals.TicksPerSecond)).ToArray();
        }

        public MatchSimulation Simulation { get; }

        /// <summary>Nobody gets a head start: the game waits until every PC has loaded the arena.</summary>
        public bool EveryoneIsHere => remotes.All(pilot => pilot.Newest > 0);

        /// <summary>How long the host's own inputs wait now, in seconds.</summary>
        public float LocalDelay => local.Delay * Simulation.TickSeconds;

        /// <param name="player">From 1, because the host is player 0.</param>
        public void Receive(int player, InputMessage message)
        {
            if (message.Match == match && player >= 1 && player <= remotes.Length)
                remotes[player - 1].Receive(message);
        }

        /// <summary>Advances the game by one tick, if everyone is here.</summary>
        public void Step(in ShipInput own)
        {
            if (!EveryoneIsHere)
                return;
            if (Simulation.Tick == 0)
            {
                foreach (var pilot in remotes)
                    pilot.Begin();
            }
            var slowest = 0f;
            for (var i = 0; i < remotes.Length; i++)
            {
                inputs[i + 1] = remotes[i].Take(Simulation.Tick);
                slowest = Math.Max(slowest, remotes[i].Delay);
            }
            inputs[0] = local.Take(own, Math.Min(slowest, tuning.MostHostDelay / Simulation.TickSeconds));
            Simulation.Step(inputs);
        }

        public Snapshot Describe()
        {
            var newest = new long[inputs.Length];
            for (var i = 0; i < remotes.Length; i++)
                newest[i + 1] = remotes[i].Newest;
            return new Snapshot
            {
                Match = match,
                Tick = Simulation.Tick,
                Model = Simulation.Model,
                SpeedLimitOn = Simulation.SpeedLimitOn,
                Settings = SettingsInUse(),
                Ships = Enumerable.Range(0, inputs.Length).Select(player => ShipState.Of(Simulation, player)).ToArray(),
                NewestInputs = newest,
                Round = RoundView.Of(Simulation),
            };
        }

        /// <summary>Without what the simulation leaves out, because the other PCs must show what really happens.</summary>
        private FlightSettings SettingsInUse()
        {
            var from = (Simulation.Settings, Simulation.LeftOut);
            if (ReferenceEquals(from.Settings, inUseFrom.settings) && ReferenceEquals(from.LeftOut, inUseFrom.leftOut))
                return inUse;
            inUseFrom = from;
            inUse = from.Settings;
            for (var model = 0; model < FlightModels.All.Count; model++)
            {
                foreach (var setting in FlightSliders.All)
                {
                    if (from.LeftOut.Of((FlightModel)model, setting) != null)
                        inUse = inUse.With((FlightModel)model, setting, null);
                }
            }
            return inUse;
        }
    }
}
