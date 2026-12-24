using System;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// What one player asks of their Ship for one tick. Controllers, tests, the network and
    /// future bots all produce this, and nothing else steers a Ship.
    /// </summary>
    public readonly struct ShipInput : IEquatable<ShipInput>
    {
        public static readonly ShipInput None = default;

        /// <summary>X is right, Y is world up, Z is forward. Its length is at most 1.</summary>
        public readonly Vector3 Move;

        /// <summary>From -1 (left) to 1 (right).</summary>
        public readonly float Yaw;

        /// <summary>From -1 (nose down) to 1 (nose up).</summary>
        public readonly float Pitch;

        /// <summary>Cuts the Engines, or relights them. True only in the tick of the press, not while held.</summary>
        public readonly bool ToggleEngines;

        /// <summary>Like ToggleEngines, true only in the tick of the press.</summary>
        public readonly bool Dash;

        /// <summary>
        /// Asks for the next flight model on offer, for every player. True only in the tick of the press.
        /// </summary>
        public readonly bool NextModel;

        /// <summary>
        /// Asks for the previous flight model on offer, for every player. True only in the tick of the press.
        /// </summary>
        public readonly bool PreviousModel;

        /// <summary>
        /// Asks for this flight model, for every player, whichever is active. It wins over NextModel and
        /// PreviousModel. Set only in the tick of the press. A test may ask for one that is not on offer; the
        /// controls never do.
        /// </summary>
        public readonly FlightModel? ChosenModel;

        /// <summary>Asks to switch the speed limit, for every player. True only in the tick of the press.</summary>
        public readonly bool ToggleSpeedLimit;

        /// <summary>
        /// Starts a flip, in the flight model that has one. True only in the tick of the press.
        /// </summary>
        public readonly bool Flip;

        /// <summary>
        /// Lets go of the Cargo, for the Carrier in a match. True only in the tick of the press.
        /// </summary>
        public readonly bool DropCargo;

        /// <summary>Pushes the opponents nearby away, in a match. True only in the tick of the press.</summary>
        public readonly bool ForceField;

        /// <summary>Throws the hook at the opponent ahead, in a match. True only in the tick of the press.</summary>
        public readonly bool Grapple;

        /// <summary>
        /// Asks to fly with these settings from now on, for every player and every flight model. Null, as in most
        /// ticks, leaves them as they are.
        /// </summary>
        public readonly FlightSettings Settings;

        // The same devices as Move, untouched, for flight models that do not steer like Move.

        /// <summary>
        /// The movement keys, each axis from -1 to 1 and at full strength together: X is right, Y is up,
        /// Z is forward. A test or a bot that only gives a Move gives this as well.
        /// </summary>
        public readonly Vector3 Keys;

        /// <summary>The left stick: X is right, Y is forward, each from -1 to 1.</summary>
        public readonly Vector2 Stick;

        /// <summary>From 0 to 1.</summary>
        public readonly float RightTrigger;

        /// <summary>From 0 to 1.</summary>
        public readonly float LeftTrigger;

        /// <summary>
        /// The part of Yaw (X) and Pitch (Y) that a stick or keys hold, without the mouse. A test or a bot
        /// that only gives a Yaw and a Pitch gives this as well.
        /// </summary>
        public readonly Vector2 HeldTurn;

        /// <param name="keys">The same as <paramref name="move"/> by default.</param>
        /// <param name="heldTurn">The same as <paramref name="yaw"/> and <paramref name="pitch"/> by default.</param>
        public ShipInput(
            Vector3 move, float yaw = 0f, float pitch = 0f, bool toggleEngines = false, bool dash = false,
            bool nextModel = false, bool previousModel = false, bool toggleSpeedLimit = false,
            Vector3? keys = null, Vector2 stick = default, float rightTrigger = 0f, float leftTrigger = 0f,
            Vector2? heldTurn = null, FlightModel? chosenModel = null, FlightSettings settings = null,
            bool flip = false, bool dropCargo = false, bool forceField = false, bool grapple = false)
        {
            // Limiting each axis first keeps the length computable for any finite value.
            var safe = SafeAxes(move);
            Move = safe.LengthSquared() > 1f ? Vector3.Normalize(safe) : safe;
            Yaw = SafeAxis(yaw);
            Pitch = SafeAxis(pitch);
            ToggleEngines = toggleEngines;
            Dash = dash;
            NextModel = nextModel;
            PreviousModel = previousModel;
            ToggleSpeedLimit = toggleSpeedLimit;
            Settings = settings;
            Keys = SafeAxes(keys ?? move);
            Stick = new Vector2(SafeAxis(stick.X), SafeAxis(stick.Y));
            RightTrigger = MathF.Max(0f, SafeAxis(rightTrigger));
            LeftTrigger = MathF.Max(0f, SafeAxis(leftTrigger));
            var held = heldTurn ?? new Vector2(yaw, pitch);
            HeldTurn = new Vector2(SafeAxis(held.X), SafeAxis(held.Y));
            ChosenModel = chosenModel >= 0 && (int)chosenModel < FlightModels.All.Count ? chosenModel : null;
            Flip = flip;
            DropCargo = dropCargo;
            ForceField = forceField;
            Grapple = grapple;
        }

        /// <summary>For Rocket: the left stick or its keys to the side, whichever is pushed further.</summary>
        public float Roll => MathF.Abs(Stick.X) > MathF.Abs(Keys.X) ? Stick.X : Keys.X;

        /// <summary>
        /// Only the direction of the left stick or of its keys, whichever is pushed further, as a Move:
        /// X is right and Z is forward.
        /// </summary>
        public ShipInput StickSteering() => new ShipInput(
            Stick.LengthSquared() > Keys.X * Keys.X + Keys.Z * Keys.Z
                ? new Vector3(Stick.X, 0f, Stick.Y)
                : new Vector3(Keys.X, 0f, Keys.Z));

        /// <summary>The same steering with no button pressed, to repeat an input without repeating a press.</summary>
        public ShipInput WithoutPresses() => new ShipInput(
            Move, Yaw, Pitch, keys: Keys, stick: Stick, rightTrigger: RightTrigger, leftTrigger: LeftTrigger,
            heldTurn: HeldTurn);

        public bool Equals(ShipInput other) =>
            Move == other.Move && Yaw == other.Yaw && Pitch == other.Pitch
            && ToggleEngines == other.ToggleEngines && Dash == other.Dash
            && NextModel == other.NextModel && PreviousModel == other.PreviousModel
            && ToggleSpeedLimit == other.ToggleSpeedLimit && ChosenModel == other.ChosenModel && Flip == other.Flip
            && DropCargo == other.DropCargo && ForceField == other.ForceField && Grapple == other.Grapple
            && Keys == other.Keys && Stick == other.Stick
            && RightTrigger == other.RightTrigger && LeftTrigger == other.LeftTrigger
            && HeldTurn == other.HeldTurn && Equals(Settings, other.Settings);

        public override bool Equals(object obj) => obj is ShipInput other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(
            Move, Yaw, Pitch, HashCode.Combine(ToggleEngines, Dash, NextModel, PreviousModel, ToggleSpeedLimit),
            Keys, Stick, HeldTurn, HashCode.Combine(
                RightTrigger, LeftTrigger, ChosenModel, Settings, Flip, DropCargo, ForceField, Grapple));

        private static Vector3 SafeAxes(Vector3 value) =>
            new Vector3(SafeAxis(value.X), SafeAxis(value.Y), SafeAxis(value.Z));

        private static float SafeAxis(float value) => float.IsFinite(value) ? Math.Clamp(value, -1f, 1f) : 0f;
    }
}
