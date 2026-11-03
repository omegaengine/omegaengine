/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using JetBrains.Annotations;
using System.Numerics;
using OmegaEngine.Foundation.Geometry;
using Vortice.Mathematics;
using Vortice.Direct3D9;
using OmegaEngine.Graphics.Meshes;

namespace OmegaEngine.Graphics;

/// <summary>
/// Helper methods for <see cref="BoundingBox"/>es and <see cref="BoundingSphere"/>s.
/// </summary>
public static class BoundingBodyUtils
{
    /// <summary>
    /// Generates a <see cref="BoundingBox"/> that completely contains all points within a <see cref="IDirect3DVertexBuffer9"/>.
    /// </summary>
    /// <param name="vb">The <see cref="IDirect3DVertexBuffer9"/> to be contained within the <see cref="BoundingBox"/>.</param>
    /// <param name="vertexCount">The total number of vertex contained within <paramref name="vb"/>.</param>
    public static BoundingBox ComputeBoundingBox(this IDirect3DVertexBuffer9 vb, int vertexCount)
        => BoundingBox.CreateFromPoints(vb.GetPoints(vertexCount));

    /// <summary>
    /// Generates a <see cref="BoundingBox"/> that completely contains all points within a <see cref="Mesh"/>.
    /// </summary>
    /// <param name="mesh">The <see cref="Mesh"/> to be contained within the <see cref="BoundingBox"/>.</param>
    public static BoundingBox ComputeBoundingBox(this Mesh mesh)
        => BoundingBox.CreateFromPoints(mesh.GetPoints());

    /// <summary>
    /// Generates a <see cref="BoundingSphere"/> that completely contains all points within a <see cref="IDirect3DVertexBuffer9"/>.
    /// </summary>
    /// <param name="vb">The <see cref="IDirect3DVertexBuffer9"/> to be contained within the <see cref="BoundingSphere"/>.</param>
    /// <param name="vertexCount">The total number of vertexes contained within <paramref name="vb"/>.</param>
    public static BoundingSphere ComputeBoundingSphere(this IDirect3DVertexBuffer9 vb, int vertexCount)
        => BoundingSphere.CreateFromPoints(vb.GetPoints(vertexCount));

    /// <summary>
    /// Generates a <see cref="BoundingSphere"/> that completely contains all points within a <see cref="Mesh"/>.
    /// </summary>
    /// <param name="mesh">The <see cref="Mesh"/> to be contained within the <see cref="BoundingSphere"/>.</param>
    public static BoundingSphere ComputeBoundingSphere(this Mesh mesh)
        => BoundingSphere.CreateFromPoints(mesh.GetPoints());

    /// <summary>
    /// Applies a matrix transform to a bounding sphere.
    /// </summary>
    /// <param name="sphere">The bounding sphere to apply the transform to.</param>
    /// <param name="matrix">The transformation matrix to apply.</param>
    /// <returns>The transformed bounding sphere.</returns>
    [Pure]
    public static BoundingSphere Transform(this BoundingSphere sphere, Matrix4x4 matrix)
        => new(
            center: VectorMath.TransformCoordinate(sphere.Center, matrix),
            radius: sphere.Radius * matrix.MaxScaling());

    /// <summary>
    /// Determines the largest factor by which a matrix transform may stretch a vector in any direction.
    /// </summary>
    /// <param name="matrix">The transformation matrix. Its translation is ignored.</param>
    /// <returns>The exact factor if the matrix contains no shear; an upper bound otherwise.</returns>
    [Pure]
    private static float MaxScaling(this Matrix4x4 matrix)
    {
        var row1 = new Vector3(matrix.M11, matrix.M12, matrix.M13);
        var row2 = new Vector3(matrix.M21, matrix.M22, matrix.M23);
        var row3 = new Vector3(matrix.M31, matrix.M32, matrix.M33);

        // With shear the rows are not orthogonal and the direction stretched the most lies in between them, so the length of the longest row is not enough.
        // Instead, use Gershgorin's bound for the largest eigenvalue of the matrix multiplied with its own transpose.
        float dot12 = Math.Abs(Vector3.Dot(row1, row2));
        float dot13 = Math.Abs(Vector3.Dot(row1, row3));
        float dot23 = Math.Abs(Vector3.Dot(row2, row3));
        return (float)Math.Sqrt(Math.Max(
            Math.Max(
                row1.LengthSquared() + dot12 + dot13,
                row2.LengthSquared() + dot12 + dot23),
            row3.LengthSquared() + dot13 + dot23));
    }

    extension(BoundingBox box)
    {
        /// <summary>
        /// A vector pointing to the center of the bounding box.
        /// </summary>
        [Pure]
        public Vector3 Center()
            => (box.Max + box.Min) / 2;

        /// <summary>
        /// A vector pointing from the minimum corner to the maximum corner of the bounding box.
        /// </summary>
        [Pure]
        public Vector3 Diagonal()
            => box.Max - box.Min;

        /// <summary>
        /// Applies a matrix transform to a bounding box.
        /// </summary>
        /// <param name="matrix">The transformation matrix to apply.</param>
        /// <returns>The transformed bounding box.</returns>
        [Pure]
        public BoundingBox Transform(Matrix4x4 matrix)
        {
            var minimum = new Vector3(matrix.M41, matrix.M42, matrix.M43);
            var maximum = minimum;

            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    float a = matrix[i, j] * box.Min[i];
                    float b = matrix[i, j] * box.Max[i];
                    if (a < b)
                    {
                        minimum[j] += a;
                        maximum[j] += b;
                    }
                    else
                    {
                        minimum[j] += b;
                        maximum[j] += a;
                    }
                }
            }

            return new(minimum, maximum);
        }
    }
}
