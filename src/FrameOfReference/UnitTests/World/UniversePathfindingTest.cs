/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 *
 * The above copyright notice and this permission notice shall be included in
 * all copies or substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
 * THE SOFTWARE.
 */

using System.Linq;
using AlphaFramework.World.Positionables;
using AlphaFramework.World.Terrains;
using AwesomeAssertions;
using FrameOfReference.World.Components;
using FrameOfReference.World.Positionables;
using FrameOfReference.World.Templates;
using System.Numerics;
using Xunit;

namespace FrameOfReference.World;

public class UniversePathfindingTest
{
    private readonly Universe _universe = new(new Terrain<TerrainTemplate>(new TerrainSize(9, 9, stretchH: 10, stretchV: 2)));

    [Fact]
    public void FlatTerrainHasNoObstructions()
        => _universe.GetObstructions().Cast<Obstructions>().Should().HaveCount(9 * 9).And.OnlyContain(x => x == Obstructions.None);

    [Fact]
    public void SteepSlopeIsObstructed()
    {
        _universe.Terrain.HeightMap![4, 4] = 11;

        var obstructions = _universe.GetObstructions();
        obstructions[4, 4].Should().Be(Obstructions.Slope);
        obstructions[3, 4].Should().Be(Obstructions.Slope);
        obstructions[2, 4].Should().Be(Obstructions.None);
    }

    [Fact]
    public void DeepWaterIsObstructed()
    {
        _universe.Positionables.Add(new Water {Position = new(20, 20), Size = new(20, 20), Height = 5, TraversableDepth = 4});

        var obstructions = _universe.GetObstructions();
        obstructions[3, 3].Should().Be(Obstructions.Water);
        obstructions[6, 6].Should().Be(Obstructions.None);
    }

    [Fact]
    public void ShallowWaterIsNotObstructed()
    {
        _universe.Positionables.Add(new Water {Position = new(20, 20), Size = new(20, 20), Height = 5, TraversableDepth = 6});

        _universe.GetObstructions()[3, 3].Should().Be(Obstructions.None);
    }

    [Fact]
    public void ObstructionsReflectMovedEntity()
    {
        var entity = new Entity {Position = new(20, 20), TemplateData = new() {Name = "Obstacle", Collision = new Circle {Radius = 5}}};
        _universe.Positionables.Add(entity);
        _universe.GetObstructions()[2, 2].Should().Be(Obstructions.Entity);

        entity.Position = new(60, 60);

        var obstructions = _universe.GetObstructions();
        obstructions[2, 2].Should().Be(Obstructions.None);
        obstructions[6, 6].Should().Be(Obstructions.Entity);
    }

    [Fact]
    public void ReasonsAreCombined()
    {
        _universe.Terrain.HeightMap![4, 4] = 11;
        _universe.Positionables.Add(new Water {Position = new(0, 0), Size = new(80, 80), Height = 100});

        _universe.GetObstructions()[4, 4].Should().Be(Obstructions.Water | Obstructions.Slope);
    }
}
