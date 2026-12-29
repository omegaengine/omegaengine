/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System.Drawing;
using AwesomeAssertions;
using OmegaGUI.Model;
using OmegaGUI.Render;
using Xunit;
using Button = OmegaGUI.Model.Button;
using Dialog = OmegaGUI.Model.Dialog;

namespace OmegaGUI;

/// <summary>
/// Contains test methods for <see cref="ButtonStyle"/>.
/// </summary>
public class ButtonStyleTest : GuiTestBase
{
    [Fact]
    public void AppliesFillLayer()
    {
        var button = new Button {CustomStyle = "MyStyle"};
        Show(new Dialog
        {
            ButtonStyles =
            {
                new ButtonStyle
                {
                    Name = "MyStyle",
                    FillTextureLocation = new(10, 20),
                    FillTextureSize = new(30, 40),
                    FillMouseOverColor = Color.Red
                }
            },
            Controls = {button}
        });

        var fill = button.ControlModel![OmegaGUI.Render.Button.FillLayer];
        fill.textureRect.Should().Be(new Rectangle(10, 20, 30, 40));
        fill.TextureColor.States[(int)ControlState.MouseOver].ToArgb().Should().Be(Color.Red.ToArgb());
    }
}
