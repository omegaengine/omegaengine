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
using OmegaEngine.Graphics.Shaders;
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

    [Fact]
    public void TextureViewMayBeLargerThanBackBuffer()
    {
        var size = new Size(1024, 1024);
        var lazyBody = Model.Box(Engine, XMaterial.Default, new(2, 2, 2));
        using var lazyScene = new Scene {Positionables = {lazyBody}};
        var lazyView = new LazyView(lazyScene, BuildCamera(), size) {BackgroundColor = Color.Blue};

        var body = Model.Box(Engine, XMaterial.Default, new(2, 2, 2));
        body.RequiredViews.Add(lazyView);
        using var scene = new Scene {Positionables = {body}};
        Engine.Views.Add(new View(scene, BuildCamera()) {ChildViews = {lazyView}});

        Render();

        body.RenderCount.Should().BeGreaterThan(0);
        lazyBody.RenderCount.Should().BeGreaterThan(0);
        lazyView.Camera.Size.Should().Be(size, "the projection must match the shape of the texture rather than the window");
    }

    [Fact]
    public void SupportViewKeepsProjectionOfTrimmedBaseView()
    {
        var body = Model.Box(Engine, XMaterial.Default, new(2, 2, 2));
        using var scene = new Scene {Positionables = {body}};
        var view = new View(scene, BuildCamera(), new(100, 0, 400, 400));
        Engine.Views.Add(view);
        view.SetupDepth();
        Engine.Effects.PostScreenEffects = true;

        var sizeWhileRendering = Size.Empty;
        view.PreRender += () => sizeWhileRendering = view.Camera.Size;

        Render();

        body.RenderCount.Should().Be(2, "both the view and its depth map should be rendered");
        sizeWhileRendering.Should().Be(new Size(Engine.RenderSize.Width - 100, Engine.RenderSize.Height), "the camera is shared between both views");
    }

    [Fact]
    public void SupportViewOfFullscreenViewFollowsResizedBackBuffer()
    {
        using var scene = new Scene();
        var view = new View(scene, BuildCamera());
        Engine.Views.Add(view);
        view.SetupDepth();
        Engine.Effects.PostScreenEffects = true;
        Render();

        var size = new Size(160, 120);
        Engine.Config = Engine.Config with {TargetSize = size};
        Render();

        var viewport = view.DepthView!.GetRenderTarget()!.Viewport;
        new Size(viewport.Width, viewport.Height).Should().Be(size);
    }

    [Fact]
    public void TransparentViewIsOutputAfterTurningOffPostScreenEffects()
    {
        using var scene = new Scene();
        var view = new View(scene, BuildCamera())
        {
            FullAlpha = 128,
            BackgroundColor = Color.White,
            PostShaders = {new PostColorCorrectionShader()}
        };
        Engine.Views.Add(new View(Color.Black));
        Engine.Views.Add(view);

        Engine.Effects.PostScreenEffects = true;
        Render();
        view.RenderedInLastFrame.Should().BeTrue();
        ReadBackBufferPixel().R.Should().BeGreaterThan(0);

        Engine.Effects.PostScreenEffects = false;
        Render();
        view.RenderedInLastFrame.Should().BeTrue();
        ReadBackBufferPixel().R.Should().BeInRange(100, 150, "the view must still be output without post-screen effects");
    }
}
