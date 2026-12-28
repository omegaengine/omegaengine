/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using NanoByte.Common.Storage;
using OmegaEngine.Foundation.Storage;
using OmegaEngine.Graphics.Shaders;
using SlimDX.Direct3D9;
using Xunit;

namespace OmegaEngine;

/// <summary>
/// Base class for tests that need a live <see cref="OmegaEngine.Engine"/> with a Direct3D 9 device.
/// </summary>
/// <remarks>Skips gracefully (rather than failing) in headless environments where no device is available.</remarks>
public abstract class EngineTestBase : IDisposable
{
    static EngineTestBase()
    {
        ContentManager.BaseDir = new DirectoryInfo(GetContentDir());

        // Always compile, rather than depending on and adding to the user's shader cache
        DynamicShader.Cache = null;
    }

    private static string GetContentDir([CallerFilePath] string thisFile = "")
        => Path.Combine(Paths.Parent(thisFile), "..", "..", "content");

    private sealed class InvisibleForm : Form
    {
        public InvisibleForm()
        {
            Size = new(320, 240);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            Opacity = 0;
        }

        protected override bool ShowWithoutActivation => true;
    }

    private readonly Form _form;

    /// <summary>The engine under test, backed by a hidden window.</summary>
    protected Engine Engine { get; }

    protected EngineTestBase()
    {
        Form? form = null;
        try
        {
            form = new InvisibleForm();
            _ = form.Handle; // Force handle creation
            Engine = new Engine(form, new EngineConfig {TargetSize = form.ClientSize});
            _form = form;
        }
        catch (Exception ex)
        {
            form?.Dispose();
            Assert.Skip($"No Direct3D 9 device available: {ex.Message}");
            throw; // Unreachable (Assert.Skip throws), but proves Engine and _form are assigned on all completing paths
        }
    }

    /// <summary>
    /// Renders a single frame.
    /// </summary>
    protected void Render(double elapsedGameTime = 0)
    {
        Engine.Target.Show(); // Nothing is rendered while the target is invisible
        Engine.Render(elapsedGameTime, noPresent: true);
    }

    /// <summary>
    /// Reads the top-left pixel of the back buffer.
    /// </summary>
    protected Color ReadBackBufferPixel()
    {
        var description = Engine.Device.GetBackBuffer(0, 0).Description;
        using var systemSurface = Surface.CreateOffscreenPlain(
            Engine.Device, description.Width, description.Height, description.Format, Pool.SystemMemory);
        Engine.Device.GetRenderTargetData(Engine.Device.GetBackBuffer(0, 0), systemSurface);

        var data = systemSurface.LockRectangle(LockFlags.ReadOnly).Data;
        try
        {
            return Color.FromArgb(data.Read<int>());
        }
        finally
        {
            systemSurface.UnlockRectangle();
        }
    }

    public virtual void Dispose()
    {
        Engine.Cache.Clean();
        Engine.Dispose();
        _form.Dispose();
    }
}
