/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Linq;
using System.Windows.Forms;
using AwesomeAssertions;
using NanoByte.Common.Native;
using Xunit;
using RadioButton = OmegaGUI.Model.RadioButton;

namespace OmegaGUI;

/// <summary>
/// Contains test methods for <see cref="Model.RadioButton"/> and <see cref="Render.RadioButton"/>.
/// </summary>
public class RadioButtonTest : GuiTestBase
{
    private readonly RadioButton
        _a = new() {Name = "A", GroupID = 1, Hotkey = Keys.F1, Checked = true},
        _b = new() {Name = "B", GroupID = 1, Hotkey = Keys.F2},
        _otherGroup = new() {Name = "Other", GroupID = 2, Checked = true};

    private string[] Checked => new[] {_a, _b, _otherGroup}.Where(x => x.Checked).Select(x => x.Name!).ToArray();

    [Fact]
    public void HotkeyClearsGroup()
    {
        var dialog = Show(_a, _b, _otherGroup);

        dialog.Render.MessageProc(IntPtr.Zero, WindowMessage.KeyUp, (IntPtr)Keys.F2, IntPtr.Zero);
        Checked.Should().Equal("B", "Other");

        dialog.Render.MessageProc(IntPtr.Zero, WindowMessage.KeyUp, (IntPtr)Keys.F2, IntPtr.Zero);
        Checked.Should().Equal(["B", "Other"], because: "a hotkey does not uncheck a radio button");
    }

    [Fact]
    public void KeyboardClearsGroup()
    {
        Show(_a, _b, _otherGroup);

        PressKey(_b, Keys.Space);

        Checked.Should().Equal("B", "Other");
    }

    [Fact]
    public void CheckingFromCodeClearsGroup()
    {
        Show(_a, _b, _otherGroup);

        _b.Checked = true;

        Checked.Should().Equal("B", "Other");
    }

    [Fact]
    public void UncheckingFromCodeDoesNotClearGroup()
    {
        Show(_a, _b, _otherGroup);

        _b.Checked = false;

        Checked.Should().Equal("A", "Other");
    }

    [Fact]
    public void KeepsCheckedButtonWhenRegenerated()
    {
        var dialog = Show(_a, _b, _otherGroup);
        _b.Checked = true;
        _a.Checked = true;

        Show(dialog.Model);

        Checked.Should().Equal("A", "Other");
    }
}
