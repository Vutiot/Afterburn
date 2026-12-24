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
        public void CooldownIsCountedInTicks([Values(30, 60, 240)] int ticksPerSecond)
        {
            tuning.TicksPerSecond = ticksPerSecond;
            match.TryDash(0);
            Assert.That(match.DashTicksLeft(0), Is.EqualTo(2 * ticksPerSecond));
        }
    }
}
