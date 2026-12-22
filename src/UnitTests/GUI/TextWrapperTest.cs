/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using AwesomeAssertions;
using Xunit;

namespace OmegaGUI.Render;

/// <summary>
/// Contains test methods for <see cref="TextWrapper"/>.
/// </summary>
public class TextWrapperTest
{
    /// <summary>
    /// Wraps text as if every character was one unit wide.
    /// </summary>
    private static string Wrap(string text, int maxWidth) => TextWrapper.Wrap(text, maxWidth, line => line.Length);

    [Theory]
    [InlineData("", 5)]
    [InlineData("Hello world.", 12)]
    [InlineData("  Hello  world  ", 16)]
    [InlineData("Hello world", 0)]
    public void KeepsTextThatNeedsNoWrapping(string text, int maxWidth)
        => Wrap(text, maxWidth).Should().Be(text);

    [Theory]
    [InlineData("one two three", 7, "one two\nthree")]
    [InlineData("one two three", 5, "one\ntwo\nthree")]
    [InlineData("one   two", 5, "one\ntwo")]
    [InlineData("one two   ", 7, "one two")]
    public void BreaksBetweenWords(string text, int maxWidth, string expected)
        => Wrap(text, maxWidth).Should().Be(expected);

    [Theory]
    [InlineData("Hello world.", "Hello\nworld.")]
    [InlineData("Hello world, ok", "Hello\nworld, ok")]
    [InlineData("Hello (world)", "Hello\n(world)")]
    [InlineData("Hello, don't", "Hello,\ndon't")]
    [InlineData("Values: 3.14", "Values:\n3.14")]
    [InlineData("Range from -5", "Range from\n-5")]
    [InlineData("Range is 10-20", "Range is\n10-20")]
    [InlineData("Weight: 5\u00A0kg", "Weight:\n5\u00A0kg")]
    public void KeepsWordsTogether(string text, string expected)
        => Wrap(text, maxWidth: 11).Should().Be(expected);

    [Theory]
    [InlineData("  abcdefgh", 9, "abcdefgh")]
    [InlineData("  abcdefgh ij", 9, "abcdefgh\nij")]
    [InlineData("  one two", 5, "  one\ntwo")]
    [InlineData("  abcdefgh", 3, "abc\ndef\ngh")]
    [InlineData("      ", 3, "")]
    public void DropsIndentationThatDoesNotFit(string text, int maxWidth, string expected)
        => Wrap(text, maxWidth).Should().Be(expected);

    [Fact]
    public void BreaksAfterHyphenBetweenLetters()
        => Wrap("a well-known fact", 7).Should().Be("a well-\nknown\nfact");

    [Theory]
    [InlineData("one\ntwo three", 5, "one\ntwo\nthree")]
    [InlineData("one\r\ntwo three", 5, "one\ntwo\nthree")]
    [InlineData("one\n\ntwo three", 5, "one\n\ntwo\nthree")]
    public void PreservesExistingLineBreaks(string text, int maxWidth, string expected)
        => Wrap(text, maxWidth).Should().Be(expected);

    [Theory]
    [InlineData("abcdefgh", 3, "abc\ndef\ngh")]
    [InlineData("a bcdefg h", 3, "a\nbcd\nefg\nh")]
    [InlineData("\U0001F600\U0001F600", 3, "\U0001F600\n\U0001F600")]
    [InlineData("\U0001F600\U0001F600", 1, "\U0001F600\n\U0001F600")]
    public void SplitsWordsThatAreTooLong(string text, int maxWidth, string expected)
        => Wrap(text, maxWidth).Should().Be(expected);
}
