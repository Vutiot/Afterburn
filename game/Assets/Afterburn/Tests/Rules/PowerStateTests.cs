using System.Numerics;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class PowerStateTests
    {
        private GameTuningData tuning;
        private PowerState powers;
        private Vector3[] places;

        [SetUp]
        public void Begin()
        {
            tuning = new GameTuningData
            {
                TicksPerSecond = 10,
                ForceField = new ForceFieldTuning { Range = 40f, Speed = 100f, LooseSeconds = 0.5f, LooseEngines = 0.2f, Cooldown = 5f },
                Grapple = new GrappleTuning
                {
                    Range = 100f, AimAngle = 10f, Seconds = 1f, Pull = 200f, Speed = 50f, HeldEngines = 0.1f, LetGoDistance = 10f,
                    Cooldown = 3f, MissCooldown = 1f,
                },
            };
            // 0 and 3 are in one team.
            powers = new PowerState(new[] { 0, 1, 1, 0 }, tuning);
            places = new[] { Vector3.Zero, new Vector3(5f, 0f, 60f), new Vector3(0f, 0f, 80f), new Vector3(0f, 0f, 30f) };
        }

        [Test]
        public void PushIsStrongestUpCloseAndEndsAtItsRange()
        {
            Assert.That(powers.Push(Vector3.Zero, new Vector3(0f, 0f, 10f)), Is.EqualTo(new Vector3(0f, 0f, 75f)));
            Assert.That(powers.Push(Vector3.Zero, new Vector3(-30f, 0f, 0f)), Is.EqualTo(new Vector3(-25f, 0f, 0f)));
            Assert.That(powers.Push(Vector3.Zero, new Vector3(0f, 41f, 0f)), Is.EqualTo(Vector3.Zero));
            Assert.That(powers.Push(Vector3.One, Vector3.One), Is.EqualTo(Vector3.Zero));
        }

        [Test]
        public void ForceFieldNeedsItsCooldown()
        {
            Assert.That(powers.TryForceField(1), Is.True);
            Assert.That(powers.TryForceField(1), Is.False);
            Assert.That(powers.TryForceField(0), Is.True, "Everyone has their own.");
            End(49);
            Assert.That(powers.TryForceField(1), Is.False);
            End();
            Assert.That(powers.TryForceField(1), Is.True);
        }

        [Test]
        public void HookTakesTheOpponentNearestToTheNose()
        {
            Assert.That(Throw(Vector3.UnitZ), Is.True);
            Assert.That(powers.Held(0), Is.EqualTo(2), "Not the teammate, who is nearer.");
            Assert.That(Throw(Vector3.UnitZ), Is.False);
        }

        [Test]
        public void HookNeedsAWay()
        {
            powers.TryGrapple(0, Vector3.UnitZ, places, other => other != 2);
            Assert.That(powers.Held(0), Is.EqualTo(1));
        }

        [TestCase(0f, 0f, -1f, 80f)]
        [TestCase(0f, 0f, 1f, 101f)]
        [TestCase(0f, 0f, 1f, 9f)]
        public void HookThatMissesIsReadyAgainSooner(float x, float y, float z, float distance)
        {
            places[1] = places[2] = new Vector3(0f, 0f, distance);
            Assert.That(Throw(new Vector3(x, y, z)), Is.True);
            Assert.That((powers.Held(0), powers.GrappleTicksLeft(0)), Is.EqualTo(((int?)null, 10)));
        }

        [Test]
        public void HookPullsUpToItsSpeedAndNotFaster()
        {
            Throw(Vector3.UnitZ);
            Assert.That(powers.Pull(0, places, Vector3.Zero, true), Is.EqualTo(new Vector3(0f, 0f, -20f)));
            Assert.That(powers.Pull(0, places, new Vector3(0f, 0f, -45f), true), Is.EqualTo(new Vector3(0f, 0f, -5f)));
            Assert.That(powers.Pull(0, places, new Vector3(0f, 0f, -90f), true), Is.EqualTo(Vector3.Zero));
            Assert.That(powers.Pull(1, places, Vector3.Zero, true), Is.EqualTo(Vector3.Zero), "It holds nobody.");
        }

        [Test]
        public void HookLetsGoInTheEnd()
        {
            Throw(Vector3.UnitZ);
            End(9);
            Assert.That(powers.Held(0), Is.EqualTo(2));
            End();
            Assert.That(powers.Held(0), Is.Null);
        }

        [Test]
        public void HookLetsGoOfWhoIsNearOrBehindAWall([Values] bool near)
        {
            Throw(Vector3.UnitZ);
            if (near)
                places[2] = new Vector3(0f, 0f, 9f);
            Assert.That(powers.Pull(0, places, Vector3.Zero, near), Is.EqualTo(Vector3.Zero));
            Assert.That(powers.Held(0), Is.Null);
        }

        [Test]
        public void EnginesOfAThrownOrHeldShipAnswerWeakly()
        {
            powers.Loosen(2);
            Assert.That((powers.EngineShare(2), powers.EngineShare(1)), Is.EqualTo((0.2f, 1f)));
            Throw(Vector3.UnitZ);
            Assert.That((powers.EngineShare(2), powers.EngineShare(0)), Is.EqualTo((0.1f, 1f)));
            End(10);
            Assert.That(powers.EngineShare(2), Is.EqualTo(1f));
        }

        [Test]
        public void WhoBeginsAgainIsFreeAndReady()
        {
            Throw(Vector3.UnitZ);
            powers.TryForceField(2);
            powers.Restart(2);
            Assert.That((powers.Held(0), powers.ForceFieldTicksLeft(2)), Is.EqualTo(((int?)null, 0)));
            Assert.That(powers.GrappleTicksLeft(0), Is.EqualTo(30));
        }

        [Test]
        public void ValuesThatBreakThePowersAreRefused()
        {
            Assert.That((tuning.ForceField.FindProblem(), tuning.Grapple.FindProblem()), Is.EqualTo(((string)null, (string)null)));
            tuning.ForceField.Range = 0f;
            tuning.Grapple.LetGoDistance = 200f;
            Assert.That(tuning.ForceField.FindProblem(), Is.Not.Null);
            Assert.That(tuning.Grapple.FindProblem(), Is.Not.Null);
        }

        private bool Throw(Vector3 forward) => powers.TryGrapple(0, forward, places, _ => true);

        private void End(int ticks = 1)
        {
            for (; ticks > 0; ticks--)
                powers.EndTick();
        }
    }
}
