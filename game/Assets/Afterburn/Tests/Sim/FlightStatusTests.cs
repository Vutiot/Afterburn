using Afterburn.Client;
using NUnit.Framework;

namespace Afterburn.Sim.Tests
{
    public sealed class FlightStatusTests
    {
        [Test]
        public void TextTellsWhetherTheEnginesAreOn()
        {
            Assert.That(FlightStatus.Describe(enginesOn: true), Does.Contain("Engines ON"));
            Assert.That(FlightStatus.Describe(enginesOn: false), Does.Contain("Engines OFF"));
        }
    }
}
