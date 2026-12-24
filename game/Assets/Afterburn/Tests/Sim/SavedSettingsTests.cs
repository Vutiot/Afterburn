using System.Globalization;
using System.Threading;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Afterburn.Sim.Tests
{
    public sealed class SavedSettingsTests
    {
        private static readonly FlightSettings Some = FlightSettings.None
            .With(FlightModel.Hover, FlightSetting.CruiseSpeed, 95f)
            .With(FlightModel.GripDrift, FlightSetting.DriftSensitivity, 150f)
            .With(FlightModel.GripDrift, FlightSetting.DashKept, 0f);

        private const string SomeSaved = "1;Hover.CruiseSpeed=95;GripDrift.DriftSensitivity=150;GripDrift.DashKept=0";

        [SetUp]
        public void Clear()
        {
            Assert.That(SavedSettings.Key, Is.EqualTo(SeparateSavedSettings.Key), "These would be the player's own.");
            PlayerPrefs.DeleteKey(SavedSettings.Key);
        }

        [TearDown]
        public void ClearAgain() => PlayerPrefs.DeleteKey(SavedSettings.Key);

        [Test]
        public void WhatIsSavedComesBack()
        {
            Assert.That(SavedSettings.Load(), Is.EqualTo(FlightSettings.None));
            SavedSettings.Save(Some);
            Assert.That(PlayerPrefs.GetString(SavedSettings.Key), Is.EqualTo(SomeSaved));
            Assert.That(SavedSettings.Load(), Is.EqualTo(Some));
            SavedSettings.Save(FlightSettings.None);
            Assert.That(PlayerPrefs.HasKey(SavedSettings.Key), Is.False);
            Assert.That(SavedSettings.Load(), Is.EqualTo(FlightSettings.None));
        }

        // A French PC writes numbers with a comma.
        [Test]
        public void SavedNumbersDoNotDependOnTheLanguageOfThePc()
        {
            var before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("fr-FR");
                Assert.That(SavedSettings.Write(Some), Is.EqualTo(SomeSaved));
                Assert.That(SavedSettings.Read("1;Hover.CruiseSpeed=95.0"), Is.EqualTo(SavedSettings.Read("1;Hover.CruiseSpeed=95")));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }

        [TestCase("")]
        [TestCase("1")]
        [TestCase("what?")]
        [TestCase("0;Hover.CruiseSpeed=95")]
        [TestCase("2;Hover.CruiseSpeed=95")]
        [TestCase("Hover.CruiseSpeed=95")]
        [TestCase("1;Hover.CruiseSpeed")]
        [TestCase("1;Hover.CruiseSpeed=")]
        [TestCase("1;Hover.CruiseSpeed=NaN")]
        [TestCase("1;Hover.CruiseSpeed=Infinity")]
        [TestCase("1;Hover.CruiseSpeed=-1e40")]
        [TestCase("1;Hover.CruiseSpeed=9,5")]
        [TestCase("1;Hover.CruiseSpeed=5000")]
        [TestCase("1;Hover.DriftSensitivity=150")]
        [TestCase("1;SixAxis.CruiseSpeed=95")]
        [TestCase("1;Hover.Colour=95;;=;Balloon.CruiseSpeed=95")]
        public void WhatCannotBeUsedIsTheOriginalAgain(string saved)
        {
            PlayerPrefs.SetString(SavedSettings.Key, saved);
            Assert.That(SavedSettings.Load(), Is.EqualTo(FlightSettings.None));
        }

        [Test]
        public void SettingsOfTheFirstRocketAreLeftBehindAndTheOthersStay()
        {
            Assert.That(SavedSettings.Read(SomeSaved + ";Rocket.TurnSensitivity=200;Rocket.CruiseSpeed=95"), Is.EqualTo(Some));
            var withRocket = Some.With(FlightModel.Rocket, FlightSetting.TurnSensitivity, 120f);
            Assert.That(SavedSettings.Read(SavedSettings.Write(withRocket)), Is.EqualTo(withRocket));
        }

        [Test]
        public void OneDamagedValueLeavesTheOthers() => Assert.That(
            SavedSettings.Read(SomeSaved.Replace("=95", "=abc")),
            Is.EqualTo(Some.With(FlightModel.Hover, FlightSetting.CruiseSpeed, null)));

        [Test]
        public void PlaceUsedForSomethingElseIsHarmless()
        {
            PlayerPrefs.SetInt(SavedSettings.Key, 5);
            Assert.That(SavedSettings.Load(), Is.EqualTo(FlightSettings.None));
        }
    }
}
