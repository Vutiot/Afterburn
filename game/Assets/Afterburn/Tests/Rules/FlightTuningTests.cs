using System;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class FlightTuningTests
    {
        [Test]
        public void SensibleValuesHaveNoProblem()
        {
            Assert.That(Sensible().FindProblem(), Is.Null);
        }

        private static readonly Action<FlightTuning>[] Mistakes =
        {
            tuning => tuning.MaxSpeed = 0f,
            tuning => tuning.Braking = -1f,
            tuning => tuning.YawSpeed = float.NaN,
            tuning => tuning.MaxPitch = 90f,
            tuning => tuning.TurnResponse = tuning.LevelingResponse,
            tuning => tuning.SpinResistance = 0f,
            tuning => tuning.Gravity = 0f,
            tuning => tuning.FallRecovery = -1f,
            tuning => tuning.FallRecovery = float.NaN,
            tuning => tuning.DashFade = 0f,
            tuning => tuning.MaxSpeed = float.PositiveInfinity,
            tuning => tuning.Gravity = float.PositiveInfinity,
            tuning => tuning.YawSpeed = float.PositiveInfinity,
            tuning => tuning.TurnResponse = float.PositiveInfinity,
            tuning => tuning.SpinResistance = float.PositiveInfinity,
            // Too weak to stop the nose at the pitch limit, so the Ship would flip over.
            tuning => tuning.TurnAcceleration = 800f,
            tuning => tuning.DashKept = 1.1f,
            tuning => tuning.DashKept = float.NaN,
        };

        [Test]
        public void ValuesThatBreakFlightAreExplained([Range(0, 17)] int mistake)
        {
            var tuning = Sensible();
            Mistakes[mistake](tuning);
            Assert.That(tuning.FindProblem(), Is.Not.Null.And.Not.Empty);
        }

        private static FlightTuning Sensible() => new FlightTuning
        {
            MaxSpeed = 10f, Acceleration = 10f, Braking = 10f, MoveResponse = 5f,
            YawSpeed = 90f, PitchSpeed = 90f, MaxPitch = 80f,
            TurnAcceleration = 900f, TurnResponse = 10f, LevelingResponse = 5f,
            SpinResistance = 1f,
            Gravity = 10f, FallRecovery = 20f, DashFade = 5f,
        };
    }
}
