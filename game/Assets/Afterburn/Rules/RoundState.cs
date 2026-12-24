using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// Finding, carrying and delivering the Cargo, one Round after the other, and what happens to destroyed Ships.
    /// It knows nothing about physics: the simulation tells it about impacts and where the Ships are.
    /// </summary>
    public sealed class RoundState : IRounds
    {
        private readonly MatchPlan plan;
        private readonly GameTuningData tuning;
        private readonly int[] score;
        private readonly float[] hulls;
        private readonly float[] worst;
        private readonly int[] returnTicksLeft;
        private readonly int[] returns;
        private readonly int[] graspTicksLeft;
        private int round;

        public RoundState(MatchPlan plan, GameTuningData tuning)
        {
            this.plan = plan;
            this.tuning = tuning;
            var players = plan.Teams.Count;
            score = new int[plan.Teams.Max() + 1];
            hulls = new float[players];
            worst = new float[players];
            returnTicksLeft = new int[players];
            returns = new int[players];
            graspTicksLeft = new int[players];
            Hide();
        }

        public RoundPhase Phase { get; private set; }

        public bool Found { get; private set; }

        public int? Carrier { get; private set; }

        public Vector3 Cargo { get; private set; }

        public Vector3 PointB => Route.PointB;

        public IReadOnlyList<int> Score => score;

        public int? LastWinner { get; private set; }

        public int PauseTicksLeft { get; private set; }

        private CargoRoute Route => plan.Routes[round % plan.Routes.Count];

        public float Hull(int player) => hulls[player];

        public bool IsDestroyed(int player) => hulls[player] <= 0f;

        public int ReturnTicksLeft(int player) => returnTicksLeft[player];

        public int Returns(int player) => returns[player];

        /// <summary>
        /// Call in every tick for every player, before EndTick. An impact can last for more than one tick, but it
        /// counts once, with the worst of them: a Ship can graze a rock and hit the next one a tick later.
        /// </summary>
        /// <param name="damage">Of the worst impact in this tick, or 0.</param>
        public void Strike(int player, float damage)
        {
            if (IsDestroyed(player))
                return;
            // Without the check for 1, rounding could leave a little Hull after a deadly impact.
            hulls[player] = damage >= 1f ? 0f : MathF.Max(0f, hulls[player] - MathF.Max(0f, damage - worst[player]));
            worst[player] = damage > 0f ? MathF.Max(worst[player], damage) : 0f;
            if (IsDestroyed(player))
                returnTicksLeft[player] = Ticks(tuning.Hull.ReturnSeconds);
        }

        /// <summary>Call at the end of every tick, after the impacts.</summary>
        /// <param name="places">Of the Ships, now.</param>
        /// <param name="drops">Which players want to let go of the Cargo.</param>
        public void EndTick(IReadOnlyList<Vector3> places, IReadOnlyList<bool> drops)
        {
            if (Phase == RoundPhase.Hunt)
            {
                Release(places, drops);
                PickUp(places);
                Deliver();
            }
            else if (Phase == RoundPhase.Delivered && --PauseTicksLeft <= 0)
            {
                StartNextRound();
                return;
            }
            for (var player = 0; player < hulls.Length; player++)
            {
                graspTicksLeft[player] = Math.Max(0, graspTicksLeft[player] - 1);
                if (IsDestroyed(player) && --returnTicksLeft[player] <= 0)
                    Return(player);
            }
        }

        private void Release(IReadOnlyList<Vector3> places, IReadOnlyList<bool> drops)
        {
            if (Carrier is not int carrier)
                return;
            Cargo = places[carrier];
            if (IsDestroyed(carrier))
                Carrier = null;
            else if (drops[carrier])
            {
                Carrier = null;
                // Not the tick of the drop itself, which EndTick takes off again.
                graspTicksLeft[carrier] = Ticks(tuning.Round.DropSeconds) + 1;
            }
        }

        /// <summary>The nearest one gets it. When two are equally near, nobody does until the next tick.</summary>
        private void PickUp(IReadOnlyList<Vector3> places)
        {
            if (Carrier != null)
                return;
            int? nearest = null;
            var least = float.PositiveInfinity;
            for (var player = 0; player < hulls.Length; player++)
            {
                var distance = Vector3.Distance(places[player], Cargo);
                if (IsDestroyed(player) || graspTicksLeft[player] > 0 || distance > tuning.Round.PickUpDistance
                    || distance > least)
                    continue;
                nearest = distance == least ? null : player;
                least = distance;
            }
            if (nearest is not int finder)
                return;
            Carrier = finder;
            Cargo = places[finder];
            Found = true;
        }

        private void Deliver()
        {
            if (Carrier is not int carrier || Vector3.Distance(Cargo, PointB) > tuning.Round.DeliveryDistance)
                return;
            var team = plan.Teams[carrier];
            LastWinner = team;
            Carrier = null;
            Cargo = PointB;
            if (++score[team] >= tuning.Round.RoundsToWin)
            {
                Phase = RoundPhase.MatchOver;
                return;
            }
            Phase = RoundPhase.Delivered;
            PauseTicksLeft = Ticks(tuning.Round.PauseSeconds);
        }

        private void StartNextRound()
        {
            round++;
            Hide();
            for (var player = 0; player < hulls.Length; player++)
                Return(player);
        }

        private void Hide()
        {
            Phase = RoundPhase.Hunt;
            Found = false;
            PauseTicksLeft = 0;
            Cargo = Route.PointA;
            Array.Fill(hulls, 1f);
        }

        private void Return(int player)
        {
            hulls[player] = 1f;
            worst[player] = 0f;
            returnTicksLeft[player] = 0;
            graspTicksLeft[player] = 0;
            returns[player]++;
        }

        private int Ticks(float seconds) => (int)MathF.Round(seconds * tuning.TicksPerSecond);
    }
}
