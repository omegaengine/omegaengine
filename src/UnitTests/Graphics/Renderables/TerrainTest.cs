/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Drawing;
using System.Linq;
using AwesomeAssertions;
using OmegaEngine.Foundation.Geometry;
using OmegaEngine.Graphics.Shaders;
using System.Numerics;
using Vortice.Mathematics;
using Size = System.Drawing.Size;
using Xunit;

namespace OmegaEngine.Graphics.Renderables;

/// <summary>
/// Tests picking against a <see cref="Terrain"/>.
/// </summary>
/// <remarks>
/// Skips gracefully (rather than failing) where the terrain shaders cannot be provided, e.g. on machines that have
/// <c>d3dx9_43.dll</c> but not the <c>d3dcompiler_43.dll</c> that runtime HLSL compilation needs.
/// </remarks>
public class TerrainTest : EngineTestBase
{
    private const int Size = 33, StretchH = 10, StretchV = 1;

    /// <summary>
    /// Creates a flat terrain at height <paramref name="height"/>, spanning X 0..320 and Z -320..0 by default.
    /// </summary>
    private Terrain CreateFlatTerrain(byte height = 50, float stretchH = StretchH)
    {
        var heightMap = new ByteGrid(Size, Size);
        for (int x = 0; x < Size; x++)
            for (int y = 0; y < Size; y++)
                heightMap[x, y] = height;

        try
        {
            return Terrain.Create(Engine, new(Size, Size), stretchH, StretchV,
                heightMap, new NibbleGrid(Size / 3, Size / 3), [null], occlusionIntervalMap: null,
                lighting: false, blockSize: 16);
        }
        catch (Exception ex) when (IsShaderUnavailable(ex))
        {
            Assert.Skip($"No terrain shaders available: {ex.Message}");
            throw; // Unreachable (Assert.Skip throws), but proves all completing paths return a terrain
        }
    }

    /// <summary>
    /// Determines whether a failure was caused by the environment being unable to provide shaders rather than by a bug.
    /// </summary>
    private static bool IsShaderUnavailable(Exception ex)
        => ex switch
        {
            // Shader compilation happens in parallel, so failures arrive wrapped
            AggregateException aggregate => aggregate.Flatten().InnerExceptions.Any(IsShaderUnavailable),
            ShaderCompileException or DllNotFoundException => true,
            _ => false
        };

    [Fact]
    public void IntersectsHitsTerrainFromAbove()
    {
        using var terrain = CreateFlatTerrain(height: 50);

        // Straight down onto the middle of the terrain
        var ray = new Ray(new Vector3(160, 500, -160), -Vector3.UnitY);

        terrain.Intersects(ray, out float distance).Should().BeTrue();
        distance.Should().BeApproximately(500 - 50 * StretchV, 0.5f);
    }

    [Fact]
    public void IntersectsMissesBesideTerrain()
    {
        using var terrain = CreateFlatTerrain();

        // Straight down, but well outside the terrain's horizontal extent
        var ray = new Ray(new Vector3(-500, 500, -160), -Vector3.UnitY);

        terrain.Intersects(ray, out float _).Should().BeFalse();
    }

    [Fact]
    public void IntersectsMissesWhenPointingAway()
    {
        using var terrain = CreateFlatTerrain();

        // Above the terrain, pointing up
        var ray = new Ray(new Vector3(160, 500, -160), Vector3.UnitY);

        terrain.Intersects(ray, out float _).Should().BeFalse();
    }

    [Fact]
    public void IntersectsReturnsNearestOfSeveralHits()
    {
        using var terrain = CreateFlatTerrain(height: 50);

        // A shallow ray crosses many blocks; the nearest hit must win
        var ray = new Ray(new Vector3(10, 200, -160), VectorMath.NormalizeOrZero(new Vector3(1, -1, 0)));

        terrain.Intersects(ray, out float distance).Should().BeTrue();

        // Verify the reported distance really lands on the terrain surface
        var hit = ray.Position + distance * ray.Direction;
        hit.Y.Should().BeApproximately(50 * StretchV, 0.5f);
    }

    [Fact]
    public void IntersectsStillWorksAfterModifyHeightInvalidatesBoundingBoxes()
    {
        using var terrain = CreateFlatTerrain(height: 50);

        // Raise a patch under the ray; this also invalidates the per-block bounding boxes
        var raised = new byte[4, 4];
        for (int x = 0; x < 4; x++)
            for (int y = 0; y < 4; y++)
                raised[x, y] = 100;
        terrain.ModifyHeight(new Point(16, 16), raised);

        var ray = new Ray(new Vector3(16 * StretchH, 500, -16 * StretchH), -Vector3.UnitY);

        terrain.Intersects(ray, out float distance).Should().BeTrue();
        distance.Should().BeApproximately(500 - 100 * StretchV, 0.5f,
            "the RAM copy used for picking should reflect the new height");
    }

    [Theory]
    [InlineData(30)]
    [InlineData(30.1f)]
    [InlineData(0.7f)]
    public void ModifyHeightAffectsCorrectVertexes(float stretchH)
    {
        using var terrain = CreateFlatTerrain(height: 0, stretchH);

        var heights = new byte[Size, Size];
        for (int x = 0; x < Size; x++)
            for (int y = 0; y < Size; y++)
                heights[x, y] = (byte)((x * 7 + y * 13) % 200);
        terrain.ModifyHeight(new Point(0, 0), heights);

        // Look down onto each vertex, staying just inside the terrain to avoid missing its border
        int wrong = 0;
        for (int x = 0; x < Size; x++)
        {
            for (int y = 0; y < Size; y++)
            {
                var ray = new Ray(
                    new Vector3(Inset(x), 500, -Inset(y)),
                    -Vector3.UnitY);
                if (!terrain.Intersects(ray, out float distance) || Math.Abs(500 - distance - heights[x, y] * StretchV) > 0.9f)
                    wrong++;
            }
        }
        wrong.Should().Be(0);

        float Inset(int index) => (index + (index == Size - 1 ? -0.002f : 0.002f)) * stretchH;
    }
}
