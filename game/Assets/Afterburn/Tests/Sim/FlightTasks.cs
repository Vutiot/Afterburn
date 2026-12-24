using System;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Sim.Tests
{
    /// <summary>
    /// What a player has to be able to do in a cramped arena, flown by a SimulatedPilot. Each task gives the
    /// numbers that tell how well it went.
    /// </summary>
    internal static class FlightTasks
    {
        /// <summary>From the middle of the Ship to its furthest corner, in metres.</summary>
        public const float ShipSize = 2.9f;

        public const float CorridorWidth = 40f;

        public struct Result
        {
            public float Seconds;

            /// <summary>How far the Ship got from where it belongs, in metres.</summary>
            public float Off;
            public float Speed;

            /// <summary>In degrees.</summary>
            public float Angle;
            public bool Done;

            public override string ToString() =>
                $"{(Done ? "done" : "NOT done")} after {Seconds:F2} s, off by {Off:F1} m, speed {Speed:F1}, angle {Angle:F1}";
        }

        /// <summary>Lets go of everything in full flight.</summary>
        /// <returns>Off: how much the altitude changed.</returns>
        public static Result HandsOff(FlightModel model, float speed, FlightSettings settings = null)
        {
            using var world = Flying(model, Vector3.forward * speed, settings: settings);
            var off = 0f;
            world.Run(ShipInput.None, 10f, () => off = Mathf.Max(off, Mathf.Abs(world.Ship.Position.y)));
            return new Result { Done = true, Seconds = 10f, Off = off, Speed = world.Ship.Velocity.magnitude };
        }

        /// <summary>Brakes for a wall that suddenly appears.</summary>
        /// <returns>Off: how far the Ship still went. Speed: a second later, with the brake still held.</returns>
        public static Result Stop(FlightModel model, SimulatedPilot.Habits habits, FlightSettings settings = null)
        {
            using var world = Flying(model, Vector3.forward * TopSpeed(model, settings), settings: settings);
            var pilot = new SimulatedPilot(world, habits);
            for (var tick = FlightWorld.Ticks(SimulatedPilot.ReactionSeconds); tick > 0; tick--)
                pilot.Step(Vector2.zero, Vector2.zero, 1f, 0f);
            var result = Until(8f, () => world.Ship.Velocity.magnitude < 1f, () => pilot.Fly(Vector3.forward, 0f));
            result.Off = world.Ship.Position.magnitude;
            for (var tick = FlightWorld.Ticks(1f); tick > 0; tick--)
                pilot.Fly(Vector3.forward, 0f);
            result.Speed = world.Ship.Velocity.magnitude;
            return result;
        }

        /// <summary>
        /// Through a corner of 90 degrees in a corridor, 40 m wide and high, and 200 m on.
        /// </summary>
        /// <param name="cornerSpeed">What the pilot slows down to.</param>
        /// <param name="fullBrake">How much too fast is worth the whole brake.</param>
        /// <returns>Off: how far from the middle of the corridor. Speed: the slowest.</returns>
        public static Result Corner(
            FlightModel model, SimulatedPilot.Habits habits, float cornerSpeed, float fullBrake,
            FlightSettings settings = null)
        {
            // How hard the pilot plans to brake, per second squared.
            const float slowing = 45f;
            const float before = 250f;
            const float after = 200f;
            var top = TopSpeed(model, settings);
            using var world = Flying(model, Vector3.forward * top, Vector3.back * before, settings);
            var pilot = new SimulatedPilot(world, habits);
            var (off, slowest) = (0f, top);
            var result = Until(20f, () => world.Ship.Position.x > after, () =>
            {
                var here = pilot.Position;
                var ahead = Mathf.Max(12f, pilot.Velocity.magnitude * 0.45f);
                // A point on the middle line, a little ahead, and around the corner in time.
                var target = here.z + ahead < 0f ? new Vector3(0f, 0f, here.z + ahead)
                    : new Vector3(Mathf.Max(here.x, 0f) + here.z + ahead, 0f, 0f);
                var toCorner = Mathf.Max(0f, -here.z - CorridorWidth / 2f);
                var speed = here.x > CorridorWidth / 2f
                    ? top : Mathf.Min(top, Mathf.Sqrt(cornerSpeed * cornerSpeed + 2f * slowing * toCorner));
                pilot.Fly((target - here).normalized, speed, fullBrake);

                var place = world.Ship.Position;
                var fromMiddle = place.z < -CorridorWidth / 2f ? Mathf.Abs(place.x)
                    : place.x > CorridorWidth / 2f ? Mathf.Abs(place.z) : Mathf.Max(-place.x, place.z);
                off = Mathf.Max(off, Mathf.Max(fromMiddle, Mathf.Abs(place.y)));
                slowest = Mathf.Min(slowest, world.Ship.Velocity.magnitude);
            });
            (result.Off, result.Speed) = (off, slowest);
            return result;
        }

        /// <summary>Through gates to the left and to the right, one after the other.</summary>
        /// <returns>Off: the furthest from the middle of a gate. Speed: the mean one.</returns>
        public static Result Slalom(
            FlightModel model, SimulatedPilot.Habits habits, float speed, float apart, float aside)
        {
            const int gates = 8;
            using var world = Flying(model, Vector3.forward * speed, Vector3.back * apart);
            var pilot = new SimulatedPilot(world, habits);
            var off = 0f;
            var passed = 0;
            var result = Until(30f, () => passed == gates, () =>
            {
                var here = pilot.Position;
                var next = Mathf.Clamp(Mathf.FloorToInt(here.z / apart) + 1, 0, gates - 1);
                pilot.Fly((Gate(next) + Vector3.forward * 4f - here).normalized, speed);
                if (world.Ship.Position.z < Gate(passed).z)
                    return;
                var from = world.Ship.Position - Gate(passed);
                off = Mathf.Max(off, Mathf.Max(Mathf.Abs(from.x), Mathf.Abs(from.y)));
                passed++;
            });
            (result.Off, result.Speed) = (off, gates * apart / result.Seconds);
            return result;

            Vector3 Gate(int number) => new Vector3(number % 2 == 0 ? aside : -aside, 0f, apart * number);
        }

        /// <summary>To a place that is ahead, to the side and above, and stays there.</summary>
        /// <returns>Off: how far away the Ship rests.</returns>
        public static Result StopAt(
            FlightModel model, SimulatedPilot.Habits habits, Vector3 place, float slowing,
            FlightSettings settings = null)
        {
            var top = TopSpeed(model, settings);
            using var world = Flying(model, Vector3.zero, settings: settings);
            var pilot = new SimulatedPilot(world, habits);
            var rests = 0;
            var result = Until(20f, () => rests > FlightWorld.Ticks(0.5f), () =>
            {
                var way = place - pilot.Position;
                // Where the Ship will be when the thumb has answered.
                var left = Mathf.Max(0f, way.magnitude - pilot.Velocity.magnitude * SimulatedPilot.ReactionSeconds);
                var speed = Mathf.Min(top, left * 1.5f, Mathf.Sqrt(2f * slowing * left));
                var there = way.magnitude < 4f;
                // Aims before it pushes.
                pilot.Fly(there ? pilot.Nose : way.normalized,
                    there || Vector3.Angle(way, pilot.Nose) > 45f ? 0f : speed);
                rests = world.Ship.Velocity.magnitude < 1f && Vector3.Distance(world.Ship.Position, place) < 15f
                    ? rests + 1 : 0;
            });
            result.Off = Vector3.Distance(world.Ship.Position, place);
            result.Speed = world.Ship.Velocity.magnitude;
            return result;
        }

        /// <summary>Back to level flight, from any attitude and any spin.</summary>
        /// <returns>Off: the change of altitude. Angle: how far it is from level at the end.</returns>
        public static Result Recover(
            FlightModel model, SimulatedPilot.Habits habits, Quaternion rotation, Vector3 turning, float speed,
            FlightSettings settings = null)
        {
            using var world = Flying(model, Vector3.zero, settings: settings);
            world.Throw(Vector3.zero, rotation, Vector3.forward * speed);
            world.Ship.GetComponent<Rigidbody>().angularVelocity = turning;
            var pilot = new SimulatedPilot(world, habits);
            var steady = 0;
            var off = 0f;
            var result = Until(10f, () => steady > FlightWorld.Ticks(0.3f), () =>
            {
                pilot.Fly(Vector3.forward, speed);
                var calm = OffLevel(world.Ship) < 10f && Mathf.Abs(Nose(world.Ship).y) < 0.35f
                    && world.Ship.AngularVelocity.magnitude < 0.3f && Mathf.Abs(world.Ship.Velocity.y) < 5f;
                steady = calm ? steady + 1 : 0;
                off = Mathf.Max(off, Mathf.Abs(world.Ship.Position.y));
            });
            (result.Off, result.Angle, result.Speed) = (off, OffLevel(world.Ship), world.Ship.Velocity.magnitude);
            return result;
        }

        /// <summary>A Dash, and then 90 degrees to the right without losing its speed.</summary>
        /// <returns>Off: the change of altitude. Done: whether the Ship stayed supersonic all the way.</returns>
        public static Result SupersonicTurn(
            FlightModel model, SimulatedPilot.Habits habits, float ahead, FlightSettings settings = null)
        {
            using var world = Flying(model, Vector3.forward * TopSpeed(model, settings), settings: settings);
            var pilot = new SimulatedPilot(world, habits);
            pilot.Point(Vector3.forward, 1f, dash: true);
            var supersonic = true;
            var off = 0f;
            var result = Until(12f, () => Heading(world.Ship.Velocity) > 85f, () =>
            {
                // The nose stays a little on the inside of the movement, and never past the new way.
                var nose = Mathf.Min(90f, Heading(pilot.Velocity) + ahead);
                var climb = Mathf.Clamp(-pilot.Velocity.y * 0.01f - pilot.Position.y * 0.005f, -0.3f, 0.3f);
                pilot.Point(Quaternion.Euler(0f, nose, 0f) * Vector3.forward + Vector3.up * climb, 1f);
                supersonic &= world.Simulation.IsSupersonic(0);
                off = Mathf.Max(off, Mathf.Abs(world.Ship.Position.y));
            });
            result.Done &= supersonic;
            (result.Off, result.Speed) = (off, world.Ship.Velocity.magnitude);
            result.Angle = Vector3.Angle(world.Ship.Rotation * Vector3.forward, world.Ship.Velocity);
            return result;

            static float Heading(Vector3 velocity) => Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
        }

        /// <summary>A flip at full speed, chosen with the stick, and then 45 degrees to the right.</summary>
        /// <param name="way">Where the left stick points.</param>
        /// <returns>
        /// Off: how far the speed changed. Angle: how far the Ship is from its rotation before. Seconds: from the end
        /// of the flip until the nose rests in the new direction.
        /// </returns>
        public static Result FlipAndTurn(SimulatedPilot.Habits habits, Vector2 way, FlightSettings settings = null)
        {
            var before = Vector3.forward * TopSpeed(FlightModel.Rocket, settings);
            using var world = Flying(FlightModel.Rocket, before, settings: settings);
            var pilot = new SimulatedPilot(world, habits);
            // The stick first, then the button, and the thumb lets go once the player sees the flip.
            for (var tick = 0; tick < FlightWorld.Ticks(0.1f); tick++)
                pilot.Step(Vector2.zero, way, 1f, 0f);
            pilot.Step(Vector2.zero, way, 1f, 0f, flip: true);
            var held = FlightWorld.Ticks(SimulatedPilot.ReactionSeconds);
            var flipped = Until(3f, () => !world.Simulation.IsFlipping(0), () =>
                pilot.Step(Vector2.zero, held-- > 0 ? way : Vector2.zero, 1f, 0f));
            var change = world.Ship.Velocity - before;
            var angle = Quaternion.Angle(world.Ship.Rotation, Quaternion.identity);

            var aim = Quaternion.Euler(0f, 45f, 0f) * Vector3.forward;
            var steady = 0;
            var result = Until(5f, () => steady > FlightWorld.Ticks(0.2f), () =>
            {
                pilot.Point(aim, 1f);
                steady = Vector3.Angle(Nose(world.Ship), aim) < 4f ? steady + 1 : 0;
            });
            result.Done &= flipped.Done;
            (result.Off, result.Angle, result.Speed) = (change.magnitude, angle, world.Ship.Velocity.magnitude);
            return result;
        }

        /// <summary>How far the wings are from level, in degrees. 180 is upside down.</summary>
        public static float OffLevel(ShipBody ship) => Mathf.Abs(Mathf.Atan2(
            (ship.Rotation * Vector3.right).y, (ship.Rotation * Vector3.up).y)) * Mathf.Rad2Deg;

        public static Vector3 Nose(ShipBody ship) => ship.Rotation * Vector3.forward;

        private static float TopSpeed(FlightModel model, FlightSettings settings) => FlightModels.Of(model)
            .Tuning(FlightWorld.TuningWith(tuning => settings?.ApplyTo(tuning, model))).MaxSpeed;

        private static FlightWorld Flying(
            FlightModel model, Vector3 velocity, Vector3 position = default, FlightSettings settings = null)
        {
            var world = new FlightWorld(model: model);
            world.Step(new ShipInput(default, settings: settings));
            world.Throw(position, Quaternion.identity, velocity);
            return world;
        }

        private static Result Until(float most, Func<bool> done, Action tick)
        {
            var ticks = 0;
            for (; ticks < FlightWorld.Ticks(most) && !done(); ticks++)
                tick();
            return new Result { Done = done(), Seconds = ticks / (float)FlightWorld.Tuning.TicksPerSecond };
        }
    }
}
