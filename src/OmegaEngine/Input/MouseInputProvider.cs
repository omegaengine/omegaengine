/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using OmegaEngine.Foundation.Geometry;
using static OmegaEngine.Input.NavigationAxis;

namespace OmegaEngine.Input;

/// <summary>
/// Processes mouse events into higher-level navigational commands.
/// </summary>
public class MouseInputProvider : InputProvider
{
    /// <summary>
    /// Controls which mouse button does what.
    /// </summary>
    public MouseInputScheme Scheme { get; set; } = MouseInputScheme.Scene;

    /// <summary>
    /// The number of pixels the mouse may move while pressed to still be considered a click.
    /// </summary>
    public int ClickAccuracy { get; set; } = 10;

    /// <summary>
    /// Invert the mouse axes.
    /// </summary>
    public bool InvertMouse { get; set; }

    /// <summary>
    /// A factor used to scale mouse cursor input.
    /// </summary>
    public double CursorSensitivity { get; set; } = 0.1;

    /// <summary>
    /// A factor used to scale mouse wheel input.
    /// </summary>
    public double WheelSensitivity { get; set; } = 0.08;

    /// <summary>
    /// The approximate time over which mouse wheel input is spread out to smooth it. <see cref="TimeSpan.Zero"/> to apply wheel input immediately.
    /// </summary>
    public TimeSpan WheelSmoothing { get; set; } = TimeSpan.FromMilliseconds(150);

    /// <summary>The control receiving the mouse events.</summary>
    private readonly Control _control;

    /// <summary>A timer that continuously raises events while there is still smoothed mouse wheel input to apply.</summary>
    private readonly Timer _timerWheel = new() {Interval = 10};

    /// <summary>
    /// Starts monitoring and processing mouse events received by a specific control.
    /// </summary>
    /// <param name="control">The control receiving the mouse events.</param>
    public MouseInputProvider(Control control)
    {
        _control = control ?? throw new ArgumentNullException(nameof(control));

        // Start tracking input events
        _control.MouseDown += MouseDown;
        _control.MouseMove += MouseMove;
        _control.MouseUp += MouseUp;
        _control.MouseWheel += MouseWheel;
        _control.MouseDoubleClick += MouseDoubleClick;
        _control.LostFocus += LostFocus;
        // Note: _control.MouseClick is useless since on a render target without any child controls even drags would be considered clicks

        _timerWheel.Tick += WheelTick;
    }

    /// <summary>The original location of the mouse when the button was pressed.</summary>
    private Point _origMouseLoc;

    /// <summary>The location of the mouse the last time <see cref="Control.MouseMove"/> was raised.</summary>
    private Point _lastMouseLoc;

    /// <summary>The distance the mouse cursor has traveled since the button was pressed.</summary>
    private Size _totalMouseDelta;

    private MouseButtons _pressedButtons;
    private bool _isDragging;

    /// <summary>Whether the mouse was dragged at any point since the first of the currently pressed buttons was pressed.</summary>
    private bool _hasDragged;

    private InputAction? _activeAction;

    private bool _cursorCaptured;
    private Point _cursorCapturePos;
    private bool _ignoreMouseMove;

    private void CaptureCursor()
    {
        if (_cursorCaptured) return;

        _cursorCapturePos = Cursor.Position;
        Cursor.Hide();
        _cursorCaptured = true;
    }

    private void ReleaseCursor()
    {
        if (!_cursorCaptured) return;

        Cursor.Position = _cursorCapturePos;
        Cursor.Show();
        _cursorCaptured = false;
    }

    private void ForceReleaseCursor()
    {
        _isDragging = false;
        _activeAction = null;
        _pressedButtons = MouseButtons.None;
        ReleaseCursor();
    }

    /// <inheritdoc/>
    public override void RemoveReceiver(IInputReceiver receiver)
    {
        base.RemoveReceiver(receiver);

        // Don't keep the cursor hidden while nobody is listening
        if (!HasReceivers) ForceReleaseCursor();
    }

    private void MouseDown(object sender, MouseEventArgs e)
    {
        if (!HasReceivers) return;

        // Pressing another button ends an area selection in progress
        if (_isDragging && _activeAction is AreaSelection)
            OnAreaSelection(new(_origMouseLoc, _totalMouseDelta), done: true, accumulate: Control.ModifierKeys.HasFlag(Keys.Control));

        if (_pressedButtons == MouseButtons.None) _hasDragged = false;
        _pressedButtons |= e.Button;
        _activeAction = _pressedButtons switch
        {
            MouseButtons.Left => Scheme.LeftDrag,
            MouseButtons.Right => Scheme.RightDrag,
            MouseButtons.Middle or MouseButtons.Left | MouseButtons.Right => Scheme.MiddleDrag,
            _ => null
        };

        _origMouseLoc = _lastMouseLoc = e.Location;
        _totalMouseDelta = default;
        _isDragging = false;
    }

    private void MouseMove(object sender, MouseEventArgs e)
    {
        if (_ignoreMouseMove || !HasReceivers) return;
        OnHover(e.Location);

        if (_pressedButtons == MouseButtons.None)
        {
            _lastMouseLoc = e.Location;
            return;
        }

        var delta = new Size(e.X - _lastMouseLoc.X, e.Y - _lastMouseLoc.Y);
        _totalMouseDelta += delta;

        if (!_isDragging &&
            (Math.Abs(_totalMouseDelta.Width) > ClickAccuracy ||
             Math.Abs(_totalMouseDelta.Height) > ClickAccuracy))
        {
            _isDragging = _hasDragged = true;

            if (_activeAction is Navigation { CaptureCursor: true })
                CaptureCursor();
        }

        switch (_activeAction)
        {
            case AreaSelection when _isDragging:
                OnAreaSelection(new(_origMouseLoc, _totalMouseDelta), done: false, accumulate: Control.ModifierKeys.HasFlag(Keys.Control));
                break;

            case Navigation nav when _isDragging:
                ApplyNavigation(nav, delta);
                break;
        }

        if (_cursorCaptured)
        {
            // Only warp if the cursor actually moved away.
            // Some platforms (e.g., Wine/Proton) report every warp as another mouse move, even onto the current position.
            // Warping unconditionally would then flood the message queue and starve the idle-driven render loop.
            if (Cursor.Position != _cursorCapturePos)
            {
                // Prevent infinite recursion
                _ignoreMouseMove = true;

                // Snap back to original position
                Cursor.Position = _cursorCapturePos;

                _ignoreMouseMove = false;
            }
            _lastMouseLoc = _control.PointToClient(_cursorCapturePos);
        }
        else _lastMouseLoc = e.Location;
    }

    private void MouseUp(object sender, MouseEventArgs e)
    {
        // Ignore buttons whose press was not tracked, e.g. because there were no receivers at the time
        if (!_pressedButtons.HasFlag(e.Button)) return;

        _pressedButtons &= ~e.Button;
        bool accumulate = Control.ModifierKeys.HasFlag(Keys.Control);

        if (_pressedButtons == MouseButtons.None)
        {
            if (_isDragging && _activeAction is AreaSelection)
                OnAreaSelection(new(_origMouseLoc, _totalMouseDelta), done: true, accumulate);
            else if (!_hasDragged)
            { // The mouse didn't move more than a click, so this is a click
                if (e.Button == MouseButtons.Left) OnClick(e, accumulate);
                else if (e.Button == MouseButtons.Right) OnClick(e, accumulate: true);
            }

            _isDragging = false;
            _activeAction = null;
            _totalMouseDelta = default;
            ReleaseCursor();
        }
    }

    private void ApplyNavigation(Navigation nav, Size delta)
    {
        var translation = new DoubleVector3();
        var rotation = new DoubleVector3();

        ApplyAxis(nav.X, delta.Width);
        ApplyAxis(nav.Y, delta.Height);

        OnNavigate(translation, rotation);

        void ApplyAxis(NavigationAxis axis, int value)
        {
            double v = InvertMouse ? -value : value;
            if (nav.ViewportScaling)
                v *= 100f / Math.Max(_control.ClientSize.Width, _control.ClientSize.Height);

            switch (axis)
            {
                case TranslationX:
                    translation.X += CursorSensitivity * -v;
                    break;
                case TranslationY:
                    translation.Y += CursorSensitivity * +v;
                    break;
                case TranslationZ:
                    translation.Z += WheelSensitivity * -v;
                    break;
                case RotationX:
                    rotation.X += CursorSensitivity * +v;
                    break;
                case RotationY:
                    rotation.Y += CursorSensitivity * -v;
                    break;
                case RotationZ:
                    rotation.Z += CursorSensitivity * +v;
                    break;
            }
        }
    }

    /// <summary>Mouse wheel translation that has been received but not yet applied.</summary>
    private double _pendingWheel;

    /// <summary>Measures the time since the last <see cref="WheelTick"/>.</summary>
    private readonly Stopwatch _wheelStopwatch = new();

    private void MouseWheel(object sender, MouseEventArgs e)
    {
        double value = WheelSensitivity * e.Delta;
        if (WheelSmoothing <= TimeSpan.Zero)
        {
            OnNavigate(translation: new(0, 0, value));
            return;
        }

        _pendingWheel += value;
        if (!_timerWheel.Enabled)
        {
            _wheelStopwatch.Restart();
            _timerWheel.Enabled = true;
        }
    }

    private void WheelTick(object sender, EventArgs e)
    {
        // Exponential decay
        double fraction = 1 - Math.Exp(-3 * _wheelStopwatch.Elapsed.TotalMilliseconds / Math.Max(WheelSmoothing.TotalMilliseconds, 1));
        _wheelStopwatch.Restart();

        double step = _pendingWheel * fraction;
        _pendingWheel -= step;
        if (Math.Abs(_pendingWheel) < 0.01)
        { // Apply the negligible remainder right away
            step += _pendingWheel;
            StopWheel();
        }

        OnNavigate(translation: new(0, 0, step));
    }

    private void StopWheel()
    {
        _pendingWheel = 0;
        _timerWheel.Enabled = false;
        _wheelStopwatch.Reset();
    }

    private void MouseDoubleClick(object sender, MouseEventArgs e)
        => OnDoubleClick(e);

    private void LostFocus(object sender, EventArgs e)
    {
        ForceReleaseCursor();
        StopWheel();
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        { // This block will only be executed on manual disposal, not by Garbage Collection
            ForceReleaseCursor();

            // Stop tracking input events
            _control.MouseDown -= MouseDown;
            _control.MouseMove -= MouseMove;
            _control.MouseUp -= MouseUp;
            _control.MouseWheel -= MouseWheel;
            _control.MouseDoubleClick -= MouseDoubleClick;
            _control.LostFocus -= LostFocus;

            _timerWheel.Tick -= WheelTick;
            _timerWheel.Dispose();
        }
    }
}
