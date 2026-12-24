using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// Keeps the camera out of the rock, with nothing between it and the Ship. It comes closer at once, then swings
    /// to a place with more room, and returns slowly, so rough rock does not shake the view. It only jumps around
    /// the Ship when there is no room at all where it is. It only asks the physics, and changes nothing.
    /// </summary>
    internal sealed class CameraClearance
    {
        // In metres. More than from the camera to a corner of its picture, and less than from the middle of a
        // Ship to its belly, or the sphere would already touch the ground under it.
        private const float Radius = 0.3f;

        // In metres. A Ship closer than this fills the picture, so the camera goes around it instead.
        private const float Nearest = 5f;

        // In metres. Just behind the tail of the Ship. The camera only stays this close until it is around it.
        private const float LeastOnTheWay = 2.6f;

        // In metres. Where nothing has room enough, it only moves for this much more.
        private const float WorthMoving = 1.5f;

        // In degrees. Up when there is rock behind the Ship, down when there is rock above it. The last one looks
        // back from over the nose, so it is only for places without any room below it.
        private const float LiftStep = 7.5f;
        private const float HighestLift = 75f;
        private const float LowestLift = -90f;
        private const float LastLift = 105f;

        // Per second.
        private const float ReturnResponse = 5f;
        private const float SwingResponse = 12f;

        // In seconds. Longer than a Ship needs to fly past something that is in the way.
        private const float LongestWait = 0.25f;

        private readonly RaycastHit[] hits = new RaycastHit[16];
        private PhysicsScene physics;
        private Vector3 ship;
        private Vector3 usual;
        private Vector3 axis;

        // How much closer to the Ship, in metres, and how much higher around it, in degrees, than usual.
        private float closer;
        private float lift;

        // For how long it has not come closer to its goal, in seconds.
        private float waited;

        /// <summary>Forgets where the camera was.</summary>
        public void Reset() => closer = lift = waited = 0f;

        /// <summary>Call once per frame.</summary>
        /// <param name="usualOffset">Where the camera belongs in open space, seen from the Ship.</param>
        /// <param name="up">Of the view.</param>
        /// <returns>Where the camera can be now, seen from the Ship.</returns>
        public Vector3 Offset(PhysicsScene scene, Vector3 shipPosition, Vector3 usualOffset, Vector3 up, float seconds)
        {
            physics = scene;
            ship = shipPosition;
            usual = usualOffset;
            axis = Vector3.Cross(usual, up).normalized;

            var (best, goal) = FindPlace();
            var blocked = usual.magnitude - Swing(goal, best, seconds);
            closer = Mathf.Max(blocked, Mathf.Lerp(blocked, closer, Mathf.Exp(-ReturnResponse * seconds)));
            if (goal == 0f && closer < 0.01f && Mathf.Abs(lift) < 0.1f)
                Reset();
            return closer == 0f && lift == 0f ? usual : Line(lift) * (usual.magnitude - closer);
        }

        /// <summary>
        /// Goes on towards the goal, or waits, or jumps there, whatever has some room first. It never waits for long.
        /// </summary>
        /// <returns>How far the camera can go from the Ship on its new line.</returns>
        private float Swing(float goal, float roomAtGoal, float seconds)
        {
            var least = Mathf.Min(LeastOnTheWay, roomAtGoal);
            var next = Mathf.Lerp(goal, lift, Mathf.Exp(-SwingResponse * seconds));
            var free = Free(next);
            if (free >= least)
            {
                lift = next;
                waited = 0f;
                return free;
            }
            free = Free(lift);
            waited += seconds;
            if (free >= least && waited < LongestWait)
                return free;
            lift = goal;
            waited = 0f;
            return roomAtGoal;
        }

        /// <summary>
        /// The usual line if there is room enough, or else the nearest one to it that has it, first on the side
        /// where the camera already is.
        /// </summary>
        private (float distance, float lift) FindPlace()
        {
            var best = (distance: Free(0f), lift: 0f);
            if (best.distance >= Nearest)
                return best;
            var side = lift < 0f ? -1f : 1f;
            if (Search(side) || Search(-side))
                return best;
            for (var step = HighestLift + LiftStep; step <= LastLift && best.distance < LeastOnTheWay; step += LiftStep)
                Try(step);
            var here = Free(lift);
            var enough = Mathf.Max(best.distance - WorthMoving, Mathf.Min(best.distance, LeastOnTheWay));
            return here >= enough ? (here, lift) : best;

            bool Search(float towards)
            {
                var furthest = towards > 0f ? HighestLift : -LowestLift;
                for (var step = LiftStep; step <= furthest; step += LiftStep)
                {
                    if (!Try(towards * step))
                        continue;
                    best = (Nearest, Edge(towards * (step - LiftStep), towards * step));
                    return true;
                }
                return false;
            }

            bool Try(float angle)
            {
                var distance = Free(angle);
                if (distance > best.distance)
                    best = (distance, angle);
                return distance >= Nearest;
            }
        }

        /// <summary>Between a lift without room enough and one with it.</summary>
        private float Edge(float without, float with)
        {
            for (var i = 0; i < 5; i++)
            {
                var middle = (without + with) / 2f;
                if (Free(middle) >= Nearest)
                    with = middle;
                else
                    without = middle;
            }
            return with;
        }

        private Vector3 Line(float angle) => Quaternion.AngleAxis(angle, axis) * usual.normalized;

        /// <summary>How far the camera can go from the Ship on this line.</summary>
        private float Free(float angle)
        {
            var most = usual.magnitude;
            var line = Line(angle);
            var count = physics.SphereCast(
                ship, Radius, line, hits, most, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (Closest(count, most) is var free && free > 0f)
                return free;
            // The sphere already touches something beside the Ship, and then finds nothing behind that.
            count = physics.Raycast(
                ship, line, hits, most + Radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return Mathf.Max(0f, Closest(count, most + Radius) - Radius);
        }

        private float Closest(int count, float most)
        {
            for (var i = 0; i < count; i++)
            {
                // Ships do not push the camera.
                if (hits[i].rigidbody == null)
                    most = Mathf.Min(most, hits[i].distance);
            }
            return most;
        }
    }
}
