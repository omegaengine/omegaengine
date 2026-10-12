/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System.Drawing;
using System.Linq;
using AwesomeAssertions;
using OmegaEngine.Foundation.Light;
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

    [Fact]
    public void AppliesTextColor()
    {
        var button = new Button {CustomStyle = "MyStyle"};
        Show(new Dialog
        {
            TextColor = Color.Blue,
            ButtonStyles = {new ButtonStyle {Name = "MyStyle", TextNormalColor = Color.Red}},
            Controls = {button}
        });
        NormalTextColors(button).Should().Equal(Color.Red.ToArgb(), Color.Red.ToArgb());

        button.TextColor = Color.Lime;
        NormalTextColors(button).Should().Equal([Color.Lime.ToArgb(), Color.Lime.ToArgb()], because: "the button's own color overrides the style");

        button.TextColor = Color.Empty;
        NormalTextColors(button).Should().Equal([Color.Red.ToArgb(), Color.Red.ToArgb()], because: "removing the override restores the style");
    }

    [Fact]
    public void UnstyledButtonUsesDialogTextColor()
    {
        var button = new Button();
        Show(new Dialog {TextColor = Color.Blue, Controls = {button}});

        NormalTextColors(button).Should().Equal(Color.Blue.ToArgb(), Color.Blue.ToArgb());
    }

    private static int[] NormalTextColors(Button button)
        => new uint[] {OmegaGUI.Render.Button.ButtonLayer, OmegaGUI.Render.Button.FillLayer}
          .Select(layer => button.ControlModel![layer].FontColor.States[(int)ControlState.Normal].ToArgb())
          .ToArray();
}
