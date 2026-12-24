using System;
using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// Everything FlightComparison shows, for one size of the screen. What is drawn and what a click finds
    /// both come from here, so they cannot differ. All places are in pixels from the top left.
    /// </summary>
    public sealed class FlightComparisonLayout
    {
        // In heights of a line of text.
        private const float Gap = 0.25f;
        private const float ActiveTabExtraHeight = 0.3f;
        private const float LineHeight = 1.15f;
        private const float SubtitleHeight = 1.4f;
        private const float Margin = 0.5f;
        private const float ColumnGap = 1f;
        private const float TitleSize = 1.6f;

        /// <summary>
        /// How far down the list of controls may reach, as a share of the screen's height. Further down is the
        /// Ship: a level one starts at 0.52.
        /// </summary>
        private const float LowestControls = 0.515f;

        private static readonly Color HighlightColor =
            new Color(ScreenDrawing.Accent.r, ScreenDrawing.Accent.g, ScreenDrawing.Accent.b, 0.18f);
        private static readonly Color ReminderColor = new Color(0.8f, 0.8f, 0.8f);

        private readonly DisplayTuning display;
        private readonly Rect[] modelTabs;
        private readonly int speedText;
        private (float now, float highest) shownSpeed;

        /// <param name="model">One of FlightModels.Offered, because its tab stands out.</param>
        /// <param name="speedLimit">0 for a tuning without one.</param>
        /// <param name="mouseCaptured">Whether to tell how to free the mouse.</param>
        /// <param name="hidesMenu">Whether to leave out everything but the speed and the list of controls.</param>
        /// <param name="notice">What to say in the place of the tabs while they are hidden, or null.</param>
        public FlightComparisonLayout(
            Vector2 screen, DisplayTuning display, FlightModel model, bool speedLimitOn, float speedLimit,
            bool showsControls, bool mouseCaptured, bool hidesMenu = false, string notice = null)
        {
            Screen = screen;
            this.display = display;
            var unit = display.TextHeight * screen.y;
            var edge = 2f * Gap * unit;

            var names = FlightModels.Offered.Select(FlightModelLook.TabName).ToArray();
            var active = FlightModels.PlaceOf(model);
            int fontSize;
            (modelTabs, fontSize) = ScreenDrawing.Row(screen.x, edge, edge, unit, names);
            // The active tab is also taller, so it does not take its colour to see which one it is.
            modelTabs[active].height += Mathf.Round(ActiveTabExtraHeight * fontSize);
            // The speed is at the same height without them, so that it never jumps.
            var top = modelTabs[active].yMax + Gap * unit;
            if (hidesMenu)
                modelTabs = Array.Empty<Rect>();
            for (var i = 0; i < modelTabs.Length; i++)
                Drawing.AddLabel(modelTabs[i], names[i], fontSize, i == active, ScreenDrawing.ButtonColor);
            if (hidesMenu && notice != null)
            {
                var (row, size) = ScreenDrawing.Row(screen.x, edge, edge, unit, notice);
                Drawing.AddLabel(row[0], notice, size, true, ScreenDrawing.Background);
            }

            var longest = new List<string> { FlightComparison.DescribeSpeed(888f, 888f) };
            if (!hidesMenu)
                longest.Add(FlightComparison.DescribeSpeedLimit(false, speedLimit));
            var (places, smallFontSize) = ScreenDrawing.Row(
                screen.x, edge, top, display.ControlsTextHeight * screen.y, longest.ToArray());
            Speed = places[0];
            speedText = Drawing.Texts.Count;
            Drawing.AddLabel(Speed, FlightComparison.DescribeSpeed(0f, 0f), smallFontSize, false, ScreenDrawing.Background);
            if (!hidesMenu)
            {
                SpeedLimitButton = places[1];
                Drawing.AddLabel(SpeedLimitButton, FlightComparison.DescribeSpeedLimit(speedLimitOn, speedLimit),
                    smallFontSize, speedLimit > 0f && !speedLimitOn, ScreenDrawing.ButtonColor);
            }

            var below = Mathf.Round(Speed.yMax + Gap * unit);
            Panel = showsControls ? AddControls(model, below, edge)
                : hidesMenu ? Centred(below, 0f, 0f) : AddSummary(model, below, edge, mouseCaptured);
        }

        public Vector2 Screen { get; }

        public ScreenDrawing Drawing { get; } = new ScreenDrawing();

        /// <summary>One for each of FlightModels.Offered, or none while the menu is hidden.</summary>
        public IReadOnlyList<Rect> ModelTabs => modelTabs;

        public Rect Speed { get; }

        /// <summary>Empty while the menu is hidden.</summary>
        public Rect SpeedLimitButton { get; }

        /// <summary>
        /// The list of controls, or the few words that take its place when it is hidden. Empty without either.
        /// </summary>
        public Rect Panel { get; }

        /// <summary>The speed changes all the time, so it does not take a new layout.</summary>
        public void ShowSpeed(float speed, float highestSpeed)
        {
            var speeds = (Mathf.Round(speed), Mathf.Round(highestSpeed));
            if (speeds.Equals(shownSpeed))
                return;
            shownSpeed = speeds;
            Drawing.ChangeWords(speedText, FlightComparison.DescribeSpeed(shownSpeed.now, shownSpeed.highest));
        }

        /// <summary>How the flight model flies, and the keys to change it, list the controls and free the mouse.</summary>
        private Rect AddSummary(FlightModel model, float top, float edge, bool mouseCaptured)
        {
            var lines = new List<string> { FlightModelLook.Subtitle(model), FlightModelLook.Reminder };
            if (mouseCaptured)
                lines.Add(FlightModelLook.FreeMouseReminder);
            var fontSize = ScreenDrawing.LargestFontSize(
                display.ControlsTextHeight * Screen.y, size => Width(size) <= Screen.x - 2f * edge);
            var line = Mathf.Round(LineHeight * fontSize);
            var padding = Mathf.Round(Margin * fontSize / 2f);
            var panel = Centred(top, Width(fontSize), lines.Count * line + 2f * padding);
            Drawing.AddBox(panel, ScreenDrawing.Background);
            for (var i = 0; i < lines.Count; i++)
            {
                var place = new Rect(panel.x, top + padding + i * line, panel.width, line);
                Drawing.AddText(place, lines[i], fontSize, i == 0 ? Color.white : ReminderColor);
            }
            return panel;

            float Width(int size) => lines.Max(text => ScreenDrawing.WidthOf(text, size)) + 2f * Mathf.Round(Margin * size);
        }

        /// <summary>
        /// The name of the flight model, how it flies, and its controls. Those that are not the same as in
        /// Hover stand out.
        /// </summary>
        private Rect AddControls(FlightModel model, float top, float edge)
        {
            var title = FlightModelLook.Title(model);
            var subtitle = FlightModelLook.Subtitle(model);
            var controls = FlightModelLook.Controls(model).ToArray();
            var anyDiffers = controls.Any(FlightModelLook.DiffersFromHover);
            var lines = new List<FlightModelLook.Control>
            {
                new FlightModelLook.Control(anyDiffers ? FlightModelLook.DifferenceNote : "", "MANETTE", "CLAVIER"),
            };
            lines.AddRange(controls);

            var fontSize = ScreenDrawing.LargestFontSize(display.ControlsTextHeight * Screen.y, size =>
                Width(size) <= Screen.x - 2f * edge && top + Height(size) <= LowestControls * Screen.y);
            var line = Mathf.Round(LineHeight * fontSize);
            var panel = Centred(top, Width(fontSize), Height(fontSize));
            Drawing.AddBox(panel, ScreenDrawing.Background);

            var place = new Rect(panel.x, top, panel.width, Mathf.Round(LineHeight * TitleFontSize(fontSize)));
            Drawing.AddBox(place, ScreenDrawing.Accent);
            Drawing.AddText(place, title, TitleFontSize(fontSize), ScreenDrawing.OnAccent);
            place = new Rect(panel.x, place.yMax, panel.width, Mathf.Round(SubtitleHeight * fontSize));
            Drawing.AddText(place, subtitle, fontSize, Color.white);

            var columns = Columns(fontSize);
            for (var i = 0; i < lines.Count; i++)
            {
                place = new Rect(panel.x, place.yMax, panel.width, line);
                var isHeader = i == 0;
                var differs = !isHeader && FlightModelLook.DiffersFromHover(lines[i]);
                if (differs)
                    Drawing.AddBox(place, HighlightColor);
                var color = differs ? ScreenDrawing.Accent : Color.white;
                var cell = new Rect(panel.x + Mathf.Round(Margin * fontSize), place.y, 0f, line);
                var texts = lines[i].Texts;
                for (var column = 0; column < columns.Length; column++)
                {
                    cell.width = columns[column];
                    Drawing.AddText(cell, texts[column], fontSize,
                        isHeader && column == 0 ? ScreenDrawing.Accent : color, TextAnchor.MiddleLeft);
                    cell.x += cell.width + Mathf.Round(ColumnGap * fontSize);
                }
            }
            return panel;

            int TitleFontSize(int size) => Mathf.RoundToInt(TitleSize * size);

            float[] Columns(int size) => Enumerable.Range(0, 3)
                .Select(column => lines.Max(control => ScreenDrawing.WidthOf(control.Texts[column], size))).ToArray();

            float Width(int size) => 2f * Mathf.Round(Margin * size) + Mathf.Max(
                Columns(size).Sum() + 2f * Mathf.Round(ColumnGap * size),
                ScreenDrawing.WidthOf(title, TitleFontSize(size)), ScreenDrawing.WidthOf(subtitle, size));

            float Height(int size) =>
                Mathf.Round(LineHeight * TitleFontSize(size)) + Mathf.Round(SubtitleHeight * size)
                + lines.Count * Mathf.Round(LineHeight * size) + Mathf.Round(Margin * size / 2f);
        }

        private Rect Centred(float top, float width, float height) =>
            new Rect(Mathf.Round((Screen.x - width) / 2f), top, width, height);
    }
}
