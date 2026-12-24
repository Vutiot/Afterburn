using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// The settings panel and the button that opens it, for one size of the screen. What is drawn and what the mouse
    /// finds both come from here, so they cannot differ. All places are in pixels from the top left.
    /// </summary>
    public sealed class SettingsPanelLayout
    {
        // In heights of a line of text.
        private const float Gap = 0.25f;
        private const float Margin = 0.5f;
        private const float TitleSize = 1.1f;
        private const float LineHeight = 1.2f;
        private const float TrackHeight = 0.9f;
        private const float BarHeight = 0.24f;
        private const float HandleWidth = 0.4f;
        private const float MarkWidth = 0.14f;
        private const float ColumnGap = 1f;

        /// <summary>
        /// The panel is at the right of the Ship, which is this far from the middle, as a share of the screen's
        /// height.
        /// </summary>
        private const float ShipHalfWidth = 0.11f;

        /// <summary>Lower is what the Ship can do now, as a share of the screen's height.</summary>
        private const float Lowest = 0.83f;

        /// <summary>
        /// The Game view of the editor can be zoomed, which cuts off its edges. So everything stays at the left of
        /// this share of the screen's width, if there is room.
        /// </summary>
        private const float FurthestRight = 5f / 6f;

        private static readonly Color BarColor = new Color(0.45f, 0.45f, 0.45f);
        private static readonly Color QuietColor = new Color(0.72f, 0.72f, 0.72f);

        private readonly Dictionary<FlightSetting, Rect> tracks = new Dictionary<FlightSetting, Rect>();
        private readonly FlightModel model;
        private readonly FlightSettings settings;
        private readonly GameTuningData originals;
        private readonly FlightSettings leftOut;

        /// <param name="above">What is already on the screen. The list of controls must be hidden for an open panel.</param>
        /// <param name="model">The flight model that the sliders are for.</param>
        /// <param name="leftOut">Those of the settings that the game does not use now.</param>
        /// <param name="copied">Whether to tell that the text is on the clipboard.</param>
        public SettingsPanelLayout(
            FlightComparisonLayout above, DisplayTuning display, bool open, FlightModel model, FlightSettings settings,
            GameTuningData originals, FlightSettings leftOut, bool copied)
        {
            Screen = above.Screen;
            this.model = model;
            this.settings = settings;
            this.originals = originals;
            this.leftOut = leftOut;
            var unit = display.ControlsTextHeight * Screen.y;
            var gap = Mathf.Max(1f, Mathf.Round(Gap * unit));
            var fontSize = Mathf.Max(1, Mathf.RoundToInt(unit));

            var lowest = Mathf.Floor(Lowest * Screen.y);
            // It is hidden together with the tabs.
            if (above.ModelTabs.Count > 0)
            {
                var size = new Vector2(WidthOfButton(SettingsLook.Button, fontSize), ScreenDrawing.HeightOfRow(fontSize));
                Button = new Rect(new Vector2(Mathf.Floor(FurthestRight * Screen.x) - size.x, above.ModelTabs[0].y), size);
                if (Button.xMin < Mathf.Max(above.ModelTabs.Max(tab => tab.xMax), above.SpeedLimitButton.xMax) + gap)
                {
                    // A narrow window has no room at the right, so there it is below the Ship.
                    lowest -= size.y;
                    Button = new Rect(new Vector2(Mathf.Round((Screen.x - size.x) / 2f), lowest), size);
                    lowest -= gap;
                }
                Drawing.AddLabel(Button, SettingsLook.Button, fontSize, open, ScreenDrawing.ButtonColor);
            }
            if (open)
                AddPanel(fontSize, above.Panel.yMax + gap, lowest, gap, copied);
        }

        public Vector2 Screen { get; }

        public ScreenDrawing Drawing { get; } = new ScreenDrawing();

        /// <summary>Opens and closes the panel. Empty while the menu is hidden, but its key still works.</summary>
        public Rect Button { get; }

        /// <summary>Empty while it is closed, like all that is in it.</summary>
        public Rect Panel { get; private set; }

        public Rect ResetButton { get; private set; }

        public Rect CopyButton { get; private set; }

        /// <summary>Where the mouse can take a slider. Those that this flight model does not use have none.</summary>
        public IReadOnlyDictionary<FlightSetting, Rect> Tracks => tracks;

        /// <summary>The value of a slider for a mouse that is this far from the left of the screen.</summary>
        public float ValueAt(FlightSetting setting, float x)
        {
            var slider = FlightSliders.Of(model, setting);
            var bar = Bar(tracks[setting]);
            return slider.Fit(Mathf.Lerp(slider.Least, slider.Most, Mathf.InverseLerp(bar.xMin, bar.xMax, x)));
        }

        /// <summary>The other way round: where the handle is for a value.</summary>
        public float PlaceOf(FlightSetting setting, float value)
        {
            var slider = FlightSliders.Of(model, setting);
            var bar = Bar(tracks[setting]);
            return Mathf.Lerp(bar.xMin, bar.xMax, Mathf.InverseLerp(slider.Least, slider.Most, value));
        }

        private void AddPanel(int wantedSize, float top, float lowest, float edge, bool copied)
        {
            var besideShip = Mathf.Ceil(Screen.x / 2f + ShipHalfWidth * Screen.y) + edge;
            var fontSize = LargestThatFits(Screen.x - edge - besideShip);
            var inTheMiddle = LargestThatFits(Screen.x - 2f * edge);
            float left;
            if (inTheMiddle > fontSize)
            {
                fontSize = inTheMiddle;
                left = Mathf.Round((Screen.x - Width(fontSize)) / 2f);
            }
            else
                left = Mathf.Max(besideShip, Mathf.Floor(FurthestRight * Screen.x) - Width(fontSize));
            Panel = new Rect(left, Mathf.Round(top), Width(fontSize), Height(fontSize));
            Drawing.AddBox(Panel, ScreenDrawing.Background);

            var place = new Rect(Panel.x, Panel.y, Panel.width, Pixels(LineHeight * TitleSize));
            Drawing.AddLabel(
                place, SettingsLook.Title(model), TitleFontSize(fontSize), ScreenDrawing.Accent, ScreenDrawing.OnAccent);
            place = new Rect(Panel.x + Pixels(Margin), place.yMax + Pixels(Gap), Panel.width - 2f * Pixels(Margin), 0f);
            foreach (var setting in FlightSliders.All)
            {
                AddSlider(setting, place, fontSize);
                place.y += HeightOfSlider(fontSize);
            }

            var height = ScreenDrawing.HeightOfRow(fontSize);
            var copy = copied ? SettingsLook.Copied : SettingsLook.Copy;
            ResetButton = new Rect(place.x, place.y, WidthOfButton(SettingsLook.Reset, fontSize), height);
            var copyWidth = WidthOfButton(SettingsLook.Copy, fontSize);
            CopyButton = new Rect(place.xMax - copyWidth, place.y, copyWidth, height);
            Drawing.AddLabel(ResetButton, SettingsLook.Reset, fontSize, false, ScreenDrawing.ButtonColor);
            Drawing.AddLabel(CopyButton, copy, fontSize, copied, ScreenDrawing.ButtonColor);

            float Pixels(float lines) => Mathf.Round(lines * fontSize);

            int LargestThatFits(float width) => ScreenDrawing.LargestFontSize(
                wantedSize, size => Width(size) <= width && top + Height(size) <= lowest);
        }

        private static float Width(int size)
        {
            var buttons = WidthOfButton(SettingsLook.Reset, size) + WidthOfButton(SettingsLook.Copy, size)
                + Mathf.Round(Gap * size);
            // With the longest texts of all the models, so that it stays in place when the model changes.
            var titles = FlightModels.Offered.Max(each =>
                ScreenDrawing.WidthOf(SettingsLook.Title(each), TitleFontSize(size)));
            var explanations = FlightModels.Offered.Max(each => FlightSliders.All.Max(setting =>
                ScreenDrawing.WidthOf(SettingsLook.Explanation(each, setting), size)));
            return Mathf.Max(
                buttons, titles, explanations, FlightSliders.All.Max(setting => WidthOfLine(setting, size)))
                + 2f * Mathf.Round(Margin * size);
        }

        private static float WidthOfLine(FlightSetting setting, int size) =>
            ScreenDrawing.WidthOf(SettingsLook.Name(setting), size) + Mathf.Round(ColumnGap * size)
            + Mathf.Max(
                ScreenDrawing.WidthOf(SettingsLook.Describe(setting, 8888f), size),
                setting == FlightSetting.DriftSensitivity ? ScreenDrawing.WidthOf(SettingsLook.Unused, size) : 0f);

        private static float Height(int size) =>
            Mathf.Round(LineHeight * TitleSize * size) + Mathf.Round(Gap * size)
            + FlightSliders.All.Count * HeightOfSlider(size)
            + ScreenDrawing.HeightOfRow(size) + Mathf.Round(Margin * size);

        private static float HeightOfSlider(int size) =>
            2f * Mathf.Round(LineHeight * size) + Mathf.Round(TrackHeight * size) + Mathf.Round(Gap * size);

        private static int TitleFontSize(int size) => Mathf.RoundToInt(TitleSize * size);

        private static float WidthOfButton(string text, int size) =>
            ScreenDrawing.WidthOf(text, size) + 2f * Mathf.Round(Margin * size);

        /// <summary>
        /// Its name and value, what it does, and the slider itself: a bar with a handle, and a mark at the original
        /// value.
        /// </summary>
        private void AddSlider(FlightSetting setting, Rect place, int fontSize)
        {
            var slider = FlightSliders.Of(model, setting);
            var line = Mathf.Round(LineHeight * fontSize);
            var name = new Rect(place.x, place.y, ScreenDrawing.WidthOf(SettingsLook.Name(setting), fontSize), line);
            var valueLeft = name.xMax + Mathf.Round(ColumnGap * fontSize);
            var valuePlace = new Rect(valueLeft, place.y, place.xMax - valueLeft, line);
            var explanation = new Rect(place.x, name.yMax, place.width, line);

            var touched = settings.Of(model, setting);
            var value = slider == null ? 0f : touched ?? slider.Original(originals);
            Drawing.AddText(
                name, SettingsLook.Name(setting), fontSize, slider == null ? QuietColor : Color.white,
                TextAnchor.MiddleLeft);
            Drawing.AddText(
                valuePlace, slider == null ? SettingsLook.Unused : SettingsLook.Describe(setting, value), fontSize,
                slider == null ? QuietColor : touched == null ? Color.white : ScreenDrawing.Accent,
                TextAnchor.MiddleRight);
            var unusable = leftOut.Of(model, setting) != null;
            Drawing.AddText(
                explanation,
                unusable
                    ? SettingsLook.LeftOut(setting, slider.Original(originals))
                    : SettingsLook.Explanation(model, setting),
                fontSize, unusable ? Color.white : QuietColor, TextAnchor.MiddleLeft);
            if (slider == null)
                return;

            var track = new Rect(place.x, explanation.yMax, place.width, Mathf.Round(TrackHeight * fontSize));
            tracks.Add(setting, track);
            var bar = Bar(track);
            var handle = PlaceOf(setting, value);
            Drawing.AddBox(bar, BarColor);
            Drawing.AddBox(Rect.MinMaxRect(bar.xMin, bar.yMin, handle, bar.yMax), ScreenDrawing.Accent);
            AddUpright(PlaceOf(setting, slider.Original(originals)), MarkWidth, QuietColor);
            AddUpright(handle, HandleWidth, Color.white);

            void AddUpright(float x, float width, Color color)
            {
                var pixels = Mathf.Max(1f, Mathf.Round(width * fontSize));
                Drawing.AddBox(new Rect(Mathf.Round(x - pixels / 2f), track.y, pixels, track.height), color);
            }
        }

        /// <summary>The handle stays inside the track, even at the ends of its bar.</summary>
        private static Rect Bar(Rect track)
        {
            var side = Mathf.Ceil(HandleWidth / TrackHeight * track.height);
            var height = Mathf.Max(1f, Mathf.Round(BarHeight / TrackHeight * track.height));
            return new Rect(
                track.x + side, Mathf.Round(track.center.y - height / 2f), track.width - 2f * side, height);
        }
    }
}
