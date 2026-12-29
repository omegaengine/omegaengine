/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Collections.Generic;
using System.Windows.Forms;
using AwesomeAssertions;
using NanoByte.Common.Native;
using OmegaGUI.Model;
using Xunit;
using CheckBox = OmegaGUI.Model.CheckBox;
using TextBox = OmegaGUI.Model.TextBox;

namespace OmegaGUI;

/// <summary>
/// Ensures that user input is reported by the <see cref="Model"/> controls, with or without an <c>OnChanged</c> script.
/// </summary>
public class UserInputTest : GuiTestBase
{
    [Theory]
    [InlineData(null)]
    [InlineData("script")]
    public void CheckBoxReportsUserInput(string? onChanged)
    {
        var checkBox = new CheckBox {OnChanged = onChanged};
        Show(checkBox);

        PressKey(checkBox, Keys.Space);
        checkBox.Checked.Should().BeTrue();

        PressKey(checkBox, Keys.Space);
        checkBox.Checked.Should().BeFalse();
    }

    [Fact]
    public void CheckBoxReportsUserInputToItsOwnScripts()
    {
        var checkBox = new CheckBox {OnClick = "click", OnChanged = "changed"};
        var dialog = Show(checkBox);
        var reported = new List<(string, bool)>();
        dialog.Model.ScriptFired += (script, _) => reported.Add((script, checkBox.Checked));

        PressKey(checkBox, Keys.Space);

        reported.Should().Equal(("click", true), ("changed", true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("script")]
    public void SliderReportsUserInput(string? onChanged)
    {
        var slider = new Slider {Value = 5, OnChanged = onChanged};
        Show(slider);

        PressKey(slider, Keys.Right);

        slider.Value.Should().Be(6);
    }

    [Fact]
    public void SliderKeepsValueSetBeforeRaisingMax()
    {
        var slider = new Slider {Max = 10};
        Show(slider);

        slider.Value = 50;
        slider.Max = 100;

        slider.Value.Should().Be(50);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("script")]
    public void TextBoxReportsUserInput(string? onChanged)
    {
        var textBox = new TextBox {Text = "abc", OnChanged = onChanged};
        Show(textBox);

        textBox.ControlModel!.MsgProc(IntPtr.Zero, WindowMessage.Character, (IntPtr)'d', IntPtr.Zero);

        textBox.Text.Should().Be("abcd");
    }
}
