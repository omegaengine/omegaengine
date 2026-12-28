/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System.Linq;
using AwesomeAssertions;
using OmegaEngine.Graphics.Cameras;
using Xunit;

namespace OmegaEngine.Graphics.Renderables;

/// <summary>
/// Contains test methods for <see cref="Water"/>.
/// </summary>
public class WaterTest : EngineTestBase
{
    private View AddView(Scene scene)
    {
        var view = new View(scene, new ArcballCamera());
        Engine.Views.Add(view);
        return view;
    }

    private Water BuildWater(View view, double height = 0)
    {
        var water = new Water(Engine, new(10, 10)) {Position = new(0, height, 0)};
        water.SetupChildViews(view);
        return water;
    }

    [Fact]
    public void DisposeRemovesViews()
    {
        using var scene = new Scene();
        var view = AddView(scene);

        for (int i = 0; i < 5; i++)
        {
            var water = BuildWater(view, height: i);
            var childViews = view.ChildViews.ToList();
            childViews.Should().HaveCount(2);

            water.Dispose();
            childViews.Should().OnlyContain(x => x.IsDisposed);
            view.ChildViews.Should().BeEmpty();
        }

        Engine.WaterViewSources.Should().BeEmpty();
    }

    [Fact]
    public void DisposeKeepsViewsStillInUse()
    {
        using var scene = new Scene();
        var view = AddView(scene);
        var water1 = BuildWater(view);
        var water2 = BuildWater(view);
        view.ChildViews.Should().HaveCount(2, "waters at the same height share their views");

        water1.Dispose();
        view.ChildViews.Should().HaveCount(2).And.OnlyContain(x => !x.IsDisposed);

        water2.Dispose();
        view.ChildViews.Should().BeEmpty();
    }

    [Fact]
    public void BaseViewCanBeDisposedFirst()
    {
        using var scene = new Scene();
        var view = AddView(scene);
        var water1 = BuildWater(view, height: 1);
        var water2 = BuildWater(view, height: 2);
        var childViews = view.ChildViews.ToList();

        Engine.Views.Remove(view);
        view.Dispose();
        childViews.Should().HaveCount(4).And.OnlyContain(x => x.IsDisposed);
        view.ChildViews.Should().BeEmpty();
        Engine.WaterViewSources.Should().BeEmpty();

        water1.Invoking(x => x.Dispose()).Should().NotThrow();
        water2.Invoking(x => x.Dispose()).Should().NotThrow();
    }

    [Fact]
    public void ChildViewCanBeDisposedDirectly()
    {
        using var scene = new Scene();
        var view = AddView(scene);
        var water = BuildWater(view);

        view.ChildViews.First().Invoking(x => x.Dispose()).Should().NotThrow();
        view.ChildViews.Should().BeEmpty();
        Engine.WaterViewSources.Should().BeEmpty();

        water.Invoking(x => x.Dispose()).Should().NotThrow();
    }
}
