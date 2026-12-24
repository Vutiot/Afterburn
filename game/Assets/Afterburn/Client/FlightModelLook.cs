using System;
using System.Collections.Generic;
using System.Linq;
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
        // In degrees. Closer to straight up or down, a small movement would turn the view round.
        private const float SteepestView = 80f;

        /// <summary>One line of the list of controls.</summary>
        public readonly struct Control
        {
            public readonly string Action;
            public readonly string Gamepad;
            public readonly string Keyboard;

            /// <summary>One for each column of the list.</summary>
            public string[] Texts => new[] { Action, Gamepad, Keyboard };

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
            new Control("Flip 360° (stick gauche)", "A", "F"),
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
            new Control("Changer de mode", "Croix ← →", "Tab, ou Échap + clic"),
            new Control("Plafond de vitesse", "Croix ↑", "P, ou Échap + clic"),
            new Control("Commandes ON / OFF", "Croix ↓", "H"),
            new Control("Affichage ON / OFF", "-", "I"),
        };

        /// <summary>The keys to know while the list of controls is hidden.</summary>
        public const string Reminder = "Tab / croix ← → : mode     H / croix ↓ : commandes";

        /// <summary>To know as well while the mouse steers, because it cannot click then.</summary>
        public const string FreeMouseReminder = "Échap : libérer la souris";

        /// <summary>For a moment after the player hid the menu: how to bring it back.</summary>
        public const string MenuHidden = "Affichage OFF (I)";

        /// <summary>Explains the colour of the controls that DiffersFromHover finds.</summary>
        public const string DifferenceNote = "Différent d'Actuel";

        public static string Name(FlightModel model) => model switch
        {
            FlightModel.Hover => "Actuel",
            FlightModel.SixAxis => "Six-Axis",
            FlightModel.Rocket => "Rocket",
            FlightModel.GripDrift => "Grip + Drift",
            _ => throw new ArgumentOutOfRangeException(nameof(model)),
        };

        public static string TabName(FlightModel model) => $"{Number(model)} {Name(model)}";

        public static string Title(FlightModel model) =>
            $"MODE {Number(model)} : {Name(model).ToUpperInvariant()}";

        /// <summary>How the Ship flies, in a few words. What to know before anything else.</summary>
        public static string Subtitle(FlightModel model) => model switch
        {
            FlightModel.Hover => "Vif : il s'arrête dès qu'on lâche",
            FlightModel.SixAxis => "Inertie : il glisse et dérive",
            FlightModel.Rocket => "Boucles, tonneaux et flip (manette A, clavier F)",
            FlightModel.GripDrift => "Il suit son nez, drift avec LT / Maj",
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

        /// <summary>Whether a player who knows Hover, the game's own model, has to learn this control.</summary>
        public static bool DiffersFromHover(Control control) => !Controls(FlightModel.Hover).Contains(control);

        /// <summary>How far the visible Ship leans to the right, in degrees. Its real rotation is not affected.</summary>
        /// <param name="turnSpeed">To the right, in degrees per second.</param>
        /// <param name="strafeSpeed">To the right of the Ship.</param>
        public static float Lean(
            FlightModel model, float turnSpeed, float strafeSpeed, float speed, GameTuningData tuning)
        {
            var fullTurn = FlightModels.Of(model).TurnSpeed(speed, tuning).X;
            var turn = fullTurn > 0f ? turnSpeed / fullTurn : 0f;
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

        /// <summary>
        /// The one Al knows it by. It stays the same when a model is no longer offered, so there may be gaps.
        /// </summary>
        private static int Number(FlightModel model) => (int)model + 1;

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
            if (model != FlightModel.GripDrift)
                return nose;

            // Side and height apart: the shortest way between two steep directions would lead over the top,
            // and turn the picture over. Moving backwards has no side to look to, so the view returns to the
            // nose on the way there. A fall has hardly any side, so there only its height counts.
            var aside = Mathf.DeltaAngle(Yaw(nose), Yaw(velocity));
            var yaw = Yaw(nose) + aside * tuning.LookAtTravel
                * Mathf.Clamp01(Level(velocity) / tuning.LookAtTravelSpeed)
                * Mathf.Clamp01(1f + Mathf.Cos(aside * Mathf.Deg2Rad));
            var pitch = Mathf.Lerp(Pitch(nose), Pitch(velocity), tuning.LookAtTravel
                * Mathf.Clamp01(velocity.magnitude / tuning.LookAtTravelSpeed)
                * Mathf.Clamp01(1f + Vector3.Dot(nose, velocity.normalized)));
            return Quaternion.Euler(-Mathf.Clamp(pitch, -SteepestView, SteepestView), yaw, 0f) * Vector3.forward;
        }

        private static float Yaw(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

        private static float Pitch(Vector3 direction) => Mathf.Atan2(direction.y, Level(direction)) * Mathf.Rad2Deg;

        /// <summary>The length without its height.</summary>
        private static float Level(Vector3 direction) => new Vector2(direction.x, direction.z).magnitude;
    }
}
