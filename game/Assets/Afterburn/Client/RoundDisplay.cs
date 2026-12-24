using System.Collections.Generic;
using System.Linq;
using Afterburn.Net;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// The score, the Hull and what to do now, at the left of the screen, and in the middle what has just happened.
    /// </summary>
    public sealed class RoundDisplay : MonoBehaviour
    {
        // In heights of a line of text.
        private const float Gap = 0.3f;
        private const float Margin = 0.6f;

        // Shares of the screen. The Ship is in the middle, and the row of arenas below the headline. In a window that
        // is higher than wide, there is no room between the two, but there is above the Ship.
        private const float WidestColumn = 0.36f;
        private const float HeadlineTop = 0.69f;
        private const float HeadlineTopWhenNarrow = 0.4f;

        private static readonly string[] TeamNames = { "Orange", "Bleu" };

        private string[] column;
        private string[] headline;
        private bool found;
        private float bottom;
        private DisplayTuning tuning;

        /// <summary>Call once per frame.</summary>
        /// <param name="round">Null shows nothing.</param>
        /// <param name="newBottom">Where the lines at the left end, as a share of the screen's height from the top.</param>
        public void Show(
            RoundView round, in ShipState own, int player, IReadOnlyList<int> teams, bool isHost, float newBottom,
            DisplayTuning newTuning)
        {
            (bottom, tuning) = (newBottom, newTuning);
            if (round == null)
            {
                column = null;
                return;
            }
            found = round.Found && round.Phase == RoundPhase.Hunt;
            column = new[] { DescribeGoal(round, player, teams), DescribeHull(own.Hull), DescribeScore(round.Score) }
                .Where(words => words != null).ToArray();
            headline = DescribeEvent(round, own, teams[player], isHost);
        }

        public static string DescribeScore(IReadOnlyList<int> score) => score.Count == 2
            ? $"{NameOf(0)} {score[0]} - {score[1]} {NameOf(1)}"
            : string.Join("   ", score.Select((won, team) => $"{NameOf(team)} {won}"));

        /// <summary>Rounded up, so it never shows 0 for a Ship that still flies.</summary>
        public static string DescribeHull(float hull) => $"Coque {Mathf.CeilToInt(hull * 100f)} %";

        /// <summary>Null when there is nothing to do but wait.</summary>
        public static string DescribeGoal(RoundView round, int player, IReadOnlyList<int> teams)
        {
            if (round.Phase != RoundPhase.Hunt)
                return null;
            if (!round.Found)
                return "Trouve la marchandise cachée";
            if (round.Carrier is not int carrier)
                return "Marchandise libre : prends-la !";
            if (carrier == player)
                return "Livre-la !   (B / R : lâcher)";
            return teams[carrier] == teams[player] ? "Protège le porteur" : "Rattrape le porteur !";
        }

        /// <summary>One or two lines, or none.</summary>
        public static string[] DescribeEvent(RoundView round, in ShipState own, int team, bool isHost)
        {
            var won = round.LastWinner == team;
            switch (round.Phase)
            {
                case RoundPhase.MatchOver:
                    return new[]
                    {
                        won ? "VICTOIRE !" : "DÉFAITE",
                        isHost ? "Revanche : B / R" : "L'hôte peut lancer la revanche",
                    };
                case RoundPhase.Delivered:
                    return new[]
                    {
                        won ? "Manche gagnée !" : "Manche perdue",
                        $"La suivante dans {Mathf.CeilToInt(round.PauseSecondsLeft)} s",
                    };
                default:
                    return own.Destroyed
                        ? new[] { $"Détruit ! Retour dans {Mathf.CeilToInt(own.ReturnSecondsLeft)} s" } : new string[0];
            }
        }

        /// <param name="bottom">Where the column ends, in pixels from the top.</param>
        /// <param name="found">Whether the first line of the column stands out in the colour of the Cargo.</param>
        public static ScreenDrawing Draw(
            Vector2 screen, IReadOnlyList<string> column, IReadOnlyList<string> headline, float bottom, bool found,
            DisplayTuning tuning)
        {
            var drawing = new ScreenDrawing();
            var fontSize = ScreenDrawing.LargestFontSize(tuning.ControlsTextHeight * screen.y,
                size => column.Max(words => WidthOf(words, size)) + Mathf.Round(Margin * size) <= WidestColumn * screen.x);
            var height = ScreenDrawing.HeightOfRow(fontSize);
            var step = height + Mathf.Round(Gap * fontSize);
            var top = Mathf.Round(bottom - column.Count * step);
            for (var i = 0; i < column.Count; i++)
            {
                var place = new Rect(Mathf.Round(Margin * fontSize), top + i * step, WidthOf(column[i], fontSize), height);
                var standsOut = i == 0 && found;
                drawing.AddLabel(place, column[i], fontSize, standsOut ? ScreenDrawing.Cargo : ScreenDrawing.Background,
                    standsOut ? ScreenDrawing.OnAccent : Color.white);
            }

            top = (screen.x < screen.y ? HeadlineTopWhenNarrow : HeadlineTop) * screen.y;
            foreach (var words in headline)
            {
                var (places, size) = ScreenDrawing.Row(
                    screen.x, Mathf.Round(Margin * fontSize), top, tuning.TextHeight * screen.y, words);
                drawing.AddLabel(places[0], words, size, false, ScreenDrawing.Background);
                top = places[0].yMax;
            }
            return drawing;
        }

        private static float WidthOf(string words, int fontSize) =>
            ScreenDrawing.WidthOf(words, fontSize) + 2f * Mathf.Round(Margin * fontSize);

        private static string NameOf(int team) => TeamNames[team % TeamNames.Length];

        private void OnGUI()
        {
            GUI.depth = ScreenDrawing.Depth;
            if (Event.current.type != EventType.Repaint || column == null)
                return;
            var screen = new Vector2(Screen.width, Screen.height);
            Draw(screen, column, headline, bottom * screen.y, found, tuning).Draw();
        }
    }
}
