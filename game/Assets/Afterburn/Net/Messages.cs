using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Afterburn.Rules;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Net
{
    /// <summary>
    /// What a joining PC tells the host, many times per second and unreliably. It repeats every input that the host
    /// has not confirmed, so a lost message loses nothing. It holds what steers a Ship and nothing else: only the
    /// host chooses the flight model, the speed limit and the settings of the match.
    /// </summary>
    public sealed class InputMessage
    {
        /// <summary>More would not fit in one packet. It is almost a third of a second.</summary>
        public const int MostInputs = 35;

        /// <summary>Nobody presses more than this while the network pauses.</summary>
        public const int MostOlder = 4;

        private const float AxisSteps = short.MaxValue;

        /// <summary>Messages of an earlier match mean nothing in this one.</summary>
        public int Match;

        /// <summary>
        /// Inputs from before First that hold a press, with their numbers. After a long pause of the network their
        /// steering does not matter any more, but every press does.
        /// </summary>
        public IReadOnlyList<(long number, ShipInput input)> Older = Array.Empty<(long, ShipInput)>();

        /// <summary>The number of the first input. The first one of a match is 1.</summary>
        public long First;

        /// <summary>The tick of the game that the player saw.</summary>
        public long ShownTick;
        public IReadOnlyList<ShipInput> Inputs = Array.Empty<ShipInput>();

        public byte[] Write() => Packet.Write(writer =>
        {
            writer.Write(Match);
            writer.Write(First);
            writer.Write(ShownTick);
            writer.Write((byte)Older.Count);
            foreach (var (number, input) in Older)
            {
                writer.Write(number);
                Write(writer, input);
            }
            writer.Write((byte)Inputs.Count);
            foreach (var input in Inputs)
                Write(writer, input);
        });

        /// <summary>Null for anything that is not such a message.</summary>
        public static InputMessage Read(byte[] packet) => Packet.Read(packet, reader =>
        {
            var message = new InputMessage
            {
                Match = reader.ReadInt32(),
                First = reader.ReadInt64(),
                ShownTick = reader.ReadInt64(),
            };
            var older = new (long, ShipInput)[reader.ReadByte()];
            if (older.Length > MostOlder)
                throw new InvalidDataException();
            for (var i = 0; i < older.Length; i++)
                older[i] = (reader.ReadInt64(), ReadInput(reader));
            message.Older = older;
            var inputs = new ShipInput[reader.ReadByte()];
            if (inputs.Length > MostInputs || message.First < 1)
                throw new InvalidDataException();
            for (var i = 0; i < inputs.Length; i++)
                inputs[i] = ReadInput(reader);
            message.Inputs = inputs;
            return message;
        });

        private static void Write(BinaryWriter writer, in ShipInput input)
        {
            writer.Write((byte)((input.ToggleEngines ? 1 : 0) | (input.Dash ? 2 : 0) | (input.Flip ? 4 : 0)
                | (input.DropCargo ? 8 : 0) | (input.ForceField ? 16 : 0) | (input.Grapple ? 32 : 0)));
            WriteAxes(writer, input.Move);
            WriteAxis(writer, input.Yaw);
            WriteAxis(writer, input.Pitch);
            WriteAxes(writer, input.Keys);
            WriteAxis(writer, input.Stick.X);
            WriteAxis(writer, input.Stick.Y);
            WriteAxis(writer, input.RightTrigger);
            WriteAxis(writer, input.LeftTrigger);
            WriteAxis(writer, input.HeldTurn.X);
            WriteAxis(writer, input.HeldTurn.Y);
        }

        private static ShipInput ReadInput(BinaryReader reader)
        {
            var presses = reader.ReadByte();
            var move = ReadAxes(reader);
            var yaw = ReadAxis(reader);
            var pitch = ReadAxis(reader);
            var keys = ReadAxes(reader);
            var stick = new Numerics.Vector2(ReadAxis(reader), ReadAxis(reader));
            var rightTrigger = ReadAxis(reader);
            var leftTrigger = ReadAxis(reader);
            var heldTurn = new Numerics.Vector2(ReadAxis(reader), ReadAxis(reader));
            // ShipInput limits every axis itself, whatever another PC sends.
            return new ShipInput(
                move, yaw, pitch, toggleEngines: (presses & 1) != 0, dash: (presses & 2) != 0, keys: keys,
                stick: stick, rightTrigger: rightTrigger, leftTrigger: leftTrigger, heldTurn: heldTurn,
                flip: (presses & 4) != 0, dropCargo: (presses & 8) != 0, forceField: (presses & 16) != 0,
                grapple: (presses & 32) != 0);
        }

        private static void WriteAxes(BinaryWriter writer, Numerics.Vector3 axes)
        {
            WriteAxis(writer, axes.X);
            WriteAxis(writer, axes.Y);
            WriteAxis(writer, axes.Z);
        }

        private static Numerics.Vector3 ReadAxes(BinaryReader reader) =>
            new Numerics.Vector3(ReadAxis(reader), ReadAxis(reader), ReadAxis(reader));

        private static void WriteAxis(BinaryWriter writer, float value) =>
            writer.Write((short)MathF.Round(value * AxisSteps));

        private static float ReadAxis(BinaryReader reader) => reader.ReadInt16() / AxisSteps;
    }

    /// <summary>
    /// The whole game at one tick, as every player may see it. The host sends it many times per second and
    /// unreliably: each one stands on its own, so a lost one does not matter.
    /// </summary>
    public sealed class Snapshot
    {
        private const byte Nobody = byte.MaxValue;

        public int Match;
        public long Tick;
        public FlightModel Model;
        public bool SpeedLimitOn;

        /// <summary>What the host adjusted and the game really uses.</summary>
        public FlightSettings Settings = FlightSettings.None;

        /// <summary>One per player, in the order of their IDs.</summary>
        public ShipState[] Ships = Array.Empty<ShipState>();

        /// <summary>For each player, the number of their newest input that the host has.</summary>
        public long[] NewestInputs = Array.Empty<long>();

        /// <summary>The Cargo and the score. Null in a free flight.</summary>
        public RoundView Round;

        public byte[] Write() => Packet.Write(writer =>
        {
            writer.Write(Match);
            writer.Write(Tick);
            writer.Write((byte)Model);
            writer.Write(SpeedLimitOn);
            Write(writer, Settings);
            writer.Write((byte)Ships.Length);
            for (var player = 0; player < Ships.Length; player++)
            {
                writer.Write(NewestInputs[player]);
                Write(writer, Ships[player]);
            }
            writer.Write(Round != null);
            if (Round != null)
                Write(writer, Round);
        });

        /// <summary>Null for anything that is not a snapshot.</summary>
        public static Snapshot Read(byte[] packet) => Packet.Read(packet, reader =>
        {
            var snapshot = new Snapshot
            {
                Match = reader.ReadInt32(),
                Tick = reader.ReadInt64(),
                Model = (FlightModel)reader.ReadByte(),
                SpeedLimitOn = reader.ReadBoolean(),
                Settings = ReadSettings(reader),
            };
            if ((int)snapshot.Model >= FlightModels.All.Count)
                throw new InvalidDataException();
            var players = reader.ReadByte();
            snapshot.Ships = new ShipState[players];
            snapshot.NewestInputs = new long[players];
            for (var player = 0; player < players; player++)
            {
                snapshot.NewestInputs[player] = reader.ReadInt64();
                snapshot.Ships[player] = ReadShip(reader, players);
            }
            if (reader.ReadBoolean())
                snapshot.Round = ReadRound(reader, players);
            return snapshot;
        });

        /// <summary>Only those that the host touched, because most of them are the originals.</summary>
        private static void Write(BinaryWriter writer, FlightSettings settings)
        {
            var touched = 0ul;
            var values = new List<float>();
            var place = 0;
            foreach (var (model, setting) in AllSettings())
            {
                if (settings.Of(model, setting) is float value)
                {
                    touched |= 1ul << place;
                    values.Add(value);
                }
                place++;
            }
            writer.Write(touched);
            foreach (var value in values)
                writer.Write(value);
        }

        private static FlightSettings ReadSettings(BinaryReader reader)
        {
            var touched = reader.ReadUInt64();
            var settings = FlightSettings.None;
            var place = 0;
            foreach (var (model, setting) in AllSettings())
            {
                if ((touched >> place++ & 1) != 0)
                    settings = settings.With(model, setting, reader.ReadSingle());
            }
            return settings;
        }

        private static IEnumerable<(FlightModel model, FlightSetting setting)> AllSettings()
        {
            for (var model = 0; model < FlightModels.All.Count; model++)
            {
                foreach (var setting in FlightSliders.All)
                    yield return ((FlightModel)model, setting);
            }
        }

        private static void Write(BinaryWriter writer, in ShipState ship)
        {
            Write(writer, ship.Position);
            writer.Write(ship.Rotation.x);
            writer.Write(ship.Rotation.y);
            writer.Write(ship.Rotation.z);
            writer.Write(ship.Rotation.w);
            Write(writer, ship.Velocity);
            Write(writer, ship.AngularVelocity);
            writer.Write((byte)((ship.EnginesOn ? 1 : 0) | (ship.Drifting ? 2 : 0) | (ship.Supersonic ? 4 : 0)
                | (ship.Flipping ? 8 : 0)));
            writer.Write(ship.Thrust);
            writer.Write(ship.DashSecondsLeft);
            writer.Write(ship.ForceFieldSecondsLeft);
            writer.Write(ship.GrappleSecondsLeft);
            WriteId(writer, ship.Held);
            writer.Write(ship.Hull);
            writer.Write(ship.ReturnSecondsLeft);
            writer.Write(ship.Returns);
        }

        private static ShipState ReadShip(BinaryReader reader, int players)
        {
            var ship = new ShipState
            {
                Position = ReadVector(reader),
                Rotation = new Quaternion(ReadFinite(reader), ReadFinite(reader), ReadFinite(reader), ReadFinite(reader)),
                Velocity = ReadVector(reader),
                AngularVelocity = ReadVector(reader),
            };
            var signs = reader.ReadByte();
            ship.EnginesOn = (signs & 1) != 0;
            ship.Drifting = (signs & 2) != 0;
            ship.Supersonic = (signs & 4) != 0;
            ship.Flipping = (signs & 8) != 0;
            ship.Thrust = ReadFinite(reader);
            ship.DashSecondsLeft = ReadFinite(reader);
            ship.ForceFieldSecondsLeft = ReadFinite(reader);
            ship.GrappleSecondsLeft = ReadFinite(reader);
            ship.Held = ReadId(reader, players);
            ship.Hull = ReadFinite(reader);
            ship.ReturnSecondsLeft = ReadFinite(reader);
            ship.Returns = reader.ReadByte();
            return ship;
        }

        private static void Write(BinaryWriter writer, RoundView round)
        {
            writer.Write((byte)round.Phase);
            writer.Write(round.Found);
            WriteId(writer, round.Carrier);
            Write(writer, round.Cargo);
            Write(writer, round.PointB);
            writer.Write((byte)round.Score.Length);
            foreach (var won in round.Score)
                writer.Write((byte)won);
            WriteId(writer, round.LastWinner);
            writer.Write(round.PauseSecondsLeft);
        }

        private static RoundView ReadRound(BinaryReader reader, int players)
        {
            var round = new RoundView
            {
                Phase = (RoundPhase)reader.ReadByte(),
                Found = reader.ReadBoolean(),
                Carrier = ReadId(reader, players),
                Cargo = ReadVector(reader),
                PointB = ReadVector(reader),
                Score = reader.ReadBytes(reader.ReadByte()).Select(won => (int)won).ToArray(),
            };
            round.LastWinner = ReadId(reader, round.Score.Length);
            round.PauseSecondsLeft = ReadFinite(reader);
            if (round.Phase > RoundPhase.MatchOver)
                throw new InvalidDataException();
            return round;
        }

        /// <summary>Of a player or a team.</summary>
        private static void WriteId(BinaryWriter writer, int? id) => writer.Write((byte)(id ?? Nobody));

        private static int? ReadId(BinaryReader reader, int count)
        {
            var id = reader.ReadByte();
            return id == Nobody ? null : id < count ? id : throw new InvalidDataException();
        }

        private static void Write(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x);
            writer.Write(value.y);
            writer.Write(value.z);
        }

        private static Vector3 ReadVector(BinaryReader reader) =>
            new Vector3(ReadFinite(reader), ReadFinite(reader), ReadFinite(reader));

        private static float ReadFinite(BinaryReader reader)
        {
            var value = reader.ReadSingle();
            return float.IsFinite(value) ? value : throw new InvalidDataException();
        }
    }

    /// <summary>How a match begins. The host sends it once to every other player, reliably.</summary>
    public sealed class MatchSetup
    {
        // A PC that got more than this from another one would do nothing else any more.
        private const int MostTicksPerSecond = 1000;
        private const float LargestText = 0.2f;

        /// <summary>Different for every match of a session.</summary>
        public int Match;

        /// <summary>The ID of the player who gets this message. The host is always 0.</summary>
        public int Player;

        /// <summary>The team of each player.</summary>
        public int[] Teams = Array.Empty<int>();

        /// <summary>The scene to fly in.</summary>
        public string Arena = "";

        /// <summary>The host's own values apply to the match, whatever the other PC has.</summary>
        public GameTuningData Tuning = new GameTuningData();

        public byte[] Write() => Packet.Write(writer =>
        {
            writer.Write(Match);
            writer.Write((byte)Player);
            writer.Write((byte)Teams.Length);
            foreach (var team in Teams)
                writer.Write((byte)team);
            writer.Write(Arena);
            writer.Write(JsonUtility.ToJson(Tuning));
        });

        /// <summary>Null for anything that is not a setup, or one that would break the game.</summary>
        public static MatchSetup Read(byte[] packet) => Packet.Read(packet, reader =>
        {
            var setup = new MatchSetup { Match = reader.ReadInt32(), Player = reader.ReadByte() };
            setup.Teams = new int[reader.ReadByte()];
            for (var player = 0; player < setup.Teams.Length; player++)
                setup.Teams[player] = reader.ReadByte();
            setup.Arena = reader.ReadString();
            JsonUtility.FromJsonOverwrite(reader.ReadString(), setup.Tuning);
            if (setup.Player >= setup.Teams.Length || setup.Tuning.FindProblem() != null
                || setup.Tuning.TicksPerSecond > MostTicksPerSecond
                || !IsTextHeight(setup.Tuning.Display.TextHeight)
                || !IsTextHeight(setup.Tuning.Display.ControlsTextHeight))
                throw new InvalidDataException();
            return setup;
        });

        private static bool IsTextHeight(float height) => height > 0f && height <= LargestText;
    }

    internal static class Packet
    {
        public static byte[] Write(Action<BinaryWriter> write)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            write(writer);
            writer.Flush();
            return stream.ToArray();
        }

        /// <summary>Anything on the network can send anything, and none of it may stop the game.</summary>
        public static T Read<T>(byte[] packet, Func<BinaryReader, T> read) where T : class
        {
            using var stream = new MemoryStream(packet);
            using var reader = new BinaryReader(stream);
            try
            {
                var message = read(reader);
                return stream.Position == stream.Length ? message : null;
            }
            catch (Exception problem) when (problem is IOException || problem is InvalidDataException
                || problem is ArgumentException || problem is FormatException)
            {
                return null;
            }
        }
    }
}
