using System.Collections.Generic;
using System.Linq;
using Afterburn.Net;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// Where everything of the MultiplayerPanel is, for one size of the screen. All places are in pixels from the
    /// top left.
    /// </summary>
    public sealed class MultiplayerLayout
    {
        public const string Title = "JOUER À PLUSIEURS";
        public const string Invitation = "J / Start : jouer à plusieurs";
        public const string HostButton = "Héberger   (Y / clic)";
        public const string JoinButton = "Rejoindre   (X / Entrée / clic)";
        public const string CancelButton = "Annuler   (Y / Entrée / clic)";
        public const string LeaveButton = "Quitter la partie   (Y / Entrée / clic)";
        public const string ModeButton = "Mode";
        public const string CloseButton = "Fermer ce menu   (J / Start / Échap / clic)";

        // In heights of a line of text.
        private const float LineHeight = 1.5f;
        private const float Margin = 0.6f;

        // Above the state of the Ship, the row of arenas, and the button for the settings in a narrow window.
        private const float LowestLabel = 0.78f;

        // At most this share of the width of the screen, so that a wide window keeps the Ship free.
        private const float WidestPanel = 0.96f;

        // A finger needs larger rows than a mouse.
        private const float PhoneScale = 1.5f;

        private readonly List<Rect> buttons = new List<Rect>();

        /// <param name="address">What the player typed.</param>
        /// <param name="ownAddress">Of this PC, or null without a network.</param>
        /// <param name="hidesLabel">Unless the panel is open or the label says something important.</param>
        /// <param name="phone">Whether the player touches the panel, and has no keyboard to type on.</param>
        public MultiplayerLayout(
            Vector2 screen, DisplayTuning display, bool open, SessionState state, bool isHost, SessionEnd? problem,
            string address, string ownAddress, bool hidesLabel = false, GameMode mode = null,
            bool phone = false)
        {
            var wantedSize = display.ControlsTextHeight * screen.y * (phone ? PhoneScale : 1f);
            mode ??= GameMode.Duel;
            var (label, standsOut) = Describe(state, isHost, problem, ownAddress, mode);
            var lines = Lines(state, isHost, address, ownAddress, phone);
            var names = ButtonNames(state, mode);
            var fontSize = ScreenDrawing.LargestFontSize(wantedSize, size => Width(size) <= WidestPanel * screen.x);

            var edge = Pixels(Margin);
            var line = Pixels(LineHeight);
            var lowest = Mathf.Floor(LowestLabel * screen.y);
            Label = new Rect(edge, lowest - line, ScreenDrawing.WidthOf(label, fontSize) + 2f * edge, line);
            ShowsLabel = open || standsOut || !hidesLabel;
            if (ShowsLabel)
                Drawing.AddLabel(Label, label, fontSize, standsOut, ScreenDrawing.Background);
            if (!open)
                return;

            var height = (1 + lines.Length + names.Length) * line + (names.Length + 1) * edge;
            Panel = new Rect(edge, Label.yMin - edge - height, Width(fontSize) - 2f * edge, height);
            Drawing.AddBox(Panel, ScreenDrawing.Background);
            var place = new Rect(Panel.x, Panel.y, Panel.width, line);
            Drawing.AddLabel(place, Title, fontSize, ScreenDrawing.Accent, ScreenDrawing.OnAccent);
            foreach (var words in lines)
            {
                place.y += line;
                if (state == SessionState.Off && words == lines.Last())
                {
                    AddressField = new Rect(place.x + edge / 2f, place.y, place.width - edge, line);
                    Drawing.AddBox(AddressField, ScreenDrawing.ButtonColor);
                }
                Drawing.AddText(new Rect(place.x + edge, place.y, place.width - 2f * edge, line), words, fontSize,
                    Color.white, TextAnchor.MiddleLeft);
            }
            place = new Rect(Panel.x + edge, place.yMax + edge, Panel.width - 2f * edge, line);
            foreach (var name in names)
            {
                buttons.Add(place);
                Drawing.AddLabel(place, name, fontSize, false, ScreenDrawing.ButtonColor);
                place.y += line + edge;
            }

            float Pixels(float heights) => Mathf.Round(heights * fontSize);

            float Width(int size) => 4f * Mathf.Round(Margin * size)
                + lines.Concat(names).Append(Title).Append(label).Max(words => ScreenDrawing.WidthOf(words, size));
        }

        public ScreenDrawing Drawing { get; } = new ScreenDrawing();

        /// <summary>Its place, also while it is hidden. A click on it opens and closes the panel.</summary>
        public Rect Label { get; }

        public bool ShowsLabel { get; }

        /// <summary>Empty while it is closed.</summary>
        public Rect Panel { get; }

        /// <summary>Where the player reads and changes the address of the host. Empty when there is nothing to type.</summary>
        public Rect AddressField { get; }

        /// <summary>From top to bottom. The last one closes the panel, and the one before is what Enter does.</summary>
        public IReadOnlyList<Rect> Buttons => buttons;

        /// <summary>What the player reads about the end of a session.</summary>
        public static string Explain(SessionEnd problem) => problem switch
        {
            SessionEnd.OtherLeft => "Un joueur est parti",
            SessionEnd.HostNotFound => "Aucune partie trouvée à cette adresse",
            SessionEnd.MatchIsFull => "La partie est déjà complète",
            SessionEnd.OtherVersion => "L'autre PC a une autre version du jeu",
            SessionEnd.CannotHost => "Impossible d'héberger sur ce PC",
            _ => "Cette version n'a pas l'arène de la partie",
        };

        private static (string words, bool standsOut) Describe(
            SessionState state, bool isHost, SessionEnd? problem, string ownAddress, GameMode mode) => state switch
        {
            SessionState.Waiting => ($"En attente de joueurs ({mode.Name}) sur {ownAddress ?? "ce PC"}", true),
            SessionState.Joining => ("Connexion à la partie...", true),
            SessionState.Playing => (isHost ? "En partie : tu héberges   J / Start" : "En partie : invité   J / Start", false),
            _ => problem is SessionEnd known ? ($"{Explain(known)}   J / Start", true) : (Invitation, false),
        };

        private static string[] Lines(
            SessionState state, bool isHost, string address, string ownAddress, bool phone) => state switch
        {
            SessionState.Off => new[]
            {
                "Tous les PC sont sur le même réseau.", $"Adresse de ce PC : {ownAddress ?? "aucun réseau"}",
                $"Adresse de l'hôte ({(phone ? "touche ici" : "tape-la")}) : {address}_",
            },
            SessionState.Waiting => new[] { $"Les autres joueurs tapent cette adresse : {ownAddress ?? "aucun réseau"}" },
            SessionState.Playing when !isHost => new[] { "L'hôte choisit l'arène, le mode et les réglages." },
            _ => new string[0],
        };

        /// <summary>Where the button that changes the mode is among the buttons of a session that has not begun.</summary>
        public const int ModeIndex = 2;

        private static string[] ButtonNames(SessionState state, GameMode mode) => state switch
        {
            SessionState.Off => new[]
            {
                HostButton, JoinButton, $"{ModeButton} : {mode.Name} ({mode.Players} joueurs)   (M / clic)", CloseButton,
            },
            SessionState.Playing => new[] { LeaveButton, CloseButton },
            _ => new[] { CancelButton, CloseButton },
        };
    }
}
