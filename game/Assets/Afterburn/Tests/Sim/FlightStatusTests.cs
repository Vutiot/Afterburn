using Afterburn.Client;
using NUnit.Framework;

namespace Afterburn.Sim.Tests
{
    public sealed class FlightStatusTests
    {
        [TestCase(true, 0f, "Engines ON     Dash READY")]
        [TestCase(false, 2f, "Engines OFF     Dash in 2.0 s")]
        [TestCase(true, 1.23f, "Engines ON     Dash in 1.3 s")]
        [TestCase(true, 0.01f, "Engines ON     Dash in 0.1 s")]
        public void TextTellsWhatTheShipCanDo(bool enginesOn, float dashSecondsLeft, string expected)
        {
            Assert.That(FlightStatus.Describe(enginesOn, dashSecondsLeft), Is.EqualTo(expected));
        }
    }
}
