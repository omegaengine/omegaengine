/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using AwesomeAssertions;
using OmegaEngine.Foundation.Geometry;
using OmegaEngine.Graphics.Cameras;
using OmegaEngine.Graphics.LightSources;
using System.Numerics;
using BoundingSphere = Vortice.Mathematics.BoundingSphere;
using Xunit;

namespace OmegaEngine.Graphics.Renderables;

public class PositionableRenderableTest : EngineTestBase
{
    [Fact]
    public void FloatingBoundingSphereFollowsPosition()
    {
        using var model = Model.Box(Engine, XMaterial.Default, new(2, 2, 2));

        model.Position = new(10, 5, -3);

        var center = model.FloatingBoundingSphere!.Value.Center;
        center.X.Should().BeApproximately(10, 0.001f);
        center.Y.Should().BeApproximately(5, 0.001f);
        center.Z.Should().BeApproximately(-3, 0.001f);
    }

    [Fact]
    public void ScalingRecalculatesFloatingBoundingSphere()
    {
        using var model = Model.Box(Engine, XMaterial.Default, new(2, 2, 2));
        float originalRadius = model.FloatingBoundingSphere!.Value.Radius;

        model.SetScale(3);

        model.FloatingBoundingSphere!.Value.Radius.Should().NotBe(originalRadius);
    }

    [Fact]
    public void MinScreenSizeDistanceKeepsNaturalSizeWhenClose()
    {
        using var model = Model.Box(Engine, XMaterial.Default, new(2, 2, 2));
        float originalRadius = model.FloatingBoundingSphere!.Value.Radius;

        model.MinScreenSizeDistance = 100;

        // Camera closer than MinScreenSizeDistance: the factor is clamped to 1, so no scaling occurs
        var camera = new ArcballCamera {Radius = 50, Size = new Size(800, 600)};
        model.IsVisible(camera);

        model.FloatingBoundingSphere!.Value.Radius.Should().BeApproximately(originalRadius, 0.001f);
    }

    [Fact]
    public void MinScreenSizeDistanceScalesUpWhenFar()
    {
        using var model = Model.Box(Engine, XMaterial.Default, new(2, 2, 2));
        float originalRadius = model.FloatingBoundingSphere!.Value.Radius;

        model.MinScreenSizeDistance = 100;

        // Camera at twice MinScreenSizeDistance: factor = distance / MinScreenSizeDistance = 2
        var camera = new ArcballCamera {Radius = 200, Size = new Size(800, 600)};
        model.IsVisible(camera);

        model.FloatingBoundingSphere!.Value.Radius.Should().BeApproximately(originalRadius * 2, 0.001f);
    }

    [Fact]
    public void MinScreenSizeDistanceIsIgnoredWhileTheBodyHasChildren()
    {
        using var model = Model.Box(Engine, XMaterial.Default, new(2, 2, 2));
        float originalRadius = model.FloatingBoundingSphere!.Value.Radius;

        model.MinScreenSizeDistance = 100;
        var camera = new ArcballCamera {Radius = 200, Size = new Size(800, 600)};
        model.IsVisible(camera);
        model.FloatingBoundingSphere!.Value.Radius.Should().BeApproximately(originalRadius * 2, 0.001f);

        // Minimum screen size is a leaf-only camera effect, so it must stop applying once the body becomes a parent
        using var child = new Pivot();
        model.Children.Add(child);
        model.IsVisible(camera);
        model.FloatingBoundingSphere!.Value.Radius.Should().BeApproximately(originalRadius, 0.001f);

        // ... and start applying again once it is a leaf again
        model.Children.Remove(child);
        model.IsVisible(camera);
        model.FloatingBoundingSphere!.Value.Radius.Should().BeApproximately(originalRadius * 2, 0.001f);
    }

    /// <summary>
    /// Returns where the <paramref name="model"/>'s origin is actually rendered when looked at with the <paramref name="camera"/>.
    /// </summary>
    private static DoubleVector3 GetRenderedPosition(Model model, Camera camera, float? distanceCompressionStart)
    {
        model.IsVisible(camera, distanceCompressionStart);
        var transform = model.RenderTransform;
        return new(transform.M41, transform.M42, transform.M43);
    }

    /// <summary>
    /// Returns how far from the <paramref name="camera"/> the <paramref name="model"/>'s origin is actually rendered.
    /// </summary>
    private static double GetRenderedDistance(Model model, Camera camera, float? distanceCompressionStart)
        => (GetRenderedPosition(model, camera, distanceCompressionStart) - camera.Position).Length();

    /// <summary>
    /// Returns by how much the <paramref name="model"/> is scaled around the <paramref name="camera"/> by distance compression.
    /// </summary>
    private static double GetRenderedScaling(Model model, Camera camera, float? distanceCompressionStart)
        => GetRenderedDistance(model, camera, distanceCompressionStart) / (model.WorldPosition - camera.Position).Length();

    /// <summary>
    /// Returns how far from the <paramref name="camera"/> the surface of the <paramref name="sphere"/> is, without distance compression.
    /// </summary>
    private static double GetSurfaceDistance(BoundingSphere sphere, Camera camera)
        => (new DoubleVector3(sphere.Center.X, sphere.Center.Y, sphere.Center.Z) - camera.Position).Length() - sphere.Radius;

    /// <summary>
    /// A sphere whose bounding sphere has exactly the given <paramref name="radius"/>.
    /// </summary>
    private Model Sphere(float radius)
        => Model.Sphere(Engine, XMaterial.Default, radius, slices: 8, stacks: 8);

    /// <summary>
    /// Returns the distance from the camera a <paramref name="distance"/> beyond <paramref name="maxDistance"/> is pulled in to, far short of the far clip plane.
    /// </summary>
    private static double PullIn(double distance, double maxDistance)
        => maxDistance * (1 + Math.Log(distance / maxDistance));

    /// <summary>
    /// A far clip plane far enough away for <see cref="PullIn"/> to hold.
    /// </summary>
    private const float DistantFarClip = 1e12f;

    [Fact]
    public void DistanceCompressionKeepsDistancesInOrder()
    {
        using var model = Sphere(radius: 10);

        var near = new ArcballCamera {Radius = 1010, FarClip = DistantFarClip, Size = new Size(800, 600)};
        var far = new ArcballCamera {Radius = 5010, FarClip = DistantFarClip, Size = new Size(800, 600)};

        GetRenderedDistance(model, near, 100).Should().BeApproximately(1010 * PullIn(1000, 100) / 1000, 0.01);
        GetRenderedDistance(model, far, 100).Should().BeApproximately(5010 * PullIn(5000, 100) / 5000, 0.01);
    }

    [Fact]
    public void DistanceCompressionFollowsTheDistance()
    {
        using var model = Sphere(radius: 10);

        var camera = new ArcballCamera {Radius = 5010, FarClip = DistantFarClip, Size = new Size(800, 600)};
        GetRenderedDistance(model, camera, 100).Should().BeApproximately(5010 * PullIn(5000, 100) / 5000, 0.01);
        GetRenderedDistance(model, camera, 1_000).Should().BeApproximately(5010 * PullIn(5000, 1_000) / 5000, 0.01);
    }

    [Fact]
    public void DistanceCompressionApproachesFarClip()
    {
        using var model = Sphere(radius: 10);

        double previousSurfaceDistance = 100;
        foreach (float radius in new[] {10_000f, 100_000f, 10_000_000f})
        {
            var camera = new ArcballCamera {MaxRadius = radius, Radius = radius, FarClip = 1_000, Size = new Size(800, 600)};
            double scaling = GetRenderedScaling(model, camera, 100);

            // Still in order, but the far side never reaches the far clip plane
            double surfaceDistance = (radius - 10) * scaling;
            surfaceDistance.Should().BeGreaterThan(previousSurfaceDistance);
            ((radius + 10) * scaling).Should().BeLessThan(camera.FarClip);
            previousSurfaceDistance = surfaceDistance;
        }
    }

    [Fact]
    public void DistanceCompressionKeepsTheFarSideWithinFarClip()
    {
        using var model = Sphere(radius: 500);

        // Pulling the surface in to at least 950 would put the far side at 5500 * 950 / 4500 > 1000, so it is pulled in further
        var camera = new ArcballCamera {Radius = 5_000, FarClip = 1_000, Size = new Size(800, 600)};
        double scaling = GetRenderedScaling(model, camera, 950);
        (5_500 * scaling).Should().BeLessThanOrEqualTo(camera.FarClip);
        (4_500 * scaling).Should().BeLessThan(950);
    }

    [Fact]
    public void DistanceCompressionMeasuresMinScreenSizeLeaves()
    {
        using var model = Sphere(radius: 10);
        model.MinScreenSizeDistance = 100;

        // Scaled up by 10_000 / 100 for its minimum screen size, so the surface is 9_000 away
        var camera = new ArcballCamera {Radius = 10_000, FarClip = DistantFarClip, Size = new Size(800, 600)};
        GetRenderedDistance(model, camera, 1_000).Should().BeApproximately(10_000 * PullIn(9_000, 1_000) / 9_000, 0.01);
    }

    [Fact]
    public void DistanceCompressionLeavesCloseRenderablesAlone()
    {
        using var model = Sphere(radius: 10);

        // The center is beyond the distance, but the surface is not
        var camera = new ArcballCamera {Radius = 105, Size = new Size(800, 600)};
        GetRenderedDistance(model, camera, 100).Should().BeApproximately(105, 0.01);
    }

    [Fact]
    public void DistanceCompressionOffLeavesRenderablesAlone()
    {
        using var model = Sphere(radius: 10);

        var camera = new ArcballCamera {Radius = 5_000, FarClip = 1_000, Size = new Size(800, 600)};
        GetRenderedDistance(model, camera, null).Should().BeApproximately(5_000, 0.01);
        model.IsVisible(camera, null).Should().BeFalse("it is still culled by the far clip plane");
    }

    [Fact]
    public void DistanceCompressionMovesPointLightsAlong()
    {
        using var model = Sphere(radius: 10);
        var light = new PointLight {Position = new(500, 3_000, -200), Attenuation = new(constant: 1, linear: 0.01f, quadratic: 0.0001f)};

        var camera = new ArcballCamera {Radius = 5010, FarClip = DistantFarClip, Size = new Size(800, 600)};
        var renderedPosition = GetRenderedPosition(model, camera, 100);
        var scaledLight = (PointLight)model.ApplyDistanceCompression([light])[0];

        var actualDelta = light.Position - model.WorldPosition;
        var renderedDelta = scaledLight.Position - renderedPosition;
        renderedDelta.Length().Should().BeLessThan(actualDelta.Length(), "the light is pulled in along with the model");

        // Lit from the same direction ...
        (renderedDelta * (1 / renderedDelta.Length()) - actualDelta * (1 / actualDelta.Length())).Length().Should().BeLessThan(1e-6);

        // ... and with the same intensity as at the actual position
        scaledLight.Attenuation.Apply((float)renderedDelta.Length()).Should().BeApproximately(light.Attenuation.Apply((float)actualDelta.Length()), 1e-6f);
        scaledLight.Range.Should().BeApproximately(light.Range * (float)GetRenderedScaling(model, camera, 100), 0.01f);
    }

    [Fact]
    public void DistanceCompressionLeavesLightsAloneWhileClose()
    {
        using var model = Sphere(radius: 10);
        IReadOnlyList<LightSource> lights = [new PointLight {Position = new(500, 3_000, -200)}, new DirectionalLight()];

        var camera = new ArcballCamera {Radius = 50, Size = new Size(800, 600)};
        model.IsVisible(camera, 100);

        model.ApplyDistanceCompression(lights).Should().BeSameAs(lights);
    }

    [Fact]
    public void DistanceCompressionLeavesDirectionalLightsAlone()
    {
        using var model = Sphere(radius: 10);
        IReadOnlyList<LightSource> lights = [new DirectionalLight()];

        var camera = new ArcballCamera {Radius = 5010, FarClip = DistantFarClip, Size = new Size(800, 600)};
        model.IsVisible(camera, 100);

        model.ApplyDistanceCompression(lights).Should().BeSameAs(lights);
    }

    [Fact]
    public void DistanceCompressionPullsInTheWholeSubtreeAlike()
    {
        using var parent = new Pivot();
        using var center = Sphere(radius: 10);
        using var offCenter = Sphere(radius: 10);
        offCenter.Position = new(0, 300, 0);
        parent.Children.Add(center);
        parent.Children.Add(offCenter);

        var camera = new ArcballCamera {Radius = 5_000, FarClip = 1_000, Size = new Size(800, 600)};
        var renderedCenter = GetRenderedPosition(center, camera, 100);
        var renderedOffCenter = GetRenderedPosition(offCenter, camera, 100);

        // Both children are scaled around the camera by the same factor, so they keep their places relative to each other
        double scaling = (renderedCenter - camera.Position).Length() / 5_000;
        (renderedOffCenter - renderedCenter).Length().Should().BeApproximately(300 * scaling, 0.001);

        // Measured to the surface of the sphere enclosing both children, not to either child
        var subtree = parent.SubtreeBoundingSphere!.Value;
        double surfaceDistance = GetSurfaceDistance(subtree, camera);
        (surfaceDistance * scaling).Should().BeGreaterThan(100);
        ((surfaceDistance + 2 * subtree.Radius) * scaling).Should().BeLessThan(camera.FarClip);

        // Pulled in from beyond the far clip plane
        center.IsVisible(camera, 100).Should().BeTrue();
        offCenter.IsVisible(camera, 100).Should().BeTrue();
        parent.SubtreeInFrustum(camera, 100).Should().BeTrue();
    }

    [Fact]
    public void DistanceCompressionPullsInSubtreeSurface()
    {
        using var parent = new Pivot();
        using var center = Sphere(radius: 10);
        using var offCenter = Sphere(radius: 10);
        offCenter.Position = new(0, 300, 0);
        parent.Children.Add(center);
        parent.Children.Add(offCenter);

        // The pulled-in scaling is cached per ancestor, so check it follows the camera
        foreach (float radius in new[] {5_000f, 10_000f})
        {
            var camera = new ArcballCamera {Radius = radius, FarClip = DistantFarClip, Size = new Size(800, 600)};
            double scaling = GetRenderedScaling(center, camera, 100);
            GetRenderedScaling(offCenter, camera, 100).Should().BeApproximately(scaling, 1e-6);
            double surfaceDistance = GetSurfaceDistance(parent.SubtreeBoundingSphere!.Value, camera);
            (surfaceDistance * scaling).Should().BeApproximately(PullIn(surfaceDistance, 100), 0.01);
        }
    }

    [Fact]
    public void DistanceCompressionAppliesOnceToNestedRenderables()
    {
        using var parent = new Pivot();
        using var child = Sphere(radius: 10);
        parent.Children.Add(child);

        // The root pulls in its whole subtree, measured to the child's surface 9_990 away; the child adds nothing on top
        var camera = new ArcballCamera {Radius = 10_000, FarClip = DistantFarClip, Size = new Size(800, 600)};
        GetRenderedScaling(child, camera, 100).Should().BeApproximately(PullIn(9_990, 100) / 9_990, 1e-6);
    }

    [Fact]
    public void DistanceCompressionDisablesFarClipCulling()
    {
        using var root = new Pivot();
        using var middle = Sphere(radius: 10);
        using var leaf = Sphere(radius: 10);
        root.Children.Add(middle);
        middle.Children.Add(leaf);

        var camera = new ArcballCamera {Radius = 5_000, FarClip = 1_000, Size = new Size(800, 600)};
        middle.SubtreeInFrustum(camera, null).Should().BeFalse();
        leaf.IsVisible(camera, null).Should().BeFalse();

        // The root pulls in its entire subtree
        middle.SubtreeInFrustum(camera, 100).Should().BeTrue();
        leaf.IsVisible(camera, 100).Should().BeTrue();
    }

    [Fact]
    public void DistanceCompressionAppliesToParentsAndTheirChildren()
    {
        using var parent = Sphere(radius: 10);
        using var child = Sphere(radius: 10);
        child.Position = new(0, 300, 0);
        parent.Children.Add(child);

        var camera = new ArcballCamera {Radius = 10_000, FarClip = 100_000, Size = new Size(800, 600)};
        var renderedParent = GetRenderedPosition(parent, camera, 100);
        var renderedChild = GetRenderedPosition(child, camera, 100);

        // The parent is no leaf, but is pulled in all the same, together with its child
        double scaling = (renderedParent - camera.Position).Length() / 10_000;
        scaling.Should().BeLessThan(0.1);
        (renderedChild - renderedParent).Length().Should().BeApproximately(300 * scaling, 0.001);
    }

    [Fact]
    public void DistanceCompressionIsPreciseFarFromTheWorldOrigin()
    {
        using var parent = Sphere(radius: 10);
        using var child = Sphere(radius: 10);
        child.Position = new(0, 300, 0);
        parent.Children.Add(child);
        parent.Position = new(1e9, 0, 0);

        // Far beyond what single precision can resolve to within 0.01, so this only holds if the floating origin is applied in double precision
        var camera = new ArcballCamera {Target = parent.Position, Radius = 10_000, FarClip = DistantFarClip, Size = new Size(800, 600)};
        parent.SetFloatingOrigin(camera);

        // Measured to the surface of the sphere enclosing both, which lives in floating space just like the camera here
        var subtree = parent.SubtreeBoundingSphere!.Value;
        double surfaceDistance = Vector3.Distance(subtree.Center, parent.ApplyFloatingOriginTo(camera.Position)) - subtree.Radius;
        double scaling = PullIn(surfaceDistance, 100) / surfaceDistance;

        // Scaled around the camera, far away from the world origin
        foreach (var model in new[] {parent, child})
        {
            var expected = (DoubleVector3)model.ApplyFloatingOriginTo(camera.Position + (model.WorldPosition - camera.Position) * scaling);
            (GetRenderedPosition(model, camera, 100) - expected).Length().Should().BeLessThan(0.01);
        }
    }

    [Fact]
    public void DistanceCompressionKeepsOrderForChildrenFarFromTheirRoot()
    {
        // The offsets cancel each other out, so the child sits right at the world origin
        using var root = new Pivot {Position = new(-1.5e11, 0, 0)};
        using var far = Sphere(radius: 100);
        far.Position = new(1.5e11, 0, 0);
        root.Children.Add(far);

        var camera = new ArcballCamera {MaxRadius = 1e6f, Radius = 1e6f, FarClip = 200_000, Size = new Size(800, 600)};
        using var near = Sphere(radius: 100);
        near.Position = camera.Position * 0.5;

        GetRenderedDistance(far, camera, 100_000).Should().BeGreaterThan(GetRenderedDistance(near, camera, 100_000), "it is twice as far away");
    }

    [Fact]
    public void ChildrenAreCulledIndependentlyOfTheirParent()
    {
        using var parent = new Pivot();
        using var child = Model.Box(Engine, XMaterial.Default, new(4, 4, 4));
        parent.Children.Add(child);

        var camera = new ArcballCamera
        {
            Radius = 20,
            NearClip = 1,
            FarClip = 100,
            Size = new Size(800, 600)
        };

        child.IsVisible(camera).Should().BeTrue();

        // Moving the parent takes the child out of the frustum, even though the child's own position is unchanged
        parent.Position = new(0, 0, 10_000);
        child.IsVisible(camera).Should().BeFalse();
    }

    [Fact]
    public void IsVisibleIsFalseWhenHiddenOrFullyTransparent()
    {
        using var model = Model.Box(Engine, XMaterial.Default);
        var camera = new ArcballCamera {Radius = 20, Size = new Size(800, 600)};

        model.Visible = false;
        model.IsVisible(camera).Should().BeFalse();

        model.Visible = true;
        model.Alpha = EngineState.Invisible;
        model.IsVisible(camera).Should().BeFalse();
    }

    [Fact]
    public void ReassigningSurfaceShaderDoesNotAccumulateChildren()
    {
        using var model = Model.Box(Engine, XMaterial.Default);
        int childCount = model.RegisteredChildCount;

        for (int i = 0; i < 100; i++)
            model.SurfaceShader = Engine.DefaultShader;
        model.RegisteredChildCount.Should().Be(childCount, "assigning the current shader again is a no-op");

        model.SurfaceShader = null;
        model.RegisteredChildCount.Should().Be(childCount - 1, "the replaced shader must no longer be referenced");

        model.SurfaceShader = Engine.DefaultShader;
        model.RegisteredChildCount.Should().Be(childCount);
    }

    [Fact]
    public void IsVisibleAppliesFrustumCulling()
    {
        using var model = Model.Box(Engine, XMaterial.Default, new(4, 4, 4));
        var camera = new ArcballCamera
        {
            Radius = 20,
            NearClip = 1,
            FarClip = 100,
            Size = new Size(800, 600)
        };

        // The model sits at the origin, well within the camera's near/far clip range
        model.Position = new();
        model.IsVisible(camera).Should().BeTrue();

        // Moving it far beyond the far clip plane must cull it
        model.Position = new(0, 0, 10_000);
        model.IsVisible(camera).Should().BeFalse();
    }
}
