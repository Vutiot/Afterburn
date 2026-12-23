using System.Numerics;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class SpeedLimitTests
    {
        private const float Tolerance = 0.001f;

        [Test]
        public void NothingChangesBelowTheLimit() => Assert.That(
            SpeedLimit.Correction(new Vector3(0f, 0f, 150f), new Vector3(20f, 0f, 30f), 200f, 1f),
            Is.EqualTo(Vector3.Zero));

        [Test]
        public void ForcesTakeTheShipToTheLimitInTheirDirection()
        {
            var velocity = new Vector3(0f, 0f, 190f);
            var change = new Vector3(120f, 0f, 0f);
            var after = velocity + change + SpeedLimit.Correction(velocity, change, 200f, 1f);
            Assert.That(after.Length(), Is.EqualTo(200f).Within(Tolerance));
            Assert.That(Vector3.Distance(Vector3.Normalize(after), Vector3.Normalize(velocity + change)), Is.LessThan(Tolerance));
        }

        [Test]
        public void ShipAlreadyAboveTheLimitSlowsDownALittleAtATime()
        {
            var velocity = new Vector3(0f, -300f, 0f);
            var after = velocity + SpeedLimit.Correction(velocity, Vector3.Zero, 200f, 1.5f);
            Assert.That(after.Y, Is.EqualTo(-298.5f).Within(Tolerance));
        }
    }
}
