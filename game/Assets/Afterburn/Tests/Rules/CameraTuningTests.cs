using System;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class CameraTuningTests
    {
        private static readonly Action<CameraTuning>[] Mistakes =
        {
            tuning => tuning.LoopTurnSpeed = 0f,
            tuning => tuning.LoopTurnSpeed = float.NaN,
            tuning => tuning.LookAtTravelSpeed = 0f,
            tuning => tuning.LookAtTravelSpeed = float.PositiveInfinity,
            tuning => tuning.LookAtTravel = 1.5f,
            tuning => tuning.LevelingResponse = 0f,
        };

        [Test]
        public void ValuesThatBreakTheViewAreExplained([Range(0, 5)] int mistake)
        {
            var tuning = new CameraTuning
            {
                LevelingResponse = 1f, LoopTurnSpeed = 90f, LookAtTravel = 1f, LookAtTravelSpeed = 10f,
            };
            Assert.That(tuning.FindProblem(), Is.Null);
            Mistakes[mistake](tuning);
            Assert.That(tuning.FindProblem(), Is.Not.Null.And.Not.Empty);
        }
    }
}
