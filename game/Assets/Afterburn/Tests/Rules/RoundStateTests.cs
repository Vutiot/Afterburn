using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class RoundStateTests
    {
        private const int Orange = 0;
        private const int Blue = 1;

        private static readonly CargoRoute[] Routes =
        {
            new CargoRoute(new Vector3(0f, 0f, 100f), new Vector3(0f, 0f, -100f)),
            new CargoRoute(new Vector3(50f, 0f, 0f), new Vector3(-50f, 0f, 0f)),
        };

        private static readonly Vector3 Away = new Vector3(0f, 500f, 0f);

        private GameTuningData tuning;
        private RoundState rounds;
        private Vector3[] places;
        private bool[] drops;

        [SetUp]
        public void Begin() => Begin(Orange, Blue);

        private void Begin(params int[] teams)
        {
            tuning = new GameTuningData
            {
                TicksPerSecond = 10,
                Hull = new HullTuning { HarmlessSpeed = 40f, DeadlySpeed = 140f, SafeFloorSpeed = 20f, ReturnSeconds = 3f },
                Round = new RoundTuning
                {
                    PickUpDistance = 5f, DeliveryDistance = 10f, DropSeconds = 1f, RoundsToWin = 3, PauseSeconds = 2f,
                },
            };
            rounds = new RoundState(new MatchPlan(teams, Routes), tuning);
            places = teams.Select(_ => Away).ToArray();
            drops = new bool[teams.Length];
        }

        [Test]
        public void CargoStartsHiddenAndFree()
        {
            Tick(20);
            Assert.That((rounds.Phase, rounds.Found, rounds.Carrier), Is.EqualTo((RoundPhase.Hunt, false, (int?)null)));
            Assert.That((rounds.Cargo, rounds.PointB), Is.EqualTo((Routes[0].PointA, Routes[0].PointB)));
            Assert.That(rounds.Score, Is.EqualTo(new[] { 0, 0 }));
        }

        [Test]
        public void FirstToTouchTheCargoCarriesIt()
        {
            places[Blue] = Routes[0].PointA + new Vector3(5.1f, 0f, 0f);
            Tick();
            Assert.That((rounds.Found, rounds.Carrier), Is.EqualTo((false, (int?)null)), "Just too far.");
            places[Blue] = Routes[0].PointA + new Vector3(4.9f, 0f, 0f);
            Tick();
            Assert.That((rounds.Found, rounds.Carrier), Is.EqualTo((true, (int?)Blue)));
            // Nobody can take it from a Ship that still flies.
            places[Orange] = places[Blue] = new Vector3(1f, 2f, 3f);
            Tick();
            Assert.That((rounds.Cargo, rounds.Carrier), Is.EqualTo((places[Blue], (int?)Blue)));
        }

        [Test]
        public void NearestGetsItAndNobodyOnAnExactTie()
        {
            places[Orange] = Routes[0].PointA + new Vector3(3f, 0f, 0f);
            places[Blue] = Routes[0].PointA - new Vector3(3f, 0f, 0f);
            Tick();
            Assert.That(rounds.Carrier, Is.Null);
            places[Blue] = Routes[0].PointA - new Vector3(2f, 0f, 0f);
            Tick();
            Assert.That(rounds.Carrier, Is.EqualTo(Blue));
        }

        [Test]
        public void DestroyedCarrierLeavesTheCargoWhereItWas()
        {
            Find(Orange);
            places[Orange] = new Vector3(7f, 8f, 9f);
            Destroy(Orange);
            Assert.That((rounds.Carrier, rounds.Cargo), Is.EqualTo(((int?)null, places[Orange])));
            Tick(5);
            Assert.That((rounds.Carrier, rounds.Found), Is.EqualTo(((int?)null, true)), "Not even the wreck takes it.");
            places[Blue] = places[Orange];
            Tick();
            Assert.That(rounds.Carrier, Is.EqualTo(Blue));
        }

        [Test]
        public void WhoeverDropsItWaitsToTakeItAgain()
        {
            Find(Orange);
            Drop(Orange);
            for (var i = 0; i < 9; i++)
            {
                Tick();
                Assert.That(rounds.Carrier, Is.Null, $"Tick {i}");
            }
            Tick(2);
            Assert.That(rounds.Carrier, Is.EqualTo(Orange));
        }

        [Test]
        public void SomebodyElseTakesADroppedCargoAtOnce()
        {
            Find(Orange);
            places[Blue] = places[Orange];
            Drop(Orange);
            Tick();
            Assert.That(rounds.Carrier, Is.EqualTo(Blue));
        }

        [Test]
        public void OnlyTheCarrierCanDropTheCargo()
        {
            Find(Orange);
            Drop(Blue);
            Assert.That(rounds.Carrier, Is.EqualTo(Orange));
        }

        [Test]
        public void DeliveryWinsTheRoundAndTheNextOneBeginsAgain()
        {
            places[Orange] = Routes[0].PointB;
            Tick();
            Assert.That(rounds.Phase, Is.EqualTo(RoundPhase.Hunt), "Without the Cargo it is just a place.");
            Find(Blue);
            rounds.Strike(Blue, 0.5f);
            places[Blue] = Routes[0].PointB + new Vector3(0f, 9f, 0f);
            Tick();
            Assert.That((rounds.Phase, rounds.LastWinner, rounds.Carrier),
                Is.EqualTo((RoundPhase.Delivered, (int?)Blue, (int?)null)));
            Assert.That(rounds.Score, Is.EqualTo(new[] { 0, 1 }));

            Tick(19);
            Assert.That((rounds.Phase, rounds.PauseTicksLeft), Is.EqualTo((RoundPhase.Delivered, 1)));
            Tick();
            Assert.That((rounds.Phase, rounds.Found, rounds.Cargo, rounds.PointB),
                Is.EqualTo((RoundPhase.Hunt, false, Routes[1].PointA, Routes[1].PointB)));
            Assert.That(rounds.Score, Is.EqualTo(new[] { 0, 1 }));
            foreach (var player in new[] { Orange, Blue })
                Assert.That((rounds.Hull(player), rounds.Returns(player)), Is.EqualTo((1f, 1)));
        }

        [Test]
        public void ThreeRoundsWinTheMatchAndNothingComesAfterIt()
        {
            Win(Blue);
            Tick(20);
            Win(Orange);
            Tick(20);
            Win(Blue);
            Tick(20);
            Win(Blue);
            Assert.That((rounds.Phase, rounds.LastWinner), Is.EqualTo((RoundPhase.MatchOver, (int?)Blue)));
            Tick(100);
            Assert.That(rounds.Phase, Is.EqualTo(RoundPhase.MatchOver));
            Assert.That(rounds.Score, Is.EqualTo(new[] { 1, 3 }));
        }

        [Test]
        public void ScoreBelongsToTheTeam()
        {
            Begin(Orange, Blue, Orange, Blue);
            Win(2);
            Tick(20);
            Win(0);
            Assert.That(rounds.Score, Is.EqualTo(new[] { 2, 0 }));
        }

        [Test]
        public void OneImpactCountsOnce()
        {
            for (var i = 0; i < 5; i++)
            {
                rounds.Strike(Orange, 0.3f);
                Tick();
            }
            Assert.That(rounds.Hull(Orange), Is.EqualTo(0.7f).Within(0.001f));
            rounds.Strike(Orange, 0f);
            Tick();
            rounds.Strike(Orange, 0.3f);
            Assert.That(rounds.Hull(Orange), Is.EqualTo(0.4f).Within(0.001f));
            Assert.That(rounds.Hull(Blue), Is.EqualTo(1f));
        }

        [Test]
        public void HarderHitRightAfterALightOneCountsInFull()
        {
            rounds.Strike(Orange, 0.1f);
            Tick();
            rounds.Strike(Orange, 0.6f);
            Tick();
            rounds.Strike(Orange, 0.2f);
            Tick();
            Assert.That(rounds.Hull(Orange), Is.EqualTo(0.4f).Within(0.001f));

            rounds.Strike(Blue, 0.05f);
            Tick();
            rounds.Strike(Blue, 1f);
            Assert.That(rounds.IsDestroyed(Blue), Is.True);
        }

        [Test]
        public void DestroyedPlayerReturnsAfterThreeSeconds()
        {
            Destroy(Orange);
            Tick(28);
            Assert.That((rounds.IsDestroyed(Orange), rounds.ReturnTicksLeft(Orange), rounds.Returns(Orange)),
                Is.EqualTo((true, 1, 0)));
            Tick();
            Assert.That((rounds.IsDestroyed(Orange), rounds.Hull(Orange), rounds.Returns(Orange)),
                Is.EqualTo((false, 1f, 1)));
        }

        [Test]
        public void DamageGrowsWithTheSpeedOfTheImpact()
        {
            Assert.That(ImpactResolver.Damage(-50f, false, tuning.Hull), Is.Zero);
            Assert.That(ImpactResolver.Damage(40f, false, tuning.Hull), Is.Zero);
            Assert.That(ImpactResolver.Damage(90f, false, tuning.Hull), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(ImpactResolver.Damage(140f, false, tuning.Hull), Is.EqualTo(1f));
            Assert.That(ImpactResolver.Damage(500f, false, tuning.Hull), Is.EqualTo(1f));
            Assert.That(ImpactResolver.Damage(20f, true, tuning.Hull), Is.Zero);
            Assert.That(ImpactResolver.Damage(21f, true, tuning.Hull), Is.EqualTo(1f));
        }

        [Test]
        public void ValuesThatBreakTheGameAreRefused()
        {
            Assert.That((tuning.Hull.FindProblem(), tuning.Round.FindProblem()), Is.EqualTo(((string)null, (string)null)));
            tuning.Hull.DeadlySpeed = tuning.Hull.HarmlessSpeed;
            tuning.Round.RoundsToWin = 0;
            Assert.That(tuning.Hull.FindProblem(), Is.Not.Null);
            Assert.That(tuning.Round.FindProblem(), Is.Not.Null);
        }

        private void Tick(int ticks = 1)
        {
            for (; ticks > 0; ticks--)
                rounds.EndTick(places, drops);
        }

        private void Find(int player)
        {
            places[player] = rounds.Cargo;
            Tick();
            Assert.That(rounds.Carrier, Is.EqualTo(player));
        }

        private void Win(int player)
        {
            Find(player);
            places[player] = rounds.PointB;
            Tick();
            places[player] = Away;
        }

        private void Drop(int player)
        {
            drops[player] = true;
            Tick();
            drops[player] = false;
        }

        private void Destroy(int player)
        {
            rounds.Strike(player, 1f);
            Tick();
            Assert.That(rounds.IsDestroyed(player), Is.True);
        }
    }
}
