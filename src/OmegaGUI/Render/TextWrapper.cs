/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OmegaGUI.Render;

/// <summary>
/// Wraps text to a maximum width by inserting line breaks between words.
/// </summary>
/// <remarks>
/// Replaces <see cref="SlimDX.Direct3D9.DrawTextFormat.WordBreak"/>, which also breaks between words and punctuation, inside contractions and inside decimal numbers.
/// Does not support scripts that do not separate words with spaces (e.g., Chinese, Japanese and Thai).
/// </remarks>
internal static class TextWrapper
{
    /// <summary>
    /// Wraps text to a maximum width.
    /// </summary>
    /// <param name="text">The text to wrap. Existing line breaks are preserved.</param>
    /// <param name="maxWidth">The maximum width of a line.</param>
    /// <param name="measure">Determines the width of a single line of text.</param>
    /// <returns>The text with additional line breaks inserted. Words that are too long to fit on a line of their own are split.</returns>
    public static string Wrap(string text, int maxWidth, Func<string, int> measure)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0) return text;

        return string.Join("\n", text.Replace("\r\n", "\n").Split('\n').Select(line => WrapLine(line, maxWidth, measure)));
    }

    private static string WrapLine(string line, int maxWidth, Func<string, int> measure)
    {
        if (measure(line) <= maxWidth) return line;

        var result = new StringBuilder();
        int start = 0;
        while (true)
        {
            int end = FindLineEnd(line, start, maxWidth, measure);
            string piece = Slice(line, start, end);
            result.Append(piece);

            // Whitespace at a wrapping point is replaced by the line break
            start = end;
            while (start < line.Length && IsBreakingSpace(line[start])) start++;

            if (start == line.Length) return result.ToString();

            // Indentation that does not fit together with the first word is dropped, rather than leaving an empty line
            if (piece.Length > 0) result.Append('\n');
        }
    }

    /// <summary>
    /// Finds the end of the longest piece of a line that fits the maximum width. Always advances by at least one character.
    /// </summary>
    private static int FindLineEnd(string line, int start, int maxWidth, Func<string, int> measure)
    {
        bool Fits(int end) => measure(Slice(line, start, end)) <= maxWidth;

        int lastFit = start;
        for (int i = start + 1; i <= line.Length; i++)
        {
            if (i < line.Length && !CanBreakBefore(line, i)) continue;
            if (!Fits(i)) break;
            lastFit = i;
        }
        if (lastFit > start) return lastFit;

        // Not even the first word fits, so split it without tearing apart surrogate pairs or combining characters
        int split = start + StringInfo.GetNextTextElement(line, start).Length;
        while (split < line.Length)
        {
            int next = split + StringInfo.GetNextTextElement(line, split).Length;
            if (!Fits(next)) break;
            split = next;
        }
        return split;
    }

    /// <summary>
    /// Cuts a piece out of a line, leaving out trailing whitespace.
    /// </summary>
    private static string Slice(string line, int start, int end)
    {
        while (end > start && IsBreakingSpace(line[end - 1])) end--;
        return line.Substring(start, end - start);
    }

    /// <summary>
    /// Determines whether a line break may be inserted before the character at <paramref name="index"/>.
    /// </summary>
    private static bool CanBreakBefore(string line, int index)
    {
        if (IsBreakingSpace(line[index])) return false;

        char previous = line[index - 1];
        return IsBreakingSpace(previous)
            || (previous == '-' && index >= 2 && char.IsLetter(line[index - 2]) && char.IsLetter(line[index]));
    }

    private static bool IsBreakingSpace(char c)
        => char.IsWhiteSpace(c) && c is not ('\u00A0' or '\u2007' or '\u202F'); // Non-breaking spaces
}
