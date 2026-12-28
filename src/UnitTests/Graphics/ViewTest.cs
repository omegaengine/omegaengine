/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System.Drawing;
using AwesomeAssertions;
using OmegaEngine.Graphics.Cameras;
using OmegaEngine.Graphics.Renderables;
using Xunit;

namespace OmegaEngine.Graphics;

/// <summary>
/// Contains test methods for <see cref="View"/>.
/// </summary>
public class ViewTest : EngineTestBase
{
    private static ArcballCamera BuildCamera() => new() {Radius = 20, NearClip = 1, FarClip = 100};

    [Fact]
    public void AreaCanBeSetBeforeEngine()
    {
        using var scene = new Scene();
        var view = new View(scene, BuildCamera(), new(10, 20, 100, 50));
        Engine.Views.Add(view);

        view.ViewportCenter.Should().Be(new Point(60, 45));
    }

    [Fact]
    public void AreaIsTrimmedToResizedBackBuffer()
    {
        using var scene = new Scene();
        var view = new View(scene, BuildCamera(), new(0, 0, 200, 200));
        Engine.Views.Add(view);
        view.ViewportCenter.Should().Be(new Point(100, 100));

        Engine.Config = Engine.Config with {TargetSize = new(160, 120)};
        Render();

        view.RenderedInLastFrame.Should().BeTrue();
        view.ViewportCenter.Should().Be(new Point(80, 60));
    }
}
