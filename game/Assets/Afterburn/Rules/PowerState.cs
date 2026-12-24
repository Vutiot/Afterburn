using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// The Force Field and the hook of every player: whether they are ready, and who holds whom. The simulation tells
    /// it where the Ships are, and applies the speeds that it gives.
    /// </summary>
    public sealed class PowerState
    {
        private readonly IReadOnlyList<int> teams;
        private readonly GameTuningData tuning;
        private readonly int[] fieldTicksLeft;
        private readonly int[] grappleTicksLeft;
        private readonly int[] holdTicksLeft;
        private readonly int[] looseTicksLeft;
        private readonly int?[] held;

        public PowerState(IReadOnlyList<int> teams, GameTuningData tuning)
        {
            this.teams = teams;
            this.tuning = tuning;
            fieldTicksLeft = new int[teams.Count];
            grappleTicksLeft = new int[teams.Count];
            holdTicksLeft = new int[teams.Count];
            looseTicksLeft = new int[teams.Count];
            held = new int?[teams.Count];
        }

        /// <summary>0 when the Force Field is ready.</summary>
        public int ForceFieldTicksLeft(int player) => fieldTicksLeft[player];

        /// <summary>0 when the hook is ready.</summary>
        public int GrappleTicksLeft(int player) => grappleTicksLeft[player];

        /// <summary>The opponent on the hook of this player, or null.</summary>
        public int? Held(int player) => held[player];

        /// <summary>Uses the Force Field if it is ready. Otherwise nothing changes, not even the cooldown.</summary>
        public bool TryForceField(int player)
        {
            if (fieldTicksLeft[player] > 0)
                return false;
            fieldTicksLeft[player] = Ticks(tuning.ForceField.Cooldown);
            return true;
        }

        /// <summary>Call for everyone whom a Force Field throws.</summary>
        public void Loosen(int player) => looseTicksLeft[player] = Ticks(tuning.ForceField.LooseSeconds);

        /// <summary>How well the Engines of this player answer, from 0 to 1. A Dash works as always.</summary>
        public float EngineShare(int player)
        {
            var share = looseTicksLeft[player] > 0 ? tuning.ForceField.LooseEngines : 1f;
            for (var other = 0; other < teams.Count; other++)
            {
                if (held[other] == player)
                    share = MathF.Min(share, tuning.Grapple.HeldEngines);
            }
            return share;
        }

        /// <summary>The speed that the Force Field of one Ship adds to another one.</summary>
        public Vector3 Push(Vector3 from, Vector3 to)
        {
            var way = to - from;
            var distance = way.Length();
            // Nobody can tell which way is away for two Ships at the same place.
            if (distance >= tuning.ForceField.Range || distance == 0f)
                return Vector3.Zero;
            return way / distance * (tuning.ForceField.Speed * (1f - distance / tuning.ForceField.Range));
        }

        /// <summary>
        /// Throws the hook if it is ready, at the opponent nearest to the nose of the Ship. The cooldown also starts
        /// when it catches nobody.
        /// </summary>
        /// <param name="forward">Where the nose points, one metre long.</param>
        /// <param name="canReach">Whether a player flies and no wall is on the way.</param>
        public bool TryGrapple(int player, Vector3 forward, IReadOnlyList<Vector3> places, Func<int, bool> canReach)
        {
            if (grappleTicksLeft[player] > 0)
                return false;
            var grapple = tuning.Grapple;
            var best = MathF.Cos(grapple.AimAngle * MathF.PI / 180f);
            int? caught = null;
            for (var other = 0; other < teams.Count; other++)
            {
                var way = places[other] - places[player];
                var distance = way.Length();
                if (!AreOpponents(player, other) || distance > grapple.Range || distance <= grapple.LetGoDistance)
                    continue;
                var aim = Vector3.Dot(way / distance, forward);
                if (aim < best || !canReach(other))
                    continue;
                best = aim;
                caught = other;
            }
            held[player] = caught;
            holdTicksLeft[player] = caught == null ? 0 : Ticks(grapple.Seconds);
            grappleTicksLeft[player] = Ticks(caught == null ? grapple.MissCooldown : grapple.Cooldown);
            return true;
        }

        /// <summary>
        /// The speed that the hook of this player adds to the opponent on it in this tick. It lets go when the
        /// opponent is near enough or cannot be reached any more.
        /// </summary>
        /// <param name="approach">The velocity of the opponent, seen from this player.</param>
        public Vector3 Pull(int player, IReadOnlyList<Vector3> places, Vector3 approach, bool canReach)
        {
            if (held[player] is not int other)
                return Vector3.Zero;
            var way = places[player] - places[other];
            var distance = way.Length();
            if (!canReach || distance <= tuning.Grapple.LetGoDistance)
            {
                LetGo(player);
                return Vector3.Zero;
            }
            var direction = way / distance;
            var missing = tuning.Grapple.Speed - Vector3.Dot(approach, direction);
            return direction * Math.Clamp(missing, 0f, tuning.Grapple.Pull / tuning.TicksPerSecond);
        }

        public bool AreOpponents(int player, int other) => teams[player] != teams[other];

        /// <summary>For a player who begins again: everything is ready, and nobody holds them.</summary>
        public void Restart(int player)
        {
            fieldTicksLeft[player] = grappleTicksLeft[player] = looseTicksLeft[player] = 0;
            LetGo(player);
            for (var other = 0; other < teams.Count; other++)
            {
                if (held[other] == player)
                    LetGo(other);
            }
        }

        /// <summary>Call once at the end of every tick.</summary>
        public void EndTick()
        {
            for (var player = 0; player < teams.Count; player++)
            {
                fieldTicksLeft[player] = Math.Max(0, fieldTicksLeft[player] - 1);
                grappleTicksLeft[player] = Math.Max(0, grappleTicksLeft[player] - 1);
                looseTicksLeft[player] = Math.Max(0, looseTicksLeft[player] - 1);
                if (held[player] != null && --holdTicksLeft[player] <= 0)
                    LetGo(player);
            }
        }

        private void LetGo(int player) => (held[player], holdTicksLeft[player]) = (null, 0);

        private int Ticks(float seconds) => (int)MathF.Round(seconds * tuning.TicksPerSecond);
    }
}
