using System;
using System.Collections.Generic;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Net
{
    /// <summary>
    /// A match on a PC that joined. It decides nothing: it collects what the player does for the host, and shows
    /// the snapshots of the host a moment later, so that movement is smooth between them.
    /// </summary>
    public sealed class GuestMatch
    {
        // How much of the time of a new snapshot counts. They come at uneven moments, and the clock must not.
        private const float ClockBlend = 0.05f;

        // In seconds. After a longer pause the picture jumps to the present instead of running after it.
        private const float LongestCatchUp = 0.25f;

        private readonly MatchSetup setup;
        private readonly List<Snapshot> snapshots = new List<Snapshot>();
        private readonly List<ShipInput> unconfirmed = new List<ShipInput>();
        private readonly List<(long number, ShipInput input)> olderPresses = new List<(long, ShipInput)>();
        private long firstUnconfirmed = 1;

        // In ticks: the time on this PC, and what to add for the time of the host.
        private double clock;
        private double? toHost;
        private bool newestArrived;
        private long measuredTick;
        private double shown;
        private (FlightModel model, FlightSettings settings)? tunedFor;

        public GuestMatch(MatchSetup setup)
        {
            this.setup = setup;
            Tune(FlightModels.Reference, FlightSettings.None);
        }

        public float TickSeconds => 1f / setup.Tuning.TicksPerSecond;

        /// <summary>The values of this moment, like those of the simulation. It stays the same object.</summary>
        public GameTuningData Tuning { get; } = new GameTuningData();

        /// <summary>Whether there is anything to show yet.</summary>
        public bool HasBegun => snapshots.Count > 0;

        public FlightModel Model => HasBegun ? snapshots[0].Model : FlightModels.Reference;

        public bool SpeedLimitOn => HasBegun && snapshots[0].SpeedLimitOn;

        /// <summary>The Cargo and the score that the player sees now. Null in a free flight.</summary>
        public RoundView Round => HasBegun ? snapshots[0].Round : null;

        /// <summary>The tick that the player sees now.</summary>
        public long ShownTick => (long)shown;

        /// <summary>Takes one input for one tick.</summary>
        public void Add(in ShipInput input)
        {
            unconfirmed.Add(input);
            if (unconfirmed.Count <= InputMessage.MostInputs)
                return;
            // The host has not answered for almost a third of a second. It will go on without the oldest steering,
            // but not without the presses. They keep their numbers, because the host may know them already.
            var oldest = unconfirmed[0];
            if (!oldest.Equals(oldest.WithoutPresses()))
            {
                olderPresses.Add((firstUnconfirmed, oldest));
                if (olderPresses.Count > InputMessage.MostOlder)
                    olderPresses.RemoveAt(0);
            }
            unconfirmed.RemoveAt(0);
            firstUnconfirmed++;
        }

        /// <summary>Everything the host has not confirmed. Send it after every frame with a new input.</summary>
        public InputMessage ToSend() => new InputMessage
        {
            Match = setup.Match,
            First = firstUnconfirmed,
            ShownTick = ShownTick,
            Older = olderPresses.ToArray(),
            Inputs = unconfirmed.ToArray(),
        };

        public void Receive(Snapshot snapshot)
        {
            if (snapshot.Match != setup.Match || snapshot.Ships.Length != setup.Teams.Length)
                return;
            Confirm(snapshot.NewestInputs[setup.Player]);

            newestArrived |= !HasBegun || snapshot.Tick >= snapshots[snapshots.Count - 1].Tick;
            // They can arrive in another order than they were sent.
            var place = snapshots.Count;
            while (place > 0 && snapshots[place - 1].Tick > snapshot.Tick)
                place--;
            if (place > 0 && snapshots[place - 1].Tick == snapshot.Tick)
                snapshots[place - 1] = snapshot;
            else if (place > 0 || snapshots.Count == 0)
                snapshots.Insert(place, snapshot);
            Forget();
        }

        /// <summary>Call once per frame, after the messages of this frame.</summary>
        public void Advance(float seconds)
        {
            clock += seconds / TickSeconds;
            if (!HasBegun)
                return;
            if (newestArrived)
                FollowHost(snapshots[snapshots.Count - 1].Tick);
            // Never back in time, only slower.
            shown = Math.Max(shown, WantedTick);
            Forget();
            Tune(Model, snapshots[0].Settings);
        }

        /// <summary>Where the Ship of this player is in the picture now. Only once the match has begun.</summary>
        public ShipState ShipOf(int player)
        {
            if (snapshots.Count == 1)
                return snapshots[0].Ships[player];
            var (earlier, later) = (snapshots[0], snapshots[1]);
            var blend = (float)((shown - earlier.Tick) / (later.Tick - earlier.Tick));
            return ShipState.Between(earlier.Ships[player], later.Ships[player], Mathf.Clamp01(blend));
        }

        /// <summary>
        /// Once per frame at most, and only for the newest snapshot. After a pause of the network many arrive
        /// together, and all but the last one are from the past.
        /// </summary>
        private void FollowHost(long newest)
        {
            var measured = newest - clock;
            var error = toHost is double known ? measured - known : 0d;
            // Before everyone is here, the host sends the first tick again and again.
            var stands = newest == measuredTick;
            if (toHost == null || stands || Math.Abs(error) * TickSeconds > LongestCatchUp)
                toHost = measured;
            else
                toHost += error * ClockBlend;
            measuredTick = newest;
            newestArrived = false;
        }

        private double WantedTick =>
            Math.Clamp(clock + toHost.Value - setup.Tuning.Network.SnapshotDelay / TickSeconds,
                0d, snapshots[snapshots.Count - 1].Tick);

        /// <summary>Keeps the one that is shown now and all later ones.</summary>
        private void Forget()
        {
            while (snapshots.Count >= 2 && snapshots[1].Tick <= shown)
                snapshots.RemoveAt(0);
        }

        private void Confirm(long newest)
        {
            var confirmed = (int)Math.Clamp(newest - firstUnconfirmed + 1, 0L, unconfirmed.Count);
            unconfirmed.RemoveRange(0, confirmed);
            firstUnconfirmed += confirmed;
            olderPresses.RemoveAll(press => press.number <= newest);
        }

        /// <summary>The camera, the controls and the display of this PC follow what the host adjusts.</summary>
        private void Tune(FlightModel model, FlightSettings settings)
        {
            if (tunedFor is var (tunedModel, tunedSettings) && tunedModel == model && tunedSettings.Equals(settings))
                return;
            tunedFor = (model, settings);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(setup.Tuning), Tuning);
            settings.ApplyTo(Tuning, model);
        }
    }
}
