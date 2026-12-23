using System;
using System.Collections.Generic;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// How each flight model is shown to the player. The texts are in French, for Al, and name the keys as
    /// they are marked on an AZERTY keyboard.
    /// </summary>
    public static class FlightModelLook
    {
        /// <summary>One line of the list of controls.</summary>
        public readonly struct Control
        {
            public readonly string Action;
            public readonly string Gamepad;
            public readonly string Keyboard;

            public Control(string action, string gamepad, string keyboard)
            {
                Action = action;
                Gamepad = gamepad;
                Keyboard = keyboard;
            }
        }

        private static readonly Control Turn = new Control("Tourner, lever le nez", "Stick droit", "Souris ou flèches");

        private static readonly Control[] AnyWay =
        {
            new Control("Avancer, reculer, côtés", "Stick gauche", "Z S Q D"),
            new Control("Monter / descendre", "RT / LT", "Espace / Maj"),
            Turn,
            new Control("Dash (où on se dirige)", "RB", "E"),
        };

        private static readonly Control[] Rocket =
        {
            new Control("Pousser / freiner", "RT / LT", "Z / S"),
            Turn,
            new Control("Rouler", "Stick gauche ← →", "Q / D"),
            new Control("Dash (stick gauche)", "RB", "E"),
        };

        private static readonly Control[] GripDrift =
        {
            new Control("Pousser", "RT", "Z"),
            new Control("Drift", "LT à moitié", "Maj"),
            new Control("Drift + frein", "LT à fond", "S"),
            Turn,
            new Control("Virer aussi", "Stick gauche ← →", "Q / D"),
            new Control("Dash (stick gauche)", "RB", "E"),
        };

        private static readonly Control[] Shared =
        {
            new Control("Moteurs ON / OFF", "LB", "A"),
            new Control("Changer de vol", "Croix ← →", "Tab ou clic"),
            new Control("Plafond de vitesse", "Croix ↑", "P ou clic"),
        };

        public static string Name(FlightModel model) => model switch
        {
            FlightModel.Hover => "Actuel",
            FlightModel.SixAxis => "Six-Axis",
            FlightModel.Rocket => "Rocket",
            FlightModel.GripDrift => "Grip + Drift",
            _ => throw new ArgumentOutOfRangeException(nameof(model)),
        };

        /// <summary>What to know before anything else.</summary>
        public static string Hint(FlightModel model) => model switch
        {
            FlightModel.Hover => "Vif : le vaisseau s'arrête dès qu'on lâche.",
            FlightModel.SixAxis => "Inertie : le vaisseau glisse et dérive.",
            FlightModel.Rocket => "Sans poussée, il tombe. Vise le haut pour monter.",
            FlightModel.GripDrift => "Le vaisseau suit son nez, sauf en drift.",
            _ => throw new ArgumentOutOfRangeException(nameof(model)),
        };

        public static IEnumerable<Control> Controls(FlightModel model)
        {
            foreach (var control in model switch
            {
                FlightModel.Rocket => Rocket,
                FlightModel.GripDrift => GripDrift,
                _ => AnyWay,
            })
                yield return control;
            foreach (var control in Shared)
                yield return control;
        }

        /// <summary>How far the visible Ship leans to the right, in degrees. Its real rotation is not affected.</summary>
        /// <param name="turnSpeed">To the right, in degrees per second.</param>
        /// <param name="strafeSpeed">To the right of the Ship.</param>
        public static float Lean(
            FlightModel model, float turnSpeed, float strafeSpeed, float speed, GameTuningData tuning)
        {
            var turn = turnSpeed / FlightModels.Of(model).TurnSpeed(speed, tuning).X;
            switch (model)
            {
                // It really rolls.
                case FlightModel.Rocket:
                    return 0f;
                // Sideways movement is a drift here, and must not hide the turn.
                case FlightModel.GripDrift:
                    return Mathf.Clamp(turn, -1f, 1f) * tuning.GripDrift.BankAngle;
                // Here a turn itself makes the Ship drift outwards, which must not cancel its lean into the turn.
                case FlightModel.SixAxis:
                    var strafe = strafeSpeed / tuning.SixAxis.SideSpeed * Mathf.Clamp01(1f - Mathf.Abs(turn));
                    return LimitLean(turn, strafe, tuning.Lean);
                default:
                    return LimitLean(turn, strafeSpeed / tuning.Flight.MaxSpeed, tuning.Lean);
            }
        }

        private static float LimitLean(float turn, float strafe, LeanTuning tuning)
        {
            var most = Mathf.Max(tuning.TurnAngle, tuning.StrafeAngle);
            return Mathf.Clamp(turn * tuning.TurnAngle + strafe * tuning.StrafeAngle, -most, most);
        }

        /// <summary>
        /// Where the camera looks: along the nose, except in GripDrift, where it also shows where a drift goes.
        /// </summary>
        public static Vector3 ViewDirection(FlightModel model, Vector3 nose, Vector3 velocity, CameraTuning tuning)
        {
            var speed = velocity.magnitude;
            if (model != FlightModel.GripDrift || speed == 0f)
                return nose;
            var travel = velocity / speed;
            // Moving backwards has no side to look to, so the view returns to the nose on the way there.
            var share = tuning.LookAtTravel * Mathf.Clamp01(speed / tuning.LookAtTravelSpeed)
                * Mathf.Clamp01(1f + Vector3.Dot(nose, travel));
            return Vector3.Slerp(nose, travel, share);
        }
    }
}
