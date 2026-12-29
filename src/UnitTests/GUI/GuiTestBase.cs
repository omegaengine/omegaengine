/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Windows.Forms;
using NanoByte.Common.Native;
using OmegaEngine;
using OmegaGUI.Model;
using Xunit;

namespace OmegaGUI;

/// <summary>
/// Base class for tests that need a live <see cref="OmegaGUI.GuiManager"/>.
/// </summary>
[Collection("GUI")] // Prevents tests from running in parallel, since D3DX crashes when creating fonts on multiple threads
public abstract class GuiTestBase : EngineTestBase
{
    /// <summary>The GUI system under test.</summary>
    protected GuiManager GuiManager { get; }

    protected GuiTestBase()
    {
        GuiManager = new(Engine);
    }

    /// <summary>
    /// Shows a dialog containing the specified controls. It is closed automatically at the end of the test.
    /// </summary>
    protected DialogPresenter Show(params Model.Control[] controls)
    {
        var dialog = new Dialog();
        foreach (var control in controls) dialog.Controls.Add(control);
        return Show(dialog);
    }

    /// <summary>
    /// Shows a dialog. It is closed automatically at the end of the test.
    /// </summary>
    protected DialogPresenter Show(Dialog dialog)
    {
        var presenter = new DialogPresenter(GuiManager, dialog);
        presenter.Show();
        return presenter;
    }

    /// <summary>
    /// Presses and releases a key while a control has the focus.
    /// </summary>
    protected static void PressKey(Model.Control control, Keys key)
    {
        control.ControlModel!.HandleKeyboard(WindowMessage.KeyDown, (IntPtr)key, IntPtr.Zero);
        control.ControlModel.HandleKeyboard(WindowMessage.KeyUp, (IntPtr)key, IntPtr.Zero);
    }

    public override void Dispose()
    {
        GuiManager.Dispose();
        base.Dispose();
    }
}
