using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// Texts to draw on the screen, and the boxes behind them. Everything written on the screen goes through
    /// here, so it all looks alike, and a test can check where each piece is without a window. All places are
    /// in pixels from the top left. Layouts use whole pixels, or thin lines would show between two boxes.
    /// </summary>
    public sealed class ScreenDrawing
    {
        /// <summary>For GUI.depth. Unity draws a higher one first, so behind.</summary>
        public const int Depth = 0;

        // Not orange, blue or yellow: these are the colours of the teams and the Cargo.
        public static readonly Color Accent = new Color(0.4f, 1f, 0.7f);
        /// <summary>For the signs of a supersonic Ship, and nothing else.</summary>
        public static readonly Color Supersonic = new Color(1f, 0.35f, 0.85f);
        /// <summary>For the Cargo and the way to deliver it, and nothing else.</summary>
        public static readonly Color Cargo = new Color(1f, 0.85f, 0.15f);
        public static readonly Color OnAccent = new Color(0.03f, 0.08f, 0.06f);
        public static readonly Color Background = new Color(0f, 0f, 0f, 0.75f);
        public static readonly Color ButtonColor = new Color(0.24f, 0.24f, 0.24f, 0.92f);

        // In heights of a line of text.
        private const float RowHeight = 1.5f;
        private const float RowPadding = 0.5f;
        private const float RowGap = 0.3f;

        private static readonly GUIContent Content = new GUIContent();

        // Measuring is slow, and the same few texts are measured in every frame.
        private static readonly Dictionary<(string words, int fontSize), float> Widths =
            new Dictionary<(string, int), float>();
        private static GUIStyle style;

        private readonly List<(Rect place, Color color)> boxes = new List<(Rect, Color)>();
        private readonly List<Text> texts = new List<Text>();

        /// <summary>One line of text. It has to fit in its place, because nothing cuts or wraps it.</summary>
        public readonly struct Text
        {
            public readonly Rect Place;
            public readonly string Words;
            public readonly int FontSize;
            public readonly Color Color;
            public readonly TextAnchor Anchor;

            public Text(Rect place, string words, int fontSize, Color color, TextAnchor anchor)
            {
                Place = place;
                Words = words;
                FontSize = fontSize;
                Color = color;
                Anchor = anchor;
            }
        }

        public IReadOnlyList<(Rect place, Color color)> Boxes => boxes;

        public IReadOnlyList<Text> Texts => texts;

        /// <summary>In pixels, with the font that draws it.</summary>
        public static Vector2 Measure(string words, int fontSize)
        {
            Content.text = words;
            return Style(fontSize).CalcSize(Content);
        }

        /// <summary>In whole pixels. Only for texts that never change, because it remembers each of them.</summary>
        public static float WidthOf(string words, int fontSize)
        {
            if (!Widths.TryGetValue((words, fontSize), out var width))
                Widths[(words, fontSize)] = width = Mathf.Ceil(Measure(words, fontSize).x);
            return width;
        }

        /// <summary>The wanted size of a text in whole pixels, or the largest one below it that fits.</summary>
        public static int LargestFontSize(float wanted, Func<int, bool> fits)
        {
            var size = Mathf.Max(1, Mathf.RoundToInt(wanted));
            while (size > 1 && !fits(size))
                size--;
            return size;
        }

        public static float HeightOfRow(int fontSize) => Mathf.Round(RowHeight * fontSize);

        /// <summary>
        /// Boxes side by side in the middle of the screen, each wide enough for its text. They get smaller
        /// together when the screen is too narrow for them.
        /// </summary>
        /// <param name="longest">The longest text each box will ever hold, so that none moves when its text changes.</param>
        public static (Rect[] places, int fontSize) Row(
            float screenWidth, float edge, float top, float wantedFontSize, params string[] longest)
        {
            var fontSize = LargestFontSize(wantedFontSize, size => Width(size) <= screenWidth - 2f * edge);
            var places = new Rect[longest.Length];
            var left = Mathf.Round((screenWidth - Width(fontSize)) / 2f);
            for (var i = 0; i < places.Length; i++)
            {
                places[i] = new Rect(left, Mathf.Round(top), WidthOfBox(longest[i], fontSize), HeightOfRow(fontSize));
                left = places[i].xMax + Mathf.Round(RowGap * fontSize);
            }
            return (places, fontSize);

            float Width(int size) =>
                longest.Sum(text => WidthOfBox(text, size)) + (longest.Length - 1) * Mathf.Round(RowGap * size);
        }

        public void AddBox(Rect place, Color color) => boxes.Add((place, color));

        public void AddText(
            Rect place, string words, int fontSize, Color color, TextAnchor anchor = TextAnchor.MiddleCenter) =>
            texts.Add(new Text(place, words, fontSize, color, anchor));

        /// <summary>Changes a text that has room for the new words, by its place in Texts.</summary>
        public void ChangeWords(int index, string words)
        {
            var text = texts[index];
            texts[index] = new Text(text.Place, words, text.FontSize, text.Color, text.Anchor);
        }

        /// <param name="standsOut">For what is active, or not as usual.</param>
        public void AddLabel(Rect place, string words, int fontSize, bool standsOut, Color usual) =>
            AddLabel(place, words, fontSize, standsOut ? Accent : usual, standsOut ? OnAccent : Color.white);

        public void AddLabel(Rect place, string words, int fontSize, Color box, Color text)
        {
            AddBox(place, box);
            AddText(place, words, fontSize, text);
        }

        /// <summary>Call from OnGUI, for a repaint.</summary>
        public void Draw()
        {
            foreach (var (place, color) in boxes)
                GUI.DrawTexture(place, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
            foreach (var text in texts)
            {
                var look = Style(text.FontSize);
                look.alignment = text.Anchor;
                look.normal.textColor = text.Color;
                look.Draw(text.Place, text.Words, false, false, false, false);
            }
        }

        private static float WidthOfBox(string text, int fontSize) =>
            WidthOf(text, fontSize) + 2f * Mathf.Round(RowPadding * fontSize);

        private static GUIStyle Style(int fontSize)
        {
            // Not from GUI.skin, which only exists while Unity draws. It is the same font.
            style ??= new GUIStyle { fontStyle = FontStyle.Bold, wordWrap = false };
            style.fontSize = fontSize;
            return style;
        }
    }
}
