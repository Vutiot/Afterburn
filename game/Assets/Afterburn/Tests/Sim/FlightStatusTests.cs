using Afterburn.Client;
using NUnit.Framework;

namespace Afterburn.Sim.Tests
{
    public sealed class FlightStatusTests
    {
        [TestCase(true, "Moteurs ON")]
        [TestCase(false, "Moteurs OFF")]
        public void TextTellsWhetherTheEnginesRun(bool on, string expected) =>
            Assert.That(FlightStatus.DescribeEngines(on), Is.EqualTo(expected));

        [TestCase(0f, "Dash prêt")]
        [TestCase(2f, "Dash dans 2,0 s")]
        [TestCase(1.23f, "Dash dans 1,3 s")]
        [TestCase(0.01f, "Dash dans 0,1 s")]
        public void TextTellsWhenTheDashIsReady(float secondsLeft, string expected) =>
            Assert.That(FlightStatus.DescribeDash(secondsLeft), Is.EqualTo(expected));

        [TestCase(true, "Drift ON")]
        [TestCase(false, "Drift OFF")]
        public void TextTellsWhetherTheShipDrifts(bool on, string expected) =>
            Assert.That(FlightStatus.DescribeDrift(on), Is.EqualTo(expected));
    }
}
