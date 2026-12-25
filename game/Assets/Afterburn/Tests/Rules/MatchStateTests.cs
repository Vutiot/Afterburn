using System;
using System.Numerics;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class MatchStateTests
    {
        private const int CooldownTicks = 240;
        private GameTuningData tuning;
        private MatchState match;

        [SetUp]
        public void Create()
        {
            tuning = new GameTuningData { TicksPerSecond = 120 };
            tuning.Dash.Cooldown = 2f;
            tuning.Dash.LeastSteering = 0.25f;
            tuning.Rocket.FlipSeconds = 0.5f;
            tuning.Rocket.FlipCooldown = 1f;
            tuning.Rocket.FlipChoiceFade = 0.1f;
            match = new MatchState(2, tuning, FlightModel.Hover);
        }

        [Test]
        public void DashIsReadyAtTheStart()
        {
            Assert.That(match.DashTicksLeft(0), Is.EqualTo(0));
            Assert.That(match.TryDash(0), Is.True);
        }

        [Test]
        public void DashIsReadyAgainExactlyWhenTheCooldownIsOver()
        {
            match.TryDash(0);
            for (var tick = 1; tick < CooldownTicks; tick++)
            {
                match.EndTick();
                Assert.That(match.DashTicksLeft(0), Is.EqualTo(CooldownTicks - tick));
                Assert.That(match.TryDash(0), Is.False);
            }
            match.EndTick();
            Assert.That(match.TryDash(0), Is.True);
        }

        [Test]
        public void DashOnCooldownDoesNotChangeTheCooldown()
        {
            match.TryDash(0);
            match.EndTick();
            for (var press = 0; press < 5; press++)
                match.TryDash(0);
            Assert.That(match.DashTicksLeft(0), Is.EqualTo(CooldownTicks - 1));
        }

        [Test]
        public void SpeedOfADashIsLostForGood()
        {
            tuning.Dash.Speed = 135f;
            Assert.That(match.DashSpeedLeft(0), Is.EqualTo(0f));
            match.AddDashSpeed(0, 215f, 80f);
            foreach (var (speed, left) in new[] { (215f, 215f), (190f, 190f), (260f, 190f), (60f, 60f), (170f, 60f) })
            {
                match.UpdateSpeed(0, speed);
                Assert.That(match.DashSpeedLeft(0), Is.EqualTo(left));
            }
            Assert.That(match.DashSpeedLeft(1), Is.EqualTo(0f), "The other player did not dash.");
        }

        [Test]
        public void DashesAddUpButNotWithAFall()
        {
            tuning.Dash.Speed = 135f;
            match.AddDashSpeed(0, 300f, 80f);
            Assert.That(match.DashSpeedLeft(0), Is.EqualTo(215f), "85 of the 300 are from a fall.");
            match.AddDashSpeed(0, 350f, 80f);
            Assert.That(match.DashSpeedLeft(0), Is.EqualTo(350f));
            match.AddDashSpeed(0, 100f, 80f);
            Assert.That(match.DashSpeedLeft(0), Is.EqualTo(100f), "It was against the movement.");
        }

        [Test]
        public void FlightStartsWithTheModelItIsGiven([Values] FlightModel model) =>
            Assert.That(new MatchState(1, tuning, model).Model, Is.EqualTo(model));

        [Test]
        public void MatchBeginsWithTheChosenSpeedLimit([Values] bool chosen) =>
            Assert.That(new MatchState(1, tuning, FlightModel.Hover, speedLimitOn: chosen).SpeedLimitOn, Is.EqualTo(chosen));

        [Test]
        public void SixAxisIsNotOfferedAndTheReferenceIs()
        {
            Assert.That(FlightModels.Offered,
                Is.EqualTo(new[] { FlightModel.Hover, FlightModel.Rocket, FlightModel.GripDrift }));
            Assert.That(FlightModels.Offered, Has.Member(FlightModels.Reference));
            Assert.That(FlightModels.PlaceOf(FlightModel.SixAxis), Is.EqualTo(-1));
        }

        [Test]
        public void NextAndPreviousLeaveAModelThatIsNotOffered()
        {
            foreach (var press in new[] { new ShipInput(default, nextModel: true), new ShipInput(default, previousModel: true) })
            {
                match = new MatchState(1, tuning, FlightModel.SixAxis);
                match.Switch(ShipInput.None);
                Assert.That(match.Model, Is.EqualTo(FlightModel.SixAxis));
                match.Switch(press);
                Assert.That(FlightModels.Offered, Has.Member(match.Model));
            }
        }

        [Test]
        public void OfferedFlightModelsFollowEachOtherInBothDirections()
        {
            var next = new ShipInput(default, nextModel: true);
            foreach (var expected in new[] { FlightModel.Rocket, FlightModel.GripDrift, FlightModel.Hover })
            {
                match.Switch(next);
                Assert.That(match.Model, Is.EqualTo(expected));
                match.Switch(next.WithoutPresses());
                Assert.That(match.Model, Is.EqualTo(expected));
            }
            match.Switch(new ShipInput(default, previousModel: true));
            Assert.That(match.Model, Is.EqualTo(FlightModel.GripDrift));
            match.Switch(new ShipInput(default, nextModel: true, previousModel: true));
            Assert.That(match.Model, Is.EqualTo(FlightModel.GripDrift));
        }

        [Test]
        public void ChosenFlightModelIsActiveAtOnceWhateverWasBefore(
            [Values] FlightModel before, [Values] FlightModel chosen)
        {
            match.Switch(new ShipInput(default, chosenModel: before));
            var click = new ShipInput(default, chosenModel: chosen);
            match.Switch(click);
            Assert.That(match.Model, Is.EqualTo(chosen));
            match.Switch(new ShipInput(default, nextModel: true));
            var next = match.Model;
            match.Switch(click.WithoutPresses());
            Assert.That(match.Model, Is.EqualTo(next));
        }

        [Test]
        public void ChosenFlightModelWinsOverNextAndPrevious([Values] bool next, [Values] bool previous)
        {
            match.Switch(new ShipInput(
                default, nextModel: next, previousModel: previous, chosenModel: FlightModel.Rocket));
            Assert.That(match.Model, Is.EqualTo(FlightModel.Rocket));
        }

        [Test]
        public void SpeedLimitIsOnAtTheStartAndKeepsItsStateWhenTheModelChanges()
        {
            Assert.That(match.SpeedLimitOn, Is.True);
            match.Switch(new ShipInput(default, toggleSpeedLimit: true));
            Assert.That(match.SpeedLimitOn, Is.False);
            for (var model = 0; model < 4; model++)
            {
                match.Switch(new ShipInput(default, nextModel: true));
                Assert.That(match.SpeedLimitOn, Is.False);
            }
            match.Switch(new ShipInput(default, toggleSpeedLimit: true));
            Assert.That(match.SpeedLimitOn, Is.True);
        }

        [Test]
        public void EachPlayerHasTheirOwnCooldown()
        {
            match.TryDash(0);
            Assert.That(match.DashTicksLeft(1), Is.EqualTo(0));
            Assert.That(match.TryDash(1), Is.True);
        }

        [Test]
        public void FlipLastsItsTimeAndTheNextOneWaitsForTheCooldown()
        {
            match = new MatchState(2, tuning, FlightModel.Rocket);
            Assert.That(match.FlipRotation(0, Quaternion.Identity), Is.Null);
            Assert.That(TryFlip(0), Is.True);
            for (var tick = 0; tick < 120; tick++)
            {
                Assert.That(match.IsFlipping(0), Is.EqualTo(tick < 60), $"Tick {tick}.");
                Assert.That(match.FlipRotation(0, Quaternion.Identity).HasValue, Is.EqualTo(tick < 60));
                Assert.That(TryFlip(0), Is.False);
                Assert.That(match.IsFlipping(1), Is.False);
                match.EndTick();
            }
            Assert.That(TryFlip(0), Is.True);
        }

        [Test]
        public void OnlyRocketFlips([Values] FlightModel model)
        {
            match = new MatchState(1, tuning, model);
            Assert.That(TryFlip(0), Is.EqualTo(model == FlightModel.Rocket));
        }

        [Test]
        public void AnotherFlightModelEndsTheFlipsOfAllPlayers()
        {
            match = new MatchState(2, tuning, FlightModel.Rocket);
            Assert.That(TryFlip(0) && TryFlip(1), Is.True);
            match.Switch(new ShipInput(default, chosenModel: FlightModel.Rocket));
            Assert.That(match.IsFlipping(0) && match.IsFlipping(1), Is.True, "Nothing changed.");
            match.Switch(new ShipInput(default, nextModel: true));
            Assert.That(match.IsFlipping(0) || match.IsFlipping(1), Is.False);
            match.Switch(new ShipInput(default, previousModel: true));
            Assert.That(match.IsFlipping(0) || match.IsFlipping(1), Is.False);
        }

        [Test]
        public void ShipIsSteadyWhileThePlayerDoesNotTurnIt()
        {
            match = new MatchState(2, tuning, FlightModel.Rocket);
            Steady(new ShipInput(Vector3.UnitZ, rightTrigger: 1f, leftTrigger: 1f, stick: Vector2.UnitY), 5);
            Assert.That(match.SteadyTicks(0), Is.EqualTo(5));
            Assert.That(match.SteadyTicks(1), Is.EqualTo(0));
            foreach (var turning in new[]
            {
                new ShipInput(default, 0.1f), new ShipInput(default, 0f, -0.1f), new ShipInput(-Vector3.UnitX),
                new ShipInput(default, stick: Vector2.UnitX),
            })
            {
                Steady(turning, 1);
                Assert.That(match.SteadyTicks(0), Is.EqualTo(0));
                Steady(ShipInput.None, 3);
                Assert.That(match.SteadyTicks(0), Is.EqualTo(3));
            }
            TryFlip(0);
            Steady(ShipInput.None, 1);
            Assert.That(match.SteadyTicks(0), Is.EqualTo(0));

            void Steady(ShipInput input, int ticks)
            {
                for (; ticks > 0; ticks--)
                    match.UpdateSteering(0, input, 0f);
            }
        }

        [Test]
        public void FlipTakesBackOnlyTheRollThatChoseItsSide()
        {
            // The first tick only sees the stick leave the middle, and the Ship has not rolled yet.
            Assert.That(RolledBack((ToTheSide, 1)), Is.EqualTo(0f));
            Assert.That(RolledBack((ToTheSide, 31)), Is.EqualTo(30f).Within(0.01f));
            Assert.That(RolledBack((ToTheSide, 61)), Is.EqualTo(0f), "It was on purpose.");
            Assert.That(RolledBack((ToTheSide, 90), (ShipInput.None, 1), (ToTheSide, 11)), Is.EqualTo(10f).Within(0.01f));
            var other = new ShipInput(-Vector3.UnitX);
            Assert.That(RolledBack((ToTheSide, 90), (other, 11)), Is.EqualTo(10f).Within(0.01f));
        }

        /// <summary>Nobody presses to the tick, so none may decide between the whole roll and nothing.</summary>
        [Test]
        public void FlipTakesBackLessAndLessOfALongerRoll()
        {
            var before = 30f;
            for (var ticks = 32; ticks <= 61; ticks++)
            {
                var now = RolledBack((ToTheSide, ticks));
                Assert.That(now, Is.EqualTo(before).Within(2.1f), $"{ticks} ticks.");
                before = now;
            }
            Assert.That(before, Is.EqualTo(0f));
        }

        /// <summary>No thumb pushes a stick exactly forward, and that is no roll.</summary>
        [Test]
        public void StickNextToTheMiddleDoesNotUseUpTheChoice([Values(0.03f, 0.2f)] float aside) =>
            Assert.That(
                RolledBack((new ShipInput(default, stick: new Vector2(aside, 0.95f)), 90), (ToTheSide, 11)),
                Is.EqualTo(10f).Within(0.01f));

        private static readonly ShipInput ToTheSide = new ShipInput(default, stick: Vector2.UnitX);

        /// <summary>
        /// In ticks, for a Ship that rolls by one degree in each. The flip takes back all until 30, and nothing from
        /// 60 on.
        /// </summary>
        private float RolledBack(params (ShipInput Input, int Ticks)[] parts)
        {
            const float degree = MathF.PI / 180f;
            tuning.Rocket.FlipChoiceSeconds = tuning.Rocket.FlipChoiceFade = 0.25f;
            match = new MatchState(1, tuning, FlightModel.Rocket);
            foreach (var (input, ticks) in parts)
                for (var tick = 0; tick < ticks; tick++)
                    match.UpdateSteering(0, input, degree * tuning.TicksPerSecond);
            TryFlip(0);
            return -2f * MathF.Asin(match.FlipHome(0).Z) / degree;
        }

        private bool TryFlip(int player) => match.TryFlip(player, ShipInput.None, Quaternion.Identity);

        [Test]
        public void CooldownIsCountedInTicks([Values(30, 60, 240)] int ticksPerSecond)
        {
            tuning.TicksPerSecond = ticksPerSecond;
            match.TryDash(0);
            Assert.That(match.DashTicksLeft(0), Is.EqualTo(2 * ticksPerSecond));
        }
    }
}
