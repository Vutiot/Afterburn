using System;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class ExperimentalTuningTests
    {
        private static readonly Action<SixAxisTuning>[] SixAxisMistakes =
        {
            tuning => tuning.MaxSpeed = 0f,
            tuning => tuning.ForwardThrust = float.PositiveInfinity,
            tuning => tuning.GlideSeconds = 0f,
            tuning => tuning.TurnSeconds = 0f,
            tuning => tuning.YawSpeed = float.NaN,
            tuning => tuning.MaxPitch = 90f,
            // The nose would swing past the pitch limit.
            tuning => tuning.LevelingResponse = 6f,
        };

        private static readonly Action<RocketTuning>[] RocketMistakes =
        {
            tuning => tuning.MaxSpeed = float.PositiveInfinity,
            tuning => tuning.Braking = 0f,
            tuning => tuning.CoastSeconds = 0f,
            tuning => tuning.MostCoasting = 0f,
            tuning => tuning.GripSeconds = float.NaN,
            tuning => tuning.TurnGrip = 0.9f,
            tuning => tuning.TurnGrip = float.PositiveInfinity,
            tuning => tuning.PitchSpeed = 0f,
            tuning => tuning.RollSpeed = float.NaN,
            tuning => tuning.TurnSeconds = 0f,
            tuning => tuning.StickSoftness = 1.1f,
            tuning => tuning.LevelingSpeed = -1f,
            // The wings would swing past the horizon.
            tuning => tuning.LevelingSpeed = 400f,
            tuning => tuning.LevelingAfter = float.NaN,
            tuning => tuning.LevelingUpTo = 181f,
            tuning => tuning.FlipSeconds = 0.24f,
            tuning => tuning.FlipCooldown = tuning.FlipSeconds / 2f,
            tuning => tuning.FlipChoiceSeconds = -0.1f,
            tuning => tuning.FlipChoiceFade = 0f,
            tuning => tuning.DashKept = -0.1f,
        };

        private static readonly Action<GripDriftTuning>[] GripDriftMistakes =
        {
            tuning => tuning.Thrust = 0f,
            tuning => tuning.DriftThrust = 2f,
            tuning => tuning.GripSeconds = 0f,
            tuning => tuning.GripReturnSeconds = 0f,
            tuning => tuning.CoastSeconds = float.NaN,
            tuning => tuning.BrakeTrigger = tuning.DriftTrigger,
            tuning => tuning.BrakeTrigger = 1f,
            tuning => tuning.BestTurnSpeed = tuning.MaxSpeed,
            tuning => tuning.TurnAtRest = 0f,
            tuning => tuning.FallRecovery = 0f,
            tuning => tuning.LevelingResponse = 8f,
            tuning => tuning.BankAngle = float.NaN,
            tuning => tuning.DashKept = 1.1f,
            tuning => tuning.TurnFalloff = -1f,
            tuning => tuning.TurnFalloff = 2.1f,
            tuning => tuning.TurnGrip = 0.9f,
            tuning => tuning.TurnGrip = float.PositiveInfinity,
        };

        [Test]
        public void SixAxisMistakesAreExplained([Range(0, 6)] int mistake) => AssertExplained(SixAxis(), SixAxisMistakes[mistake]);

        [Test]
        public void RocketMistakesAreExplained([Range(0, 19)] int mistake) => AssertExplained(Rocket(), RocketMistakes[mistake]);

        [Test]
        public void GripDriftMistakesAreExplained([Range(0, 16)] int mistake) =>
            AssertExplained(GripDrift(), GripDriftMistakes[mistake]);

        [Test]
        public void ResponseIsLimitedToOneFullCorrectionPerTick()
        {
            Assert.That(SixAxis().FindProblem(120f), Is.Null);
            Assert.That(SixAxis().FindProblem(5f), Is.Not.Null);
            Assert.That(GripDrift().FindProblem(120f), Is.Null);
            Assert.That(GripDrift().FindProblem(5f), Is.Not.Null);
            Assert.That(Rocket().FindProblem(120f), Is.Null);
            Assert.That(Rocket().FindProblem(4f), Is.Not.Null);
        }

        private static void AssertExplained<T>(T tuning, Action<T> mistake) where T : FlightModelTuning
        {
            Assert.That(tuning.FindProblem(), Is.Null);
            mistake(tuning);
            Assert.That(tuning.FindProblem(), Is.Not.Null.And.Not.Empty);
        }

        private static SixAxisTuning SixAxis() => new SixAxisTuning
        {
            MaxSpeed = 10f, ForwardThrust = 20f, SideThrust = 10f, GlideSeconds = 0.5f,
            YawSpeed = 90f, PitchSpeed = 90f, MaxPitch = 80f, TurnSeconds = 0.1f, LevelingResponse = 4f,
        };

        private static RocketTuning Rocket() => new RocketTuning
        {
            MaxSpeed = 10f, ForwardThrust = 20f, Braking = 20f, CoastSeconds = 1f,
            MostCoasting = 10f, GripSeconds = 0.5f, TurnGrip = 1f,
            PitchSpeed = 90f, YawSpeed = 90f, RollSpeed = 180f, TurnSeconds = 0.1f, StickSoftness = 0.5f,
            LevelingSpeed = 60f, LevelingAfter = 1f, LevelingUpTo = 135f, FlipSeconds = 0.5f, FlipCooldown = 1f,
            FlipChoiceFade = 0.1f,
        };

        private static GripDriftTuning GripDrift() => new GripDriftTuning
        {
            MaxSpeed = 10f, Thrust = 20f, DriftThrust = 0.5f, OverspeedFade = 10f,
            GripSeconds = 0.2f, DriftGripSeconds = 2f, TurnGrip = 1f, GripReturnSeconds = 0.2f, FallRecovery = 50f, CoastSeconds = 2f,
            DriftTrigger = 0.2f, BrakeTrigger = 0.5f, LightBrakeSeconds = 1f, FullBrakeSeconds = 0.5f,
            YawSpeed = 90f, PitchSpeed = 90f, BestTurnSpeed = 5f, TurnAtRest = 0.5f, TurnAtMaxSpeed = 0.5f, DriftTurn = 1.5f,
            MaxPitch = 80f, TurnSeconds = 0.1f, LevelingResponse = 4f, BankAngle = 60f,
        };
    }
}
