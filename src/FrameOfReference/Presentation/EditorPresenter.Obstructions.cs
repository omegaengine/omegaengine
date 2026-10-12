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

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using FrameOfReference.World;
using OmegaEngine.Graphics.Renderables;
using OmegaEngine.Graphics.VertexDecl;
using Vortice.Direct3D9;
using Water = AlphaFramework.World.Positionables.Water;

namespace FrameOfReference.Presentation;

partial class EditorPresenter
{
    /// <summary>
    /// The distance from a blocked point to the border of the patch marking it, in terrain grid steps. Less than half to leave a gap between neighbors.
    /// </summary>
    private const float ObstructionPatchSize = 0.4f;

    private VertexGroup? _obstructionOverlay;

    /// <summary>
    /// Highlight points on the terrain that are untraversable? The color indicates the reason: blue for water, orange for slopes, magenta for entities.
    /// </summary>
    public bool ShowObstructions { get; set => value.To(ref field, UpdateObstructions); }

    /// <summary>
    /// Updates the highlighting of untraversable points to reflect any modifications performed on the <see cref="Universe"/>.
    /// </summary>
    /// <remarks>Does nothing if <see cref="ShowObstructions"/> is <c>false</c>.</remarks>
    public void UpdateObstructions()
    {
        if (!Initialized) return;

        if (_obstructionOverlay != null)
        {
            Scene.Positionables.Remove(_obstructionOverlay);
            _obstructionOverlay.Dispose();
            _obstructionOverlay = null;
        }

        if (!ShowObstructions) return;

        var vertexes = GetObstructionVertexes();
        if (vertexes.Length == 0) return;

        Scene.Positionables.Add(_obstructionOverlay = new(PrimitiveType.TriangleList, vertexes)
        {
            Name = "Obstructions",
            Pickable = false,
            RenderIn = ViewType.NormalOnly,
            SurfaceEffect = SurfaceEffect.Plain,
            Alpha = 100,

            // Avoid Z-Fighting with the surface of the terrain
            DepthBias = -0.000002f,
            SlopeScaleDepthBias = -1
        });
    }

    private PositionColored[] GetObstructionVertexes()
    {
        var obstructions = Universe.GetObstructions();
        var waters = Universe.Positionables.OfType<Water>().ToList();

        var vertexes = new List<PositionColored>();
        for (int x = 0; x < obstructions.GetLength(0); x++)
        for (int y = 0; y < obstructions.GetLength(1); y++)
        {
            if (obstructions[x, y] != Obstructions.None)
                AddObstructionPatch(vertexes, x, y, GetWaterHeight(waters, x, y), GetObstructionColor(obstructions[x, y]));
        }
        return vertexes.ToArray();
    }

    private static Color GetObstructionColor(Obstructions obstructions)
        => obstructions.HasFlag(Obstructions.Entity) ? Color.Magenta
         : obstructions.HasFlag(Obstructions.Water) ? Color.Blue
         : Color.OrangeRed;

    /// <summary>
    /// Determines the height of the highest water plane at a point in the terrain grid; <see cref="float.MinValue"/> if there is none.
    /// </summary>
    private float GetWaterHeight(IEnumerable<Water> waters, int x, int y)
    {
        var position = new Vector2(x, y) * Universe.Terrain.Size.StretchH;
        return waters.Where(water => position.X >= water.Position.X && position.X <= water.Position.X + water.Size.X
                                  && position.Y >= water.Position.Y && position.Y <= water.Position.Y + water.Size.Y)
                     .Select(water => water.Height)
                     .DefaultIfEmpty(float.MinValue)
                     .Max();
    }

    /// <summary>
    /// Adds a square patch centered on a point in the terrain grid.
    /// </summary>
    /// <param name="vertexes">The list to add the triangles to.</param>
    /// <param name="x">The X-coordinate in the terrain grid.</param>
    /// <param name="y">The Y-coordinate in the terrain grid.</param>
    /// <param name="minHeight">Raise the patch to at least this height, to keep it visible above water.</param>
    /// <param name="color">The color of the patch.</param>
    private void AddObstructionPatch(List<PositionColored> vertexes, int x, int y, float minHeight, Color color)
    {
        var size = Universe.Terrain.Size;
        var heightMap = Universe.Terrain.HeightMap!;
        float center = heightMap.ClampedRead(x, y);

        // Height differences to the neighboring points that share a triangle with this one, scaled to the border of the patch
        float Slope(int xDiff, int yDiff) => (heightMap.ClampedRead(x + xDiff, y + yDiff) - center) * ObstructionPatchSize;
        float east = Slope(1, 0), west = Slope(-1, 0), north = Slope(0, 1), south = Slope(0, -1);

        PositionColored Vertex(int xDiff, int yDiff, float heightDiff) => new(
            (x + xDiff * ObstructionPatchSize) * size.StretchH,
            Math.Max((center + heightDiff) * size.StretchV, minHeight),
            -(y + yDiff * ObstructionPatchSize) * size.StretchH,
            color);

        // The terrain splits its squares along the northwest-southeast diagonal.
        // Placing vertexes on all edges meeting in this point makes the patch follow the terrain exactly.
        var middle = Vertex(0, 0, 0);
        PositionColored[] border =
        [
            Vertex(1, 0, east), Vertex(1, 1, east + north),
            Vertex(0, 1, north), Vertex(-1, 1, Slope(-1, 1)),
            Vertex(-1, 0, west), Vertex(-1, -1, west + south),
            Vertex(0, -1, south), Vertex(1, -1, Slope(1, -1))
        ];
        for (int i = 0; i < border.Length; i++)
        {
            vertexes.Add(middle);
            vertexes.Add(border[i]);
            vertexes.Add(border[(i + 1) % border.Length]);
        }
    }
}
