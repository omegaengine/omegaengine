/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System.Windows.Forms;
using AwesomeAssertions;
using Xunit;

namespace OmegaGUI.Render;

/// <summary>
/// Contains test methods for <see cref="TextKeyCapture"/>.
/// </summary>
public class TextKeyCaptureTest
{
    private readonly TextKeyCapture _capture = new();

    [Theory]
    [InlineData(Keys.W)]
    [InlineData(Keys.D5)]
    [InlineData(Keys.NumPad5)]
    [InlineData(Keys.Space)]
    [InlineData(Keys.Back)]
    [InlineData(Keys.Left)]
    [InlineData(Keys.OemMinus)]
    [InlineData(Keys.OemBackslash)]
    public void CapturesPressAndReleaseOfTextKeys(Keys key)
    {
        _capture.KeyDown(key, isRepeat: false).Should().BeTrue();
        _capture.KeyDown(key, isRepeat: true).Should().BeTrue();
        _capture.KeyUp(key).Should().BeTrue();
    }

    [Theory]
    [InlineData(Keys.Return)]
    [InlineData(Keys.Escape)]
    [InlineData(Keys.Tab)]
    [InlineData(Keys.F1)]
    [InlineData(Keys.ControlKey)]
    public void PassesOnOtherKeys(Keys key)
    {
        _capture.KeyDown(key, isRepeat: false).Should().BeFalse();
        _capture.KeyUp(key).Should().BeFalse();
    }

    [Fact]
    public void PassesOnKeysAlreadyHeldWhenGettingTheFocus()
    {
        _capture.KeyDown(Keys.W, isRepeat: true).Should().BeFalse();
        _capture.KeyUp(Keys.W).Should().BeFalse(because: "the application saw the press, so it needs to see the release");
    }

    [Fact]
    public void TracksCapturedKeysUntilReleased()
    {
        _capture.IsCaptured(Keys.W).Should().BeFalse();

        _capture.KeyDown(Keys.W, isRepeat: false);
        _capture.IsCaptured(Keys.W).Should().BeTrue();

        _capture.KeyUp(Keys.W);
        _capture.IsCaptured(Keys.W).Should().BeFalse();
    }

    [Fact]
    public void ForgetsOnlySpecifiedKey()
    {
        _capture.KeyDown(Keys.W, isRepeat: false);
        _capture.KeyDown(Keys.S, isRepeat: false);

        _capture.Forget(Keys.W);

        _capture.KeyUp(Keys.W).Should().BeFalse(because: "a new press outside of a text box belongs to the application");
        _capture.KeyUp(Keys.S).Should().BeTrue();
    }

    [Fact]
    public void ForgetsPressedKeysOnReset()
    {
        _capture.KeyDown(Keys.W, isRepeat: false);

        _capture.Reset();

        _capture.KeyUp(Keys.W).Should().BeFalse();
    }
}
