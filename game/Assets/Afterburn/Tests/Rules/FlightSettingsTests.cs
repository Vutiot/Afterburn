using System.Linq;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class FlightSettingsTests
    {
        private const FlightModel Model = FlightModel.GripDrift;

        [Test]
        public void EachValueBelongsToOneFlightModelAndOneSlider()
        {
            var settings = FlightSettings.None.With(Model, FlightSetting.DashSpeed, 150f);
            foreach (var model in FlightModels.Offered)
            {
                foreach (var setting in FlightSliders.All)
                {
                    var touched = model == Model && setting == FlightSetting.DashSpeed;
                    Assert.That(settings.Of(model, setting), Is.EqualTo(touched ? 150f : (float?)null));
                }
            }
            Assert.That(FlightSettings.None.Of(Model, FlightSetting.DashSpeed), Is.Null, "It never changes.");
        }

        [Test]
        public void ValuesFitTheirSlider([Values] FlightSetting setting)
        {
            var slider = FlightSliders.Of(Model, setting);
            Assert.That(slider.Least, Is.LessThan(slider.Most));
            Assert.That(Of(-1e9f), Is.EqualTo(slider.Least));
            Assert.That(Of(float.PositiveInfinity), Is.EqualTo(slider.Most));
            Assert.That(Of(float.NaN), Is.Null);
            foreach (var share in new[] { 0f, 0.21f, 0.5f, 0.87f, 1f })
            {
                var value = Of(slider.Least + (slider.Most - slider.Least) * share).Value;
                Assert.That(slider.Allows(value), Is.True);
                Assert.That(value % 5f, Is.EqualTo(0f), "It is a round number.");
                Assert.That(Of(value), Is.EqualTo(value));
            }

            float? Of(float value) => FlightSettings.None.With(Model, setting, value).Of(Model, setting);
        }

        [Test]
        public void SliderThatMovesNothingHoldsNothing()
        {
            foreach (var model in new[] { FlightModel.Hover, FlightModel.Rocket })
                AssertHoldsNothing(model, FlightSetting.DriftSensitivity);
            foreach (var setting in FlightSliders.All)
                AssertHoldsNothing(FlightModel.SixAxis, setting);

            static void AssertHoldsNothing(FlightModel model, FlightSetting setting)
            {
                Assert.That(FlightSliders.Of(model, setting), Is.Null);
                Assert.That(FlightSettings.None.With(model, setting, 100f), Is.EqualTo(FlightSettings.None));
            }
        }

        [Test]
        public void EverythingElseIsForEveryModel()
        {
            foreach (var model in FlightModels.Offered)
            {
                foreach (var setting in FlightSliders.All.Where(setting => setting != FlightSetting.DriftSensitivity))
                    Assert.That(FlightSliders.Of(model, setting), Is.Not.Null, $"{model} {setting}");
            }
        }

        [Test]
        public void OriginalsComeBackForOneModelOnly()
        {
            var one = FlightSettings.None.With(FlightModel.Hover, FlightSetting.Gravity, 20f);
            var both = one.With(Model, FlightSetting.Gravity, 30f).With(Model, FlightSetting.DashKept, 50f);
            Assert.That(both, Is.Not.EqualTo(one));
            Assert.That(both.Without(Model), Is.EqualTo(one));
            Assert.That(both.Without(Model).GetHashCode(), Is.EqualTo(one.GetHashCode()));
            Assert.That(one.With(FlightModel.Hover, FlightSetting.Gravity, null), Is.EqualTo(FlightSettings.None));
        }

        [Test]
        public void InputAsksForThemOnce()
        {
            var settings = FlightSettings.None.With(Model, FlightSetting.CruiseSpeed, 100f);
            var match = new MatchState(1, new GameTuningData(), Model);
            Assert.That(match.Settings, Is.EqualTo(FlightSettings.None));
            var input = new ShipInput(default, settings: settings);
            Assert.That(input, Is.Not.EqualTo(ShipInput.None));
            match.Switch(input);
            Assert.That(match.Settings, Is.EqualTo(settings));
            Assert.That(input.WithoutPresses().Settings, Is.Null);
            match.Switch(ShipInput.None);
            Assert.That(match.Settings, Is.EqualTo(settings), "They stay.");
        }
    }
}
