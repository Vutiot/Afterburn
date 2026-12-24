using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    /// <summary>
    /// Keeps Grip + Drift exactly as Al liked it up to its MaxSpeed, while what happens above changes. The
    /// numbers were recorded when a Dash still faded by itself.
    /// </summary>
    public sealed class GripDriftFlightRecordTests
    {
        /// <summary>
        /// Every second: position, rotation, velocity and turning, in a flight without a Dash that pushes,
        /// turns, drifts and brakes.
        /// </summary>
        private static readonly float[][] Record =
        {
            new[] { 5.140815f, 4.146936f, 14.0627012f, -0.0117277317f, 0.9386026f, 0.3433074f, -0.03205679f,
                10.6687422f, 10.896039f, 3.97419238f, 0.09112043f, 4.44969845f, -0.15907295f },
            new[] { -23.14057f, 26.3341522f, 33.42769f, -0.0291607082f, 0.06698376f, -0.0223084968f, -0.9970784f,
                -21.8818684f, 5.1006875f, 76.77999f, 0.9543907f, 0.6757598f, -0.0203969628f },
            new[] { -32.01053f, 3.989145f, 106.376038f, -0.264593929f, -0.00795271248f, 0.00250834785f, -0.9643239f,
                -6.42799473f, -28.3765564f, 58.7442856f, -0.2459729f, 1.21857131f, -0.00243271329f },
            new[] { -23.1702538f, -9.805523f, 132.004364f, 0.06008414f, -0.9599852f, -0.267102182f, -0.05894801f,
                10.8536119f, 9.063767f, -19.74938f, 1.26865983f, 2.28492665f, 0.08406879f },
            new[] { -20.09145f, 13.0962343f, 115.001091f, 0.34288f, -0.612043f, -0.319972366f, -0.6367529f,
                16.599968f, 32.887f, -7.6432f, -0.144950688f, -3.9501164f, -0.6523872f },
            new[] { -12.1857367f, 37.1297f, 113.51754f, -0.06220029f, 0.9896896f, -0.08663151f, -0.09560715f,
                -7.394509f, 9.235818f, -14.3948345f, -1.05129337f, -3.4042623f, 0.106358156f },
            new[] { 0.192058027f, 11.5859594f, 61.8086243f, -0.0361253619f, 0.9675824f, -0.198375225f, -0.15207459f,
                -7.11317062f, -36.0210037f, -71.07665f, 0.587714732f, 1.93978548f, -0.117993653f },
            new[] { -47.3254852f, -5.131688f, 10.46067f, 0.149510443f, 0.7017152f, 0.163088292f, -0.67723316f,
                -50.3898964f, -2.070292f, -28.2936726f, -0.030498337f, -0.0837260857f, -0.82436794f },
            new[] { -105.016373f, 18.6390648f, -4.366774f, 0.150705412f, 0.5917824f, 0.105426483f, -0.7848356f,
                -71.51636f, 35.2205353f, 6.702565f, 0.144356981f, 1.89075768f, 0.7441387f },
            new[] { -133.940079f, 24.5024757f, 45.4530754f, -0.196643442f, -0.6414962f, 0.137161776f, -0.7286979f,
                20.8656883f, -15.0135279f, 50.606945f, 0.0980978f, 4.486312f, -0.5504205f },
        };

        [Test]
        public void FlightWithoutADashIsAsAlLikedIt()
        {
            using var world = new FlightWorld(model: FlightModel.GripDrift, tuning: FlightWorld.TuningWith(tuning =>
            {
                tuning.TicksPerSecond = 120;
                tuning.GripDrift = Recorded();
            }));
            for (var second = 0; second < Record.Length; second++)
            {
                for (var tick = 0; tick < 120; tick++)
                {
                    world.Step(Input(second * 120 + tick));
                    Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(80.01f));
                }
                var (p, q) = (world.Ship.Position, world.Ship.Rotation);
                var (v, a) = (world.Ship.Velocity, world.Ship.AngularVelocity);
                Assert.That(
                    new[] { p.x, p.y, p.z, q.x, q.y, q.z, q.w, v.x, v.y, v.z, a.x, a.y, a.z },
                    // Exact on the PC that recorded it. Another one may round differently.
                    Is.EqualTo(Record[second]).Within(0.01f), $"After {second + 1} s.");
            }
        }

        private static GripDriftTuning Recorded() => new GripDriftTuning
        {
            MaxSpeed = 80f, Thrust = 140f, DriftThrust = 0.25f, OverspeedFade = 100f, DashKept = 1f,
            GripSeconds = 0.15f, DriftGripSeconds = 2.5f, TurnGrip = 1f, GripReturnSeconds = 0.15f, FallRecovery = 270f,
            CoastSeconds = 2f, DriftTrigger = 0.2f, BrakeTrigger = 0.5f, LightBrakeSeconds = 1.5f, FullBrakeSeconds = 0.36f,
            YawSpeed = 240f, PitchSpeed = 160f, BestTurnSpeed = 45f, TurnAtRest = 0.6f, TurnAtMaxSpeed = 0.55f,
            TurnFalloff = 0.5f, DriftTurn = 1.35f, MaxPitch = 80f, TurnSeconds = 0.1f, LevelingResponse = 5f, BankAngle = 60f,
        };

        private static ShipInput Input(int tick)
        {
            var seconds = tick / 120f;
            return new ShipInput(
                default, Mathf.Sin(seconds * 0.9f), 0.6f * Mathf.Cos(seconds * 1.7f),
                stick: new Numerics.Vector2(Mathf.Sin(seconds * 2.1f), 0f),
                rightTrigger: 0.7f + 0.5f * Mathf.Sin(seconds * 1.1f), leftTrigger: Mathf.Sin(seconds * 2.6f) - 0.2f);
        }
    }
}
