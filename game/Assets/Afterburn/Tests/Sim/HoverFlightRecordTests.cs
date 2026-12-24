using System;
using System.Collections.Generic;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    /// <summary>
    /// Keeps the flight called "Actuel" exactly as Al left it, while other flight models are compared with
    /// it. The numbers were recorded before those were added, and before the speed of a Dash was kept.
    /// </summary>
    public sealed class HoverFlightRecordTests
    {
        /// <summary>
        /// Every second: position, rotation, velocity and turning, in a flight with turns, Engine cuts and
        /// Dashes, and no speed limit.
        /// </summary>
        private static readonly float[][] Record =
        {
            new[] { 13.5837116f, 78.13521f, 7.13420963f, -0.24264437f, 0.711746037f, 0.5907529f, 0.292493373f,
                4.2288723f, 159.028564f, -48.8741722f, -0.198728815f, 4.30313444f, -0.231473476f },
            new[] { -17.0695229f, 176.183029f, -11.5848951f, -0.428004116f, -0.5271923f, 0.2977514f, -0.670987964f,
                -36.4988976f, 69.11029f, -12.3766851f, 0.8403176f, 6.293213f, -2.78580785f },
            new[] { -35.2530174f, 196.985519f, -5.74457073f, 0.5827244f, -0.151751921f, 0.1092138f, 0.7908705f,
                42.14202f, -59.8003922f, 30.7880821f, -1.0817337f, 2.40770364f, -0.470116377f },
            new[] { 6.49769545f, 130.789642f, 0.97854203f, -0.606272042f, -0.1574155f, -0.118050933f, 0.770531356f,
                33.16403f, -75.06163f, 2.73456454f, -0.6212367f, -2.65577459f, -0.286628f },
            new[] { 30.4642887f, 49.841423f, 14.4678278f, 0.334353179f, -0.6500533f, -0.358986169f, -0.5803168f,
                -4.09026432f, -12.2724838f, 27.7682667f, -0.3172664f, -5.22462273f, -1.95201862f },
            new[] { -8.555669f, 41.36589f, 27.8118458f, 0.2246423f, 0.717901349f, -0.596687138f, 0.279495955f,
                -42.4615364f, -28.039423f, 10.89896f, -0.0586359575f, -4.94271946f, -0.165297821f },
            new[] { -52.1711044f, 8.367095f, 31.20555f, 0.327712655f, 0.00259315339f, 0.000467991253f, 0.944773734f,
                -50.4101524f, -4.414425f, -31.84391f, -2.64833164f, -0.017770756f, -0.00616358034f },
            new[] { -128.640152f, -55.67337f, 20.175808f, -0.198409379f, 0.7298266f, 0.6102992f, 0.235630319f,
                -71.02589f, -125.639275f, 27.7380676f, 0.0344076045f, 4.46330452f, 0.0058242213f },
            new[] { -199.666763f, -204.000153f, 47.9139f, 0.07367793f, -0.6387662f, -0.0868527442f, -0.7609244f,
                -71.02589f, -170.639282f, 27.7380676f, 0.6475798f, 5.46916628f, -3.06961274f },
            new[] { -211.015366f, -341.124023f, 78.8303757f, 0.6349242f, -0.117554605f, 0.09903582f, 0.757128954f,
                40.60894f, -93.01428f, 11.2990942f, 0.0075368695f, 2.45529413f, -0.004570704f },
        };

        /// <summary>If Al tunes this flight on purpose, change these values. The recorded flight stays valid.</summary>
        [Test]
        public void TunedValuesAreUnchanged()
        {
            var expected = new Dictionary<string, float>();
            foreach (var field in typeof(FlightTuning).GetFields())
                expected.Add(field.Name, (float)field.GetValue(Recorded()));
            // Al asked for this one later. It changes nothing without a Dash, as KeptSpeedTests shows.
            expected[nameof(FlightTuning.DashKept)] = 1f;
            var actual = new Dictionary<string, float>();
            foreach (var field in typeof(FlightTuning).GetFields())
                actual.Add(field.Name, (float)field.GetValue(FlightWorld.Tuning.Flight));
            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void SameValuesStillGiveTheRecordedFlight()
        {
            using var world = new FlightWorld(tuning: FlightWorld.TuningWith(tuning =>
            {
                tuning.TicksPerSecond = 120;
                tuning.SpeedLimit = 0f;
                tuning.Flight = Recorded();
                tuning.Dash = new DashTuning { Speed = 120f, Cooldown = 2f, LeastSteering = 0.2f };
            }));
            for (var second = 0; second < Record.Length; second++)
            {
                for (var tick = 0; tick < 120; tick++)
                    world.Step(Input(second * 120 + tick));
                var (p, q) = (world.Ship.Position, world.Ship.Rotation);
                var (v, a) = (world.Ship.Velocity, world.Ship.AngularVelocity);
                Assert.That(
                    new[] { p.x, p.y, p.z, q.x, q.y, q.z, q.w, v.x, v.y, v.z, a.x, a.y, a.z },
                    // Exact on the PC that recorded it. Another one may round differently.
                    Is.EqualTo(Record[second]).Within(0.01f), $"After {second + 1} s.");
            }
        }

        private static ShipInput Input(int tick)
        {
            var seconds = tick / 120f;
            return new ShipInput(
                new Numerics.Vector3(Mathf.Sin(seconds * 0.7f), Mathf.Sin(seconds * 1.3f), Mathf.Cos(seconds * 0.4f)),
                Mathf.Sin(seconds * 0.9f), Mathf.Cos(seconds * 1.7f), tick % 156 == 155, tick % 200 == 100);
        }

        private static FlightTuning Recorded() => new FlightTuning
        {
            MaxSpeed = 80f, Acceleration = 600f, Braking = 270f, MoveResponse = 18f, DashFade = 200f, DashKept = 0f,
            Gravity = 45f, FallRecovery = 90f,
            YawSpeed = 320f, PitchSpeed = 200f, MaxPitch = 80f,
            TurnAcceleration = 7000f, TurnResponse = 40f, LevelingResponse = 8f, SpinResistance = 5f,
        };
    }
}
