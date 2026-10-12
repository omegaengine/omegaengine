/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Drawing;
using AwesomeAssertions;
using OmegaEngine.Foundation.Geometry;
using OmegaEngine.Graphics.Cameras;
using System.Numerics;
using Vortice.Mathematics;
using Size = System.Drawing.Size;
using Xunit;

namespace OmegaEngine.Graphics.Renderables;

/// <summary>
/// Tests the render hierarchy built from <see cref="PositionableRenderable.Children"/>.
/// </summary>
/// <remarks>Uses <see cref="Pivot"/>s and <see cref="Probe"/>s, so none of this needs a Direct3D device.</remarks>
public class SceneGraphTest
{
    /// <summary>A renderable without geometry that has a bounding sphere, so it contributes to subtree bounds.</summary>
    private sealed class Probe : PositionableRenderable
    {
        public Probe(Vector3 center = default) => BoundingSphere = new(center, radius: 1);
    }

    private static void ShouldBe(DoubleVector3 actual, double x, double y, double z)
    {
        actual.X.Should().BeApproximately(x, 0.001);
        actual.Y.Should().BeApproximately(y, 0.001);
        actual.Z.Should().BeApproximately(z, 0.001);
    }

    private static void ShouldEnclose(PositionableRenderable subtree, BoundingSphere inner)
    {
        var sphere = subtree.SubtreeBoundingSphere ?? throw new InvalidOperationException("No subtree bounding sphere");
        (Vector3.Distance(sphere.Center, inner.Center) + inner.Radius).Should().BeLessThanOrEqualTo(sphere.Radius + 0.001f);
    }

    [Fact]
    public void ChildPositionIsRelativeToItsParent()
    {
        using var parent = new Pivot {Position = new(10, 0, 0)};
        using var child = new Pivot {Position = new(0, 5, 0)};
        parent.Children.Add(child);

        child.Position.Should().Be(new DoubleVector3(0, 5, 0), "the local position is kept as-is");
        ShouldBe(child.WorldPosition, 10, 5, 0);
    }

    [Fact]
    public void CompositionWorksAcrossThreeLevels()
    {
        using var root = new Pivot {Position = new(10, 0, 0)};
        using var middle = new Pivot {Position = new(0, 5, 0)};
        using var leaf = new Pivot {Position = new(0, 0, 3)};
        root.Children.Add(middle);
        middle.Children.Add(leaf);

        ShouldBe(leaf.WorldPosition, 10, 5, 3);
    }

    [Fact]
    public void ChildPositionIsRotatedByItsParent()
    {
        using var parent = new Pivot {Rotation = Quaternion.CreateFromYawPitchRoll((float)(Math.PI / 2), 0, 0)};
        using var child = new Pivot {Position = new(1, 0, 0)};
        parent.Children.Add(child);

        // A 90° yaw turns the parent's +X axis into the world's -Z axis
        ShouldBe(child.WorldPosition, 0, 0, -1);
    }

    [Fact]
    public void ChildPositionIsScaledByItsParent()
    {
        using var parent = new Pivot {Position = new(0, 100, 0), Scale = new(2, 2, 2)};
        using var child = new Pivot {Position = new(1, 0, 0)};
        parent.Children.Add(child);

        ShouldBe(child.WorldPosition, 2, 100, 0);
    }

    [Fact]
    public void MovingAParentMovesItsDescendants()
    {
        using var root = new Pivot();
        using var middle = new Pivot {Position = new(0, 5, 0)};
        using var leaf = new Pivot {Position = new(0, 0, 3)};
        root.Children.Add(middle);
        middle.Children.Add(leaf);

        // Read once, so any stale cache would be observable
        ShouldBe(leaf.WorldPosition, 0, 5, 3);

        root.Position = new(10, 0, 0);

        ShouldBe(leaf.WorldPosition, 10, 5, 3);
    }

    [Fact]
    public void ReparentingKeepsTheLocalTransform()
    {
        using var first = new Pivot {Position = new(10, 0, 0)};
        using var second = new Pivot {Position = new(100, 0, 0)};
        using var child = new Pivot {Position = new(1, 0, 0)};

        first.Children.Add(child);
        ShouldBe(child.WorldPosition, 11, 0, 0);

        second.Children.Add(child);

        first.Children.Should().BeEmpty("an element lives in exactly one collection");
        second.Children.Should().Equal(child);
        child.Position.Should().Be(new DoubleVector3(1, 0, 0), "the local position is kept, so the world position changes");
        ShouldBe(child.WorldPosition, 101, 0, 0);
    }

    [Fact]
    public void RemovingFromAParentMakesItARootAgain()
    {
        using var parent = new Pivot {Position = new(10, 0, 0)};
        using var child = new Pivot {Position = new(1, 0, 0)};
        parent.Children.Add(child);

        parent.Children.Remove(child).Should().BeTrue();

        ShouldBe(child.WorldPosition, 1, 0, 0);
    }

    [Fact]
    public void CyclesAreRejected()
    {
        using var grandParent = new Pivot();
        using var parent = new Pivot();
        using var child = new Pivot();
        grandParent.Children.Add(parent);
        parent.Children.Add(child);

        Assert.Throws<ArgumentException>(() => child.Children.Add(child));
        Assert.Throws<ArgumentException>(() => child.Children.Add(parent));
        Assert.Throws<ArgumentException>(() => child.Children.Add(grandParent));
    }

    [Fact]
    public void OnlyTheRootCarriesTheFloatingOrigin()
    {
        using var root = new Pivot {Position = new(10, 0, 0)};
        using var child = new Pivot {Position = new(0, 5, 0)};
        root.Children.Add(child);

        root.SetFloatingOrigin(new DoubleVector3(100, 0, 0));

        // The origin is applied exactly once, at the root
        root.GetFloatingPosition().X.Should().BeApproximately(-90, 0.001f);
        child.GetFloatingPosition().X.Should().BeApproximately(-90, 0.001f);
        child.GetFloatingPosition().Y.Should().BeApproximately(5, 0.001f);

        // Descendants read the root's origin instead of one of their own
        child.GetFloatingOrigin().Should().Be(new DoubleVector3(100, 0, 0));
    }

    [Fact]
    public void WorldPositionIsIndependentOfTheFloatingOrigin()
    {
        using var root = new Pivot {Position = new(10, 0, 0)};
        using var child = new Pivot {Position = new(0, 5, 0)};
        root.Children.Add(child);

        root.SetFloatingOrigin(new DoubleVector3(100, 200, 300));
        ShouldBe(child.WorldPosition, 10, 5, 0);

        root.SetFloatingOrigin(new DoubleVector3(-1000, 0, 7));
        ShouldBe(child.WorldPosition, 10, 5, 0);
    }

    [Fact]
    public void ToWorldResolvesLocalOffsets()
    {
        using var parent = new Pivot
        {
            Position = new(10, 0, 0),
            Rotation = Quaternion.CreateFromYawPitchRoll((float)(Math.PI / 2), 0, 0)
        };

        // A 90° yaw turns the parent's +X axis into the world's -Z axis
        ShouldBe(parent.ToWorld(new(1, 0, 0)), 10, 0, -1);
    }

    [Fact]
    public void SubtreeBoundsEncloseAllDescendants()
    {
        using var root = new Pivot {Position = new(10, 0, 0)};
        using var first = new Probe {Position = new(20, 0, 0)};
        using var second = new Probe {Position = new(0, -5, 3)};
        using var grandChild = new Probe {Position = new(0, 0, -30)};
        root.Children.Add(first);
        root.Children.Add(second);
        second.Children.Add(grandChild);

        ShouldEnclose(root, first.FloatingBoundingSphere!.Value);
        ShouldEnclose(root, second.FloatingBoundingSphere!.Value);
        ShouldEnclose(root, grandChild.FloatingBoundingSphere!.Value);
    }

    [Fact]
    public void MovingAGrandChildUpdatesTheRootsSubtreeBounds()
    {
        using var root = new Pivot();
        using var middle = new Pivot {Position = new(0, 5, 0)};
        using var leaf = new Probe();
        root.Children.Add(middle);
        middle.Children.Add(leaf);

        // Read once, so any stale cache would be observable
        ShouldEnclose(root, leaf.FloatingBoundingSphere!.Value);

        leaf.Position = new(100, 0, 0);

        ShouldEnclose(root, leaf.FloatingBoundingSphere!.Value);
    }

    [Fact]
    public void AddingAndRemovingChildrenUpdatesSubtreeBounds()
    {
        using var root = new Pivot();
        using var near = new Probe();
        using var far = new Probe {Position = new(50, 0, 0)};
        root.Children.Add(near);
        root.SubtreeBoundingSphere!.Value.Radius.Should().BeApproximately(1, 0.001f);

        root.Children.Add(far);
        ShouldEnclose(root, far.FloatingBoundingSphere!.Value);

        root.Children.Remove(far);
        root.SubtreeBoundingSphere!.Value.Radius.Should().BeApproximately(1, 0.001f);
    }

    [Fact]
    public void EmptyPivotsDoNotPreventCulling()
    {
        using var root = new Pivot();
        using var empty = new Pivot();
        using var leaf = new Probe();
        root.Children.Add(empty);
        root.Children.Add(leaf);

        empty.SubtreeBoundingSphere.Should().BeNull("there is nothing to enclose");
        ShouldEnclose(root, leaf.FloatingBoundingSphere!.Value);
    }

    [Fact]
    public void MinScreenSizeLeafMakesItsAncestorsUncullable()
    {
        using var root = new Pivot();
        using var leaf = new Probe();
        root.Children.Add(leaf);
        root.SubtreeBoundingSphere.Should().NotBeNull();

        leaf.MinScreenSizeDistance = 100;
        root.SubtreeBoundingSphere.Should().BeNull("minimum screen size scaling grows without bound as the camera moves away");

        leaf.MinScreenSizeDistance = null;
        root.SubtreeBoundingSphere.Should().NotBeNull();
    }

    [Fact]
    public void BillboardedLeafSubtreeBoundsAreCameraIndependent()
    {
        using var root = new Pivot {Position = new(10, 0, 0)};
        using var leaf = new Probe(center: new(3, 0, 0)) {Billboard = BillboardMode.Spherical};
        root.Children.Add(leaf);
        var expected = root.SubtreeBoundingSphere!.Value;

        leaf.IsVisible(new ArcballCamera {Radius = 20, Size = new Size(800, 600)});
        var firstCenter = leaf.FloatingBoundingSphere!.Value.Center;
        root.SubtreeBoundingSphere.Should().Be(expected, "the subtree bounds cover every possible billboard rotation");
        ShouldEnclose(root, leaf.FloatingBoundingSphere!.Value);

        leaf.IsVisible(new ArcballCamera {Radius = 20, Yaw = 90, Pitch = 45, Size = new Size(800, 600)});
        leaf.FloatingBoundingSphere!.Value.Center.Should().NotBe(firstCenter, "the billboard turns with the camera");
        root.SubtreeBoundingSphere.Should().Be(expected, "the subtree bounds cover every possible billboard rotation");
        ShouldEnclose(root, leaf.FloatingBoundingSphere!.Value);
    }

    [Fact]
    public void SubtreeBoundsFollowTheRoot()
    {
        using var root = new Pivot();
        using var middle = new Pivot {Position = new(0, 5, 0), Rotation = Quaternion.CreateFromYawPitchRoll(1, 0.5f, 0), Scale = new(2, 2, 2)};
        using var leaf = new Probe(center: new(0, 0, 4)) {Position = new(20, 0, 0)};
        root.Children.Add(middle);
        middle.Children.Add(leaf);

        // Read once, so any stale cache would be observable
        ShouldEnclose(root, leaf.FloatingBoundingSphere!.Value);
        float radius = root.SubtreeBoundingSphere!.Value.Radius;

        root.Position = new(1000, 0, 0);
        ShouldEncloseTightly();

        root.Rotation = Quaternion.CreateFromYawPitchRoll(0, 0, 2);
        ShouldEncloseTightly();

        root.SetFloatingOrigin(new DoubleVector3(900, -50, 0));
        ShouldEncloseTightly();

        void ShouldEncloseTightly()
        {
            ShouldEnclose(root, leaf.FloatingBoundingSphere!.Value);
            ShouldEnclose(middle, leaf.FloatingBoundingSphere!.Value);
            root.SubtreeBoundingSphere!.Value.Radius.Should().BeApproximately(radius, 0.001f);
        }
    }

    [Fact]
    public void MovingAChildAfterTheRootUpdatesTheRootsSubtreeBounds()
    {
        using var root = new Pivot();
        using var middle = new Pivot();
        using var leaf = new Probe();
        root.Children.Add(middle);
        middle.Children.Add(leaf);
        ShouldEnclose(root, leaf.FloatingBoundingSphere!.Value);

        // Only the root is read after moving, so the descendants have not observed that yet when they move themselves
        root.Position = new(1000, 0, 0);
        root.SubtreeBoundingSphere.Should().NotBeNull();
        leaf.Position = new(0, 50, 0);
        ShouldEnclose(root, leaf.FloatingBoundingSphere!.Value);

        middle.Rotation = Quaternion.CreateFromYawPitchRoll(0, 0, 1);
        ShouldEnclose(root, leaf.FloatingBoundingSphere!.Value);
    }

    [Fact]
    public void SubtreeBoundsCoverScaledAndShearedDescendants()
    {
        using var root = new Pivot {Position = new(10, 0, 0), Scale = new(1, 3, 1)};
        using var leaf = new Probe(center: new(2, 0, 0)) {Position = new(5, 0, 0), Rotation = Quaternion.CreateFromYawPitchRoll(0, 0, 1)};
        root.Children.Add(leaf);
        ShouldEncloseSurface();

        root.Scale = new(4, 1, 1);
        ShouldEncloseSurface();

        // The bounding sphere of a stretched body is larger than the body itself, so check points on its surface instead
        void ShouldEncloseSurface()
        {
            for (float yaw = 0; yaw < 6; yaw += 0.5f)
            {
                for (float pitch = -1.5f; pitch <= 1.5f; pitch += 0.5f)
                {
                    var direction = new Vector3((float)(Math.Cos(yaw) * Math.Cos(pitch)), (float)Math.Sin(pitch), (float)(Math.Sin(yaw) * Math.Cos(pitch)));
                    var point = leaf.ToWorld((DoubleVector3)(new Vector3(2, 0, 0) + direction));
                    ShouldEnclose(root, new BoundingSphere((Vector3)point, radius: 0));
                }
            }
        }
    }

    [Fact]
    public void ShearedSubtreeWithVisibleChildIsNotCulled()
    {
        using var root = new Pivot {Scale = new(1, 3, 1)};
        using var middle = new Pivot {Rotation = Quaternion.CreateFromYawPitchRoll(0, 0, (float)(Math.PI / 4))};
        float offset = 10 * (float)Math.Sqrt(0.5);
        using var top = new Probe {Position = new(offset, offset, 0)};
        using var bottom = new Probe {Position = new(-offset, -offset, 0)};
        root.Children.Add(middle);
        middle.Children.Add(top);
        middle.Children.Add(bottom);

        // The rotation turns the children onto the Y axis, which is then stretched
        ShouldBe(top.WorldPosition, 0, 30, 0);
        ShouldBe(bottom.WorldPosition, 0, -30, 0);

        var camera = new ArcballCamera {Target = new(0, 30, 0), MinRadius = 1, Radius = 8, NearClip = 0.1f, Size = new Size(800, 600)};
        top.IsVisible(camera).Should().BeTrue();
        middle.SubtreeInFrustum(camera, null).Should().BeTrue("one of its children is visible");
    }

    [Fact]
    public void SubtreeBoundsCoverBillboardsBelowNonUniformScaling()
    {
        using var root = new Pivot();
        using var middle = new Pivot {Scale = new(1, 3, 1)};
        using var leaf = new Probe(center: new(0, 2, 0)) {Billboard = BillboardMode.Spherical};
        root.Children.Add(middle);
        middle.Children.Add(leaf);

        // The billboard turns the stretched Y axis towards the other axes
        foreach (int yaw in new[] {0, 45, 90})
        {
            foreach (int pitch in new[] {0, 45, 80})
            {
                leaf.IsVisible(new ArcballCamera {Radius = 50, Yaw = yaw, Pitch = pitch, Size = new Size(800, 600)});
                ShouldEnclose(middle, leaf.FloatingBoundingSphere!.Value);
                ShouldEnclose(root, leaf.FloatingBoundingSphere!.Value);
            }
        }
    }

    [Fact]
    public void AddingABillboardsFirstChildUpdatesSubtreeBounds()
    {
        using var root = new Pivot();
        using var billboard = new Probe(center: new(3, 0, 0)) {Billboard = BillboardMode.Spherical};
        using var child = new Pivot();
        root.Children.Add(billboard);
        root.SubtreeBoundingSphere!.Value.Radius.Should().BeApproximately(4, 0.001f, "the leaf may be turned any way");

        billboard.Children.Add(child);
        root.SubtreeBoundingSphere!.Value.Radius.Should().BeApproximately(1, 0.001f, "billboarding applies to leaves only");
    }
}
