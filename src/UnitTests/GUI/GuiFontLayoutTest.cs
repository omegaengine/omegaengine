/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Drawing;
using AwesomeAssertions;
using FontStashSharp;
using FontStashSharp.Interfaces;
using Xunit;

namespace OmegaGUI.Render;

/// <summary>
/// Contains test methods for <see cref="GuiFont.Layout"/>. Unlike <see cref="GuiFontTest"/> these do not need a Direct3D device.
/// </summary>
public sealed class GuiFontLayoutTest : IDisposable
{
    /// <summary>
    /// Laying out text does not rasterize any glyphs, so no textures are needed.
    /// </summary>
    private sealed class NoTextures : ITexture2DManager
    {
        public object CreateTexture(int width, int height) => throw new NotSupportedException();
        public Point GetTextureSize(object texture) => throw new NotSupportedException();
        public void SetTextureData(object texture, Rectangle bounds, byte[] data) => throw new NotSupportedException();
    }

    private readonly FontSystem _fontSystem = new();
    private readonly GuiFont _font;

    public GuiFontLayoutTest()
    {
        _fontSystem.AddFont(SystemFontData.Get("Arial", FontWeight.Normal));
        _font = new(_fontSystem, new NoTextures(), 16, SystemFontData.GetCharWidths("Arial", FontWeight.Normal, 16));
    }

    public void Dispose() => _fontSystem.Dispose();

    private int Measure(string text) => _font.MeasureString(text, DrawTextFormat.Left).Width;

    [Fact]
    public void WrapsBetweenWords()
        => _font.Layout("Hello world, ok", Measure("Hello world"), DrawTextFormat.WordBreak)
                .Should().Equal("Hello", "world, ok");

    [Fact]
    public void KeepsTextThatFitsExactly()
        => _font.Layout("Hello world", Measure("Hello world"), DrawTextFormat.WordBreak)
                .Should().Equal("Hello world");

    [Fact]
    public void SplitsWordsThatAreTooLong()
    {
        int width = Measure("Hello");
        string[] lines = _font.Layout("HelloHelloHello", width, DrawTextFormat.WordBreak);

        lines.Should().HaveCountGreaterThan(1);
        string.Concat(lines).Should().Be("HelloHelloHello");
        lines.Should().OnlyContain(line => Measure(line) <= width);
    }

    [Fact]
    public void DoesNotReuseLinesWrappedToOtherWidth()
    {
        _font.Layout("Hello world", Measure("world"), DrawTextFormat.WordBreak).Should().Equal("Hello", "world");
        _font.Layout("Hello world", Measure("Hello world"), DrawTextFormat.WordBreak).Should().Equal("Hello world");
    }

    [Fact]
    public void OnlyBreaksAtLineBreaksWithoutWordBreak()
        => _font.Layout("Hello world\r\nok", 1, DrawTextFormat.Left)
                .Should().Equal("Hello world", "ok");

    [Fact]
    public void SingleLineOverridesWordBreak()
        => _font.Layout("Hello\nworld", 1, DrawTextFormat.SingleLine | DrawTextFormat.WordBreak)
                .Should().Equal("Hello world");
}
