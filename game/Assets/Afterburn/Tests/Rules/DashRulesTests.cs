using System;
using System.Numerics;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class DashRulesTests
    {
        private const float Tolerance = 0.001f;

        private static DashTuning Sensible() => new DashTuning { Speed = 50f, Cooldown = 2f, LeastSteering = 0.2f };

        /// <summary>Turned to the right by 90 degrees, with the nose 30 degrees up.</summary>
        private static readonly Quaternion Tilted =
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f)
            * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 6f);

        private static readonly Vector3 TiltedNose = new Vector3(MathF.Cos(MathF.PI / 6f), 0.5f, 0f);

        [Test]
        public void PushFollowsTheSteeringLikeThrustDoes()
        {
            AssertPush(new Vector3(0f, 0f, 1f), TiltedNose);
            AssertPush(new Vector3(0f, 0f, -1f), -TiltedNose);
            AssertPush(new Vector3(1f, 0f, 0f), -Vector3.UnitZ);
            // Up and down are the world's, whatever the nose does.
            AssertPush(new Vector3(0f, 1f, 0f), Vector3.UnitY);
            AssertPush(new Vector3(0f, -1f, 0f), -Vector3.UnitY);
        }

        [Test]
        public void PushGoesAlongTheNoseWithoutADirection()
        {
            AssertPush(Vector3.Zero, TiltedNose);
            // A finger resting on a trigger, or a stick that does not quite return to its centre.
            AssertPush(new Vector3(0f, -0.1f, 0f), TiltedNose);
        }

        [Test]
        public void PushIsAlwaysAtFullStrength([Values(0.25f, 0.6f, 1f)] float stick) =>
            AssertPush(new Vector3(stick, 0f, 0f), -Vector3.UnitZ);

        private static readonly Action<DashTuning>[] Mistakes =
        {
            tuning => tuning.Speed = 0f,
            tuning => tuning.Speed = float.NaN,
            tuning => tuning.Speed = float.PositiveInfinity,
            tuning => tuning.Cooldown = -1f,
            tuning => tuning.Cooldown = float.PositiveInfinity,
            tuning => tuning.LeastSteering = 0f,
            tuning => tuning.LeastSteering = 1.1f,
        };

        [Test]
        public void ValuesThatBreakTheDashAreExplained([Range(0, 6)] int mistake)
        {
            var tuning = Sensible();
            Assert.That(tuning.FindProblem(), Is.Null);
            Mistakes[mistake](tuning);
            Assert.That(tuning.FindProblem(), Is.Not.Null.And.Not.Empty);
        }

        private static void AssertPush(Vector3 move, Vector3 direction)
        {
            var push = Dash.Push(new ShipInput(move), Tilted, Sensible());
            Assert.That(Vector3.Distance(push, direction * Sensible().Speed), Is.LessThan(Tolerance));
        }
    }
}
