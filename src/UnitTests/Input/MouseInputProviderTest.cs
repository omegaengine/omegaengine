/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using AwesomeAssertions;
using OmegaEngine.Foundation.Geometry;
using Xunit;

namespace OmegaEngine.Input;

/// <summary>
/// Contains test methods for <see cref="MouseInputProvider"/>.
/// </summary>
public class MouseInputProviderTest : IDisposable
{
    /// <summary>Allows raising mouse events without an actual mouse.</summary>
    private sealed class MouseControl : Control
    {
        public void Down(MouseButtons button, int x = 0) => OnMouseDown(new(button, clicks: 1, x, y: 0, delta: 0));
        public void MoveTo(int x) => OnMouseMove(new(MouseButtons.None, clicks: 0, x, y: 0, delta: 0));
        public void Up(MouseButtons button, int x = 0) => OnMouseUp(new(button, clicks: 1, x, y: 0, delta: 0));
    }

    /// <summary>Records the commands received, except for hovering.</summary>
    private sealed class RecordingReceiver : InputReceiverBase
    {
        public readonly List<string> Commands = [];

        public override void Navigate(DoubleVector3 translation = default, DoubleVector3 rotation = default) => Commands.Add("Navigate");
        public override void AreaSelection(Rectangle area, bool done, bool accumulate = false) => Commands.Add(done ? $"Selected {area.Width}" : "Selecting");
        public override void Click(MouseEventArgs e, bool accumulate = false) => Commands.Add($"Click {e.Button}");
    }

    private readonly MouseControl _control = new();
    private readonly MouseInputProvider _provider;
    private readonly RecordingReceiver _receiver = new();

    public MouseInputProviderTest()
    {
        // Like MouseInputScheme.Planar, but without capturing the real mouse cursor
        var navigation = new Navigation(NavigationAxis.TranslationX, NavigationAxis.TranslationY, CaptureCursor: false);
        _provider = new(_control) {Scheme = new(LeftDrag: new AreaSelection(), RightDrag: navigation, MiddleDrag: navigation)};
        _provider.AddReceiver(_receiver);
    }

    public void Dispose()
    {
        _provider.Dispose();
        _control.Dispose();
    }

    [Theory]
    [InlineData(MouseButtons.Left)]
    [InlineData(MouseButtons.Right)]
    public void ReportsClick(MouseButtons button)
    {
        _control.Down(button);
        _control.Up(button);

        _receiver.Commands.Should().Equal($"Click {button}");
    }

    [Fact]
    public void NavigatesWhileDragging()
    {
        _control.Down(MouseButtons.Right);
        _control.MoveTo(100);
        _control.Up(MouseButtons.Right, 100);
        _control.MoveTo(200);

        _receiver.Commands.Should().Equal("Navigate");
    }

    [Fact]
    public void ReportsAreaSelection()
    {
        _control.Down(MouseButtons.Left);
        _control.MoveTo(100);
        _control.Up(MouseButtons.Left, 100);

        _receiver.Commands.Should().Equal("Selecting", "Selected 100");
    }

    [Theory]
    [InlineData(MouseButtons.Left, MouseButtons.Right)]
    [InlineData(MouseButtons.Right, MouseButtons.Left)]
    public void EndingNavigationWithBothButtonsIsNeitherSelectionNorClick(MouseButtons releasedFirst, MouseButtons releasedLast)
    {
        _control.Down(MouseButtons.Left);
        _control.Down(MouseButtons.Right);
        _control.MoveTo(100);
        _control.Up(releasedFirst, 100);
        _control.Up(releasedLast, 100);

        _receiver.Commands.Should().Equal("Navigate");
    }

    [Theory]
    [InlineData(MouseButtons.Left, MouseButtons.Right)]
    [InlineData(MouseButtons.Right, MouseButtons.Left)]
    public void PressingAnotherButtonAfterDraggingDoesNotCauseClick(MouseButtons releasedFirst, MouseButtons releasedLast)
    {
        _control.Down(MouseButtons.Right);
        _control.MoveTo(100);
        _control.Down(MouseButtons.Left, 100);
        _control.Up(releasedFirst, 100);
        _control.Up(releasedLast, 100);

        _receiver.Commands.Should().Equal("Navigate");
    }

    [Fact]
    public void PressingAnotherButtonFinishesAreaSelection()
    {
        _control.Down(MouseButtons.Left);
        _control.MoveTo(100);
        _control.Down(MouseButtons.Right, 100);
        _control.MoveTo(200);
        _control.Up(MouseButtons.Right, 200);
        _control.Up(MouseButtons.Left, 200);

        _receiver.Commands.Should().Equal("Selecting", "Selected 100", "Navigate");
    }

    [Fact]
    public void ReportsClickAfterPreviousDrag()
    {
        _control.Down(MouseButtons.Right);
        _control.MoveTo(100);
        _control.Up(MouseButtons.Right, 100);
        _receiver.Commands.Clear();

        _control.Down(MouseButtons.Left, 100);
        _control.Up(MouseButtons.Left, 100);

        _receiver.Commands.Should().Equal("Click Left");
    }

    [Fact]
    public void ForgetsButtonReleasedWithoutReceivers()
    {
        _control.Down(MouseButtons.Right);
        _control.MoveTo(100);
        _provider.RemoveReceiver(_receiver);
        _control.Up(MouseButtons.Right, 100);
        _provider.AddReceiver(_receiver);
        _receiver.Commands.Clear();

        _control.MoveTo(200);

        _receiver.Commands.Should().BeEmpty(because: "no button is pressed anymore");
    }

    [Fact]
    public void EndsDragWhenLastReceiverIsRemoved()
    {
        _control.Down(MouseButtons.Right);
        _control.MoveTo(100);
        _provider.RemoveReceiver(_receiver);
        _provider.AddReceiver(_receiver);
        _receiver.Commands.Clear();

        _control.MoveTo(200);
        _control.Up(MouseButtons.Right, 200);

        _receiver.Commands.Should().BeEmpty(because: "releasing the button of a discarded drag is neither navigation nor a click");
    }

    [Fact]
    public void ContinuesDragWhileThereAreOtherReceivers()
    {
        var otherReceiver = new RecordingReceiver();
        _provider.AddReceiver(otherReceiver);

        _control.Down(MouseButtons.Right);
        _provider.RemoveReceiver(otherReceiver);
        _control.MoveTo(100);

        _receiver.Commands.Should().Equal("Navigate");
    }

    [Fact]
    public void IgnoresReleaseOfButtonPressedWithoutReceivers()
    {
        _provider.RemoveReceiver(_receiver);
        _control.Down(MouseButtons.Left);
        _provider.AddReceiver(_receiver);
        _control.Up(MouseButtons.Left);

        _receiver.Commands.Should().BeEmpty();
    }
}
