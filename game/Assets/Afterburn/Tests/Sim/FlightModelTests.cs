using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    /// <summary>What every flight model has to respect, and what happens when the player switches between them.</summary>
    public sealed class FlightModelTests
    {
        private const float SpeedTolerance = 0.01f;

        private static readonly ShipInput Toggle = new ShipInput(default, toggleEngines: true);
        private static readonly Numerics.Vector3 Forward = new Numerics.Vector3(0f, 0f, 1f);

        private static float TickSeconds => 1f / FlightWorld.Tuning.TicksPerSecond;
        private static float Gravity => FlightWorld.Tuning.Flight.Gravity;
        private static float DashSpeed => FlightWorld.Tuning.Dash.Speed;

        private static FlightModelTuning Tuning(FlightModel model) => FlightModels.Of(model).Tuning(FlightWorld.Tuning);

        [Test]
        public void SameInputsGiveTheSameState([Values] FlightModel model)
        {
            Assert.That(FlyAbout(model), Is.EqualTo(FlyAbout(model)));
        }

        [Test]
        public void ThrustAloneNeverPassesTheTopSpeed(
            [Values] FlightModel model, [ValueSource(nameof(Directions))] Vector3 direction, [Values(0f, 80f)] float noseUp)
        {
            var limit = Tuning(model).MaxSpeed + SpeedTolerance;
            using var world = new FlightWorld(Quaternion.Euler(-noseUp, 0f, 0f), model: model);
            world.Run(new ShipInput(direction.ToNumerics()), 4f, () =>
                Assert.That(world.Ship.Velocity.magnitude, Is.LessThanOrEqualTo(limit)));
            for (var tick = 0; tick < FlightWorld.Ticks(5f); tick++)
            {
                world.Step(Manoeuvre(tick));
                Assert.That(world.Ship.Velocity.magnitude, Is.LessThanOrEqualTo(limit));
            }
        }

        /// <summary>Relit Engines carry a fall for a moment more, and thrust must not come on top of that.</summary>
        [Test]
        public void CuttingTheEnginesInADiveGivesNoMoreThanTheFall(
            [Values] FlightModel model, [Values(30f, 45f, 60f, 90f)] float noseDown, [Values(0.3f, 0.5f)] float period)
        {
            const float cut = 0.1f;
            var dive = Quaternion.Euler(noseDown, 0f, 0f);
            var most = Tuning(model).MaxSpeed + Gravity * (cut + TickSeconds) + SpeedTolerance;
            using var world = new FlightWorld(model: model);
            world.Throw(Vector3.zero, dive, dive * Vector3.forward * Tuning(model).MaxSpeed);
            for (var tick = 0; tick < FlightWorld.Ticks(8f); tick++)
            {
                var part = tick % FlightWorld.Ticks(period);
                world.Step(new ShipInput(Forward, toggleEngines: part == 0 || part == FlightWorld.Ticks(cut)));
                Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(most), $"Tick {tick}.");
            }
        }

        /// <summary>A Ship that coasts for a minute is this slow, and rounding then hides the direction.</summary>
        [Test]
        public void ShipThatHardlyMovesFliesLikeOneThatStandsStill(
            [Values] FlightModel model, [Values(4e-23f, 1e-22f, 1e-12f, 1e-7f)] float speed)
        {
            var random = new System.Random(1);
            float Any() => (float)random.NextDouble() * 2f - 1f;
            var (tuning, tickSeconds) = (FlightWorld.Tuning, TickSeconds);
            var wrong = 0;
            // Only a few in 10,000 went wrong.
            for (var time = 0; time < 20000; time++)
            {
                var rotation = Numerics.Quaternion.CreateFromYawPitchRoll(Any() * 3f, Any() * 3f, Any() * 3f);
                var input = new ShipInput(new Numerics.Vector3(0f, 0f, time % 3 - 1f));
                var moving = Next(new Numerics.Vector3(Any(), Any(), Any()) * speed);
                // Whatever is not a number is wrong as well.
                if (!((moving - Next(Numerics.Vector3.Zero)).Length() < 1e-6f))
                    wrong++;

                Numerics.Vector3 Next(Numerics.Vector3 velocity)
                {
                    var memory = new FlightMemory();
                    var ship = new ShipMotion(rotation, velocity, Numerics.Vector3.Zero, false, 0f);
                    return velocity + tickSeconds * FlightModels.Of(model).LinearAcceleration(
                        input, ship, ref memory, tuning, tickSeconds);
                }
            }
            Assert.That(wrong, Is.Zero);
        }

        // Faster than any flight in this room can get, with or without the speed limit.
        [Test]
        public void NothingGoesThroughTheRoom(
            [Values] FlightModel model, [ValueSource(nameof(Directions))] Vector3 direction, [Values(250f, 600f)] float speed)
        {
            using var world = new FlightWorld(inTestRoom: true, model: model, tuning: Unlimited());
            var room = InnerSpace(world.Room);
            world.Throw(world.Ship.Position, Quaternion.LookRotation(direction), direction * speed);
            for (var tick = 0; tick < FlightWorld.Ticks(6f); tick++)
            {
                world.Step(new ShipInput(Forward, 0.3f, 0f, tick % 100 == 50, tick % 90 == 0));
                Assert.That(room.Contains(world.Ship.Position), $"It left the room at tick {tick}: {world.Ship.Position}.");
            }
        }

        // As fast as a player can get in this room without the speed limit, and more. A wall hit by a wing tip
        // or a spinning Ship is the hardest case for physics.
        [Test]
        public void SpinningShipNeverGoesThroughAWall([Values(370f, 600f)] float speed)
        {
            using var world = new FlightWorld(inTestRoom: true, model: FlightModel.Rocket, tuning: Unlimited());
            var room = InnerSpace(world.Room);
            var random = new System.Random(3);
            world.Step(Toggle);
            for (var hit = 0; hit < 300; hit++)
            {
                var towards = Quaternion.Euler(Between(-60f, 60f), 90f * (hit % 4) + Between(-60f, 60f), 0f) * Vector3.forward;
                var wall = Quaternion.Euler(0f, 90f * (hit % 4), 0f) * Vector3.forward;
                var start = room.center + wall * (room.extents.x - 15f)
                    + Vector3.up * Between(-100f, 100f) + Vector3.Cross(wall, Vector3.up) * Between(-200f, 200f);
                world.Throw(start, Quaternion.Euler(Between(0f, 360f), Between(0f, 360f), Between(0f, 360f)), towards * speed);
                world.Ship.GetComponent<Rigidbody>().angularVelocity =
                    new Vector3(Between(-5f, 5f), Between(-5f, 5f), Between(-5f, 5f));
                world.Run(ShipInput.None, 0.2f, () =>
                    Assert.That(room.Contains(world.Ship.Position), $"Hit {hit} left the room: {world.Ship.Position}."));
            }

            float Between(float least, float most) => Mathf.Lerp(least, most, (float)random.NextDouble());
        }

        [Test]
        public void AddingUpDashesNeverGoesThroughTheRoom(
            [Values] FlightModel model, [ValueSource(nameof(FewDirections))] Vector3 direction)
        {
            using var world = new FlightWorld(Quaternion.LookRotation(direction), inTestRoom: true, model: model);
            var room = InnerSpace(world.Room);
            world.Step(new ShipInput(default, toggleSpeedLimit: true));
            for (var tick = 0; tick < FlightWorld.Ticks(12f); tick++)
            {
                world.Step(DashThenCut(tick));
                Assert.That(room.Contains(world.Ship.Position), $"It left the room at tick {tick}: {world.Ship.Position}.");
            }
        }

        [Test]
        public void CutShipKeepsItsMomentumFallsAndStillTurns([Values] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            world.Run(new ShipInput(Forward), 1f);
            var velocity = world.Ship.Velocity;
            var rotation = world.Ship.Rotation;
            world.Step(Toggle);
            Assert.That(world.Ship.EnginesOn, Is.False);

            var steering = new ShipInput(Numerics.Vector3.One, 1f, 0.5f, stick: Numerics.Vector2.One, rightTrigger: 1f);
            var fallen = TickSeconds;
            world.Run(steering, 1f, () =>
            {
                fallen += TickSeconds;
                Assert.That(
                    Vector3.Distance(world.Ship.Velocity, velocity + Vector3.down * (Gravity * fallen)),
                    Is.LessThan(SpeedTolerance));
            });
            Assert.That(Quaternion.Angle(world.Ship.Rotation, rotation), Is.GreaterThan(45f));
            Assert.That(world.Ship.Thrust, Is.EqualTo(0f));
        }

        [Test]
        public void RelightGivesThrustAtOnceButAFastFallNeedsDistance([Values] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            world.Step(Toggle);
            world.Run(ShipInput.None, 2f);
            var fall = -world.Ship.Velocity.y;
            var height = world.Ship.Position.y;
            Assert.That(fall, Is.GreaterThan(Gravity * 1.99f));

            world.Step(new ShipInput(Forward, toggleEngines: true));
            Assert.That(world.Ship.EnginesOn, Is.True);
            Assert.That(world.Ship.Velocity.z, Is.GreaterThan(0.5f), "There is no thrust.");
            Assert.That(-world.Ship.Velocity.y, Is.GreaterThan(fall * 0.95f), "The fall was cancelled.");

            for (var ticks = FlightWorld.Ticks(4f); ticks > 0 && world.Ship.Velocity.y < -1f; ticks--)
                world.Step(ShipInput.None);
            Assert.That(world.Ship.Velocity.y, Is.GreaterThanOrEqualTo(-1f), "It never stopped.");
            Assert.That(height - world.Ship.Position.y, Is.InRange(20f, 100f));
        }

        [Test]
        public void DashIsFeltAtOnceAndForATenthOfASecond(
            [Values] FlightModel model, [ValueSource(nameof(StickDirections))] Vector3 direction, [Values] bool atFullSpeed)
        {
            using var world = new FlightWorld(model: model);
            if (atFullSpeed)
                world.Run(new ShipInput(Forward), 2f);
            var before = Vector3.Dot(world.Ship.Velocity, direction);
            world.Step(new ShipInput(direction.ToNumerics(), dash: true));
            var after = Vector3.Dot(world.Ship.Velocity, direction);
            Assert.That(after - before, Is.EqualTo(DashSpeed).Within(DashSpeed * 0.06f));

            // Only what is above the speed held against the Dash can be left of it.
            var left = Mathf.Min(DashSpeed, after) * 0.6f;
            world.Run(new ShipInput(direction.ToNumerics()), 0.1f);
            Assert.That(Vector3.Dot(world.Ship.Velocity, direction), Is.GreaterThan(left));
        }

        [Test]
        public void DashRelightsTheEnginesAndItsCooldownIsTheSame([Values] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            world.Step(Toggle);
            world.Step(new ShipInput(default, dash: true));
            Assert.That(world.Ship.EnginesOn, Is.True);
            Assert.That(world.Simulation.DashSecondsLeft(0),
                Is.EqualTo(FlightWorld.Tuning.Dash.Cooldown - TickSeconds).Within(0.001f));
        }

        [Test]
        public void ShipIsStableAfterACrash([Values] FlightModel model, [Values(-45f, 0f, 45f)] float noseUp, [Values(0f, 35f)] float yaw)
        {
            using var world = new FlightWorld(Quaternion.Euler(-noseUp, yaw, 0f), inTestRoom: true, model: model);
            var room = InnerSpace(world.Room);
            world.Run(new ShipInput(Forward, dash: true), 6f, () => Assert.That(room.Contains(world.Ship.Position)));
            world.Run(ShipInput.None, 12f, () => Assert.That(room.Contains(world.Ship.Position)));

            Assert.That(world.Ship.AngularVelocity.magnitude, Is.LessThan(0.05f), "It still spins.");
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(0.5f));
            // A Rocket may stay on its back, where the wall left it.
            if (model != FlightModel.Rocket)
                Assert.That((world.Ship.Rotation * Vector3.up).y, Is.GreaterThan(0.17f), "It ended upside down.");
        }

        [Test]
        public void SwitchingKeepsTheMovementOfThatTick(
            [Values] FlightModel from, [Values(1, 2, 3)] int modelsFurther, [Values] Situation situation)
        {
            var to = (FlightModel)(((int)from + modelsFurther) % 4);
            using var world = In(situation, from);
            var (position, velocity) = (world.Ship.Position, world.Ship.Velocity);
            var (rotation, turning) = (world.Ship.Rotation, world.Ship.AngularVelocity);
            var enginesOn = world.Ship.EnginesOn;

            world.SwitchTo(to);
            // One tick of forces and no more, whatever model takes over.
            Assert.That(Vector3.Distance(world.Ship.Velocity, velocity), Is.LessThan(6f));
            Assert.That(Vector3.Distance(world.Ship.Position, position + velocity * TickSeconds), Is.LessThan(0.06f));
            Assert.That(Quaternion.Angle(world.Ship.Rotation, rotation), Is.LessThan(3.5f));
            Assert.That(Vector3.Distance(world.Ship.AngularVelocity, turning), Is.LessThan(1.3f));
            Assert.That(world.Ship.EnginesOn, Is.EqualTo(enginesOn));
        }

        /// <summary>Hover would stop it almost at once, and Grip would turn it into forward speed.</summary>
        [Test]
        public void ModelThatTakesOverInAFallDoesNotCancelIt(
            [Values(FlightModel.Hover, FlightModel.Rocket, FlightModel.GripDrift)] FlightModel to)
        {
            const float fall = 60f;
            using var world = new FlightWorld(model: FlightModel.SixAxis);
            world.Throw(Vector3.zero, Quaternion.identity, Vector3.down * fall);
            world.SwitchTo(to);
            for (var tick = 1; tick <= FlightWorld.Ticks(0.2f); tick++)
            {
                Assert.That(-world.Ship.Velocity.y, Is.GreaterThanOrEqualTo(
                    fall - FlightWorld.Tuning.Flight.FallRecovery * TickSeconds * tick - SpeedTolerance), $"Tick {tick}.");
                world.Step(ShipInput.None);
            }
        }

        [Test]
        public void GravityAndSpinResistanceAreTheSameInEveryModel([Values] FlightModel model)
        {
            const float gravity = 20f;
            using var usual = new FlightWorld(model: model);
            using var world = new FlightWorld(model: model, tuning: FlightWorld.TuningWith(tuning =>
            {
                tuning.Flight.Gravity = gravity;
                tuning.Flight.SpinResistance *= 2f;
            }));
            usual.Step(ShipInput.None);
            world.Step(Toggle);
            world.Run(ShipInput.None, 1f - TickSeconds);
            Assert.That(-world.Ship.Velocity.y, Is.EqualTo(gravity).Within(SpeedTolerance));
            Assert.That(world.Ship.GetComponent<Rigidbody>().inertiaTensor.x,
                Is.EqualTo(usual.Ship.GetComponent<Rigidbody>().inertiaTensor.x * 2f).Within(0.01f).Percent);
        }

        [Test]
        public void SwitchedShipComesBackSmoothly(
            [Values] FlightModel from, [Values(1, 2, 3)] int modelsFurther, [Values] Situation situation)
        {
            var to = (FlightModel)(((int)from + modelsFurther) % 4);
            using var world = In(situation, from);
            world.SwitchTo(to);
            if (!world.Ship.EnginesOn)
                world.Step(Toggle);

            var velocity = world.Ship.Velocity;
            world.Run(ShipInput.None, 10f, () =>
            {
                // A stop from full speed takes at least a few ticks in every model.
                Assert.That(Vector3.Distance(world.Ship.Velocity, velocity), Is.LessThan(12f));
                velocity = world.Ship.Velocity;
            });
            Assert.That(world.Ship.AngularVelocity.magnitude, Is.LessThan(0.05f));
            Assert.That(velocity.magnitude, Is.LessThan(1f));
            // A Rocket that took over upside down stays so, for a player who does it on purpose.
            if (to != FlightModel.Rocket)
            {
                Assert.That((world.Ship.Rotation * Vector3.right).y, Is.EqualTo(0f).Within(0.01f), "It is not level.");
                Assert.That((world.Ship.Rotation * Vector3.up).y, Is.GreaterThan(0f), "It is upside down.");
            }
        }

        [Test]
        public void ModelIsTheSameForEveryPlayer([Values(0, 1)] int player)
        {
            using var world = new FlightWorld(ships: 2);
            var inputs = new ShipInput[2];
            inputs[player] = new ShipInput(default, previousModel: true);
            world.Simulation.Step(inputs);
            world.Simulation.Step(new ShipInput[2]);
            Assert.That(world.Simulation.Model, Is.EqualTo(FlightModel.GripDrift));

            inputs[player] = new ShipInput(default, previousModel: true);
            world.Simulation.Step(inputs);
            Assert.That(world.Simulation.Model, Is.EqualTo(FlightModel.Rocket));
            var roll = new ShipInput(default, stick: Numerics.Vector2.UnitX);
            for (var tick = 0; tick < 20; tick++)
                world.Simulation.Step(new[] { roll, roll });
            // Nothing but a Rocket rolls.
            Assert.That(world.Simulation.Ships.Select(ship => ship.AngularVelocity.z), Has.All.LessThan(-1f));
        }

        public enum Situation
        {
            FallingWithoutEngines,
            JustAfterADash,
            UpsideDownAndFast,
            BackwardsAndTooFast,
        }

        private static FlightWorld In(Situation situation, FlightModel model)
        {
            var world = new FlightWorld(model: model);
            switch (situation)
            {
                case Situation.FallingWithoutEngines:
                    world.Run(new ShipInput(Forward), 1f);
                    world.Step(Toggle);
                    world.Run(ShipInput.None, 1.5f);
                    break;
                case Situation.JustAfterADash:
                    world.Run(new ShipInput(Forward, 0.4f), 1f);
                    world.Step(new ShipInput(new Numerics.Vector3(1f, 0f, 0f), dash: true));
                    world.Run(ShipInput.None, 0.05f);
                    break;
                case Situation.UpsideDownAndFast:
                    world.Throw(Vector3.zero, Quaternion.Euler(20f, 30f, 180f), new Vector3(30f, -60f, 70f));
                    break;
                case Situation.BackwardsAndTooFast:
                    world.Throw(Vector3.zero, Quaternion.Euler(-100f, 0f, 0f), new Vector3(0f, -20f, -180f));
                    break;
            }
            return world;
        }

        /// <summary>A Dash as soon as it is ready, and a cut right after it to keep its speed.</summary>
        internal static ShipInput DashThenCut(int tick)
        {
            var sinceDash = tick % FlightWorld.Ticks(FlightWorld.Tuning.Dash.Cooldown);
            return new ShipInput(Forward, 0f, 0f, sinceDash == 1, sinceDash == 0);
        }

        internal static GameTuningData Unlimited() => FlightWorld.TuningWith(tuning => tuning.SpeedLimit = 0f);

        /// <summary>
        /// Physics may let a very fast Ship sink into a wall for a tick, and then pushes it back. It would come
        /// out on the other side only from beyond the middle of the wall, which is 2.5 m deep.
        /// </summary>
        internal static Bounds InnerSpace(GameObject room)
        {
            var space = EngineTests.InnerSpace(room);
            space.Expand(2f * 2f);
            return space;
        }

        private static string FlyAbout(FlightModel model)
        {
            using var world = new FlightWorld(inTestRoom: true, model: model);
            for (var tick = 0; tick < FlightWorld.Ticks(20f); tick++)
                world.Step(Manoeuvre(tick, tick % 156 == 0, tick % 60 == 0));
            // "R" keeps every bit, so this compares exact values and not rounded ones.
            return string.Join(" ", world.Ship.Position.ToString("R"), world.Ship.Rotation.ToString("R"),
                world.Ship.Velocity.ToString("R"), world.Ship.AngularVelocity.ToString("R"));
        }

        /// <summary>Uses every control, the same every time.</summary>
        internal static ShipInput Manoeuvre(int tick, bool toggles = false, bool dashes = false)
        {
            var steering = HoverFlightTests.Manoeuvre(tick);
            var seconds = tick / (float)FlightWorld.Tuning.TicksPerSecond;
            return new ShipInput(
                steering.Move, steering.Yaw, steering.Pitch, toggles, dashes,
                stick: new Numerics.Vector2(Mathf.Sin(seconds * 2.1f), Mathf.Cos(seconds * 1.1f)),
                rightTrigger: Mathf.Sin(seconds * 0.8f), leftTrigger: -Mathf.Sin(seconds * 0.6f));
        }

        private static IEnumerable<Vector3> Directions() => HoverFlightTests.Directions();

        private static IEnumerable<Vector3> FewDirections() => HoverFlightTests.FewDirections();

        private static IEnumerable<Vector3> StickDirections()
        {
            yield return Vector3.forward;
            yield return Vector3.back;
            yield return Vector3.left;
            yield return Vector3.right;
        }
    }
}
