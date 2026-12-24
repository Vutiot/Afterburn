using System;
using System.Collections.Generic;
using Afterburn.Rules;
using Unity.Collections;
using UnityEngine;

namespace Afterburn.Sim
{
    /// <summary>
    /// Runs the physics step and finds the worst damage that the arena does to each Ship in it. Ships that hit each
    /// other only push each other.
    /// </summary>
    internal sealed class Impacts
    {
        private readonly PhysicsScene physics;
        private readonly HullTuning tuning;
        private readonly Dictionary<Component, int> players = new Dictionary<Component, int>();
        private readonly Vector3[] velocities;
        private readonly float[] damage;

        public Impacts(PhysicsScene physics, IReadOnlyList<ShipBody> ships, HullTuning tuning)
        {
            this.physics = physics;
            this.tuning = tuning;
            velocities = new Vector3[ships.Count];
            damage = new float[ships.Count];
            for (var player = 0; player < ships.Count; player++)
                players[ships[player].ReportContacts()] = player;
        }

        /// <summary>In the last step. 0 without an impact.</summary>
        public float Damage(int player) => damage[player];

        public void Simulate(IReadOnlyList<ShipBody> ships, float seconds)
        {
            for (var player = 0; player < ships.Count; player++)
                velocities[player] = ships[player].SpeedOfNextStep(seconds);
            Array.Clear(damage, 0, damage.Length);
            Physics.ContactEvent += Collect;
            try
            {
                physics.Simulate(seconds);
            }
            finally
            {
                Physics.ContactEvent -= Collect;
            }
        }

        private void Collect(PhysicsScene scene, NativeArray<ContactPairHeader>.ReadOnly headers)
        {
            if (scene != physics)
                return;
            for (var i = 0; i < headers.Length; i++)
            {
                var header = headers[i];
                // Only the arena has no body.
                if (header.body != null && header.otherBody != null)
                    continue;
                var body = header.body != null ? header.body : header.otherBody;
                if (body == null || !players.TryGetValue(body, out var player))
                    continue;
                for (var pair = 0; pair < header.pairCount; pair++)
                    Measure(player, body, header.GetContactPair(pair));
            }
        }

        private void Measure(int player, Component body, in ContactPair pair)
        {
            if (pair.isCollisionExit)
                return;
            // Normals point towards the first collider.
            var first = pair.collider.attachedRigidbody == body;
            var surface = first ? pair.otherCollider : pair.collider;
            if (surface.GetComponent<ArenaLimit>() != null)
                return;
            var floor = surface.GetComponent<ArenaFloor>() != null;
            for (var i = 0; i < pair.contactCount; i++)
            {
                var normal = pair.GetContactPoint(i).normal;
                var speed = Vector3.Dot(velocities[player], first ? -normal : normal);
                damage[player] = Mathf.Max(damage[player], ImpactResolver.Damage(speed, floor, tuning));
            }
        }
    }
}
