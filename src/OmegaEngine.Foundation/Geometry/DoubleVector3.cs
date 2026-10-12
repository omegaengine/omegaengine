/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.ComponentModel;
using System.Diagnostics.Contracts;
using System.Runtime.InteropServices;
using System.Xml.Serialization;
using System.Numerics;

namespace OmegaEngine.Foundation.Geometry;

/// <summary>
/// Defines a three-component vector with <see cref="double"/> accuracy.
/// </summary>
#if WINDOWS
[TypeConverter(typeof(Design.DoubleVector3Converter))]
#endif
[StructLayout(LayoutKind.Sequential)]
public struct DoubleVector3 : IEquatable<DoubleVector3>
{
    /// <summary>
    /// Gets or sets the X component of the vector.
    /// </summary>
    [XmlAttribute, Description("Gets or sets the X component of the vector.")]
    public double X { get; set; }

    /// <summary>
    /// Gets or sets the Y component of the vector.
    /// </summary>
    [XmlAttribute, Description("Gets or sets the Y component of the vector.")]
    public double Y { get; set; }

    /// <summary>
    /// Gets or sets the Z component of the vector.
    /// </summary>
    [XmlAttribute, Description("Gets or sets the Z component of the vector.")]
    public double Z { get; set; }

    /// <summary>
    /// Creates a new vector.
    /// </summary>
    /// <param name="x">The X component.</param>
    /// <param name="y">The Y component.</param>
    /// <param name="z">The Z component.</param>
    public DoubleVector3(double x, double y, double z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    /// <summary>Add <see cref="DoubleVector3"/> to <see cref="Vector3"/></summary>
    public static DoubleVector3 operator +(DoubleVector3 vector1, Vector3 vector2) => new(vector1.X + vector2.X, vector1.Y + vector2.Y, vector1.Z + vector2.Z);

    /// <summary>Add <see cref="Vector3"/> to <see cref="DoubleVector3"/></summary>
    public static DoubleVector3 operator +(Vector3 vector1, DoubleVector3 vector2) => new(vector1.X + vector2.X, vector1.Y + vector2.Y, vector1.Z + vector2.Z);

    /// <summary>Subtract <see cref="Vector3"/> from <see cref="DoubleVector3"/></summary>
    public static DoubleVector3 operator -(DoubleVector3 vector1, Vector3 vector2) => new(vector1.X - vector2.X, vector1.Y - vector2.Y, vector1.Z - vector2.Z);

    /// <summary>Subtract <see cref="DoubleVector3"/> from <see cref="Vector3"/></summary>
    public static DoubleVector3 operator -(Vector3 vector1, DoubleVector3 vector2) => new(vector1.X - vector2.X, vector1.Y - vector2.Y, vector1.Z - vector2.Z);

    /// <summary>Add <see cref="DoubleVector3"/> to <see cref="DoubleVector3"/></summary>
    public static DoubleVector3 operator +(DoubleVector3 vector1, DoubleVector3 vector2) => new(vector1.X + vector2.X, vector1.Y + vector2.Y, vector1.Z + vector2.Z);

    /// <summary>Subtract <see cref="DoubleVector3"/> from <see cref="DoubleVector3"/></summary>
    public static DoubleVector3 operator -(DoubleVector3 vector1, DoubleVector3 vector2) => new(vector1.X - vector2.X, vector1.Y - vector2.Y, vector1.Z - vector2.Z);

    /// <summary>Multiply <see cref="DoubleVector3"/> with <see cref="double"/></summary>
    public static DoubleVector3 operator *(DoubleVector3 vector, double scalar) => new(vector.X * scalar, vector.Y * scalar, vector.Z * scalar);

    /// <summary>Multiply <see cref="DoubleVector3"/> with <see cref="double"/></summary>
    public static DoubleVector3 operator *(double scalar, DoubleVector3 vector) => new(vector.X * scalar, vector.Y * scalar, vector.Z * scalar);

    /// <summary>Multiply <see cref="DoubleVector3"/> with <see cref="float"/></summary>
    public static DoubleVector3 operator *(float scalar, DoubleVector3 vector) => new(vector.X * scalar, vector.Y * scalar, vector.Z * scalar);

    /// <summary>Multiply <see cref="DoubleVector3"/> with <see cref="float"/></summary>
    public static DoubleVector3 operator *(DoubleVector3 vector, float scalar) => new(vector.X * scalar, vector.Y * scalar, vector.Z * scalar);

    /// <summary>Divide <see cref="DoubleVector3"/> with <see cref="double"/></summary>
    public static DoubleVector3 operator /(DoubleVector3 vector, double scalar) => new(vector.X / scalar, vector.Y / scalar, vector.Z / scalar);

    /// <summary>Divide <see cref="DoubleVector3"/> with <see cref="float"/></summary>
    public static DoubleVector3 operator /(DoubleVector3 vector, float scalar) => new(vector.X / scalar, vector.Y / scalar, vector.Z / scalar);

    /// <summary>Leaves <see cref="DoubleVector3"/> unchanged</summary>
    public static DoubleVector3 operator +(DoubleVector3 v) => v;

    /// <summary>Negates <see cref="DoubleVector3"/></summary>
    public static DoubleVector3 operator -(DoubleVector3 v) => new(-v.X, -v.Y, -v.Z);

    /// <summary>
    /// Gets the X unit <see cref="DoubleVector3"/> (1, 0, 0).
    /// </summary>
    public static DoubleVector3 UnitX => new(1, 0, 0);

    /// <summary>
    /// Gets the Y unit <see cref="DoubleVector3"/> (0, 1, 0).
    /// </summary>
    public static DoubleVector3 UnitY => new(0, 1, 0);

    /// <summary>
    /// Gets the Z unit <see cref="DoubleVector3"/> (0, 0, 1).
    /// </summary>
    public static DoubleVector3 UnitZ => new(0, 0, 1);

    /// <summary>
    /// Linearly interpolates between two vectors.
    /// </summary>
    /// <param name="start">The start vector.</param>
    /// <param name="end">The end vector.</param>
    /// <param name="amount">The interpolation factor. Typically in the range 0-1. Values outside this range will extrapolate.</param>
    public static DoubleVector3 Lerp(DoubleVector3 start, DoubleVector3 end, double amount)
        => start + (end - start) * amount;

    /// <summary>
    /// Returns a single-precision standard Vector3 after subtracting an offset value
    /// </summary>
    /// <param name="offset">This value is subtracting from the double-precision data before it is casted to single-precision</param>
    /// <returns>The relative value</returns>
    [Pure]
    public readonly Vector3 ApplyOffset(DoubleVector3 offset) => new(
        (float)(X - offset.X),
        (float)(Y - offset.Y),
        (float)(Z - offset.Z));

    /// <summary>
    /// Calculates the dot product of two vectors.
    /// </summary>
    /// <param name="left">The first vector to calculate the dot product with.</param>
    /// <param name="right">The second vector to calculate the dot product with.</param>
    [Pure]
    public static double Dot(DoubleVector3 left, DoubleVector3 right) => left.X * right.X + left.Y * right.Y + left.Z * right.Z;

    /// <summary>
    /// Calculates the cross product of two vectors.
    /// </summary>
    /// <param name="left">The first vector to calculate the cross product with.</param>
    /// <param name="right">The second vector to calculate the cross product with.</param>
    [Pure]
    public static DoubleVector3 Cross(DoubleVector3 left, DoubleVector3 right)
        => new(
            left.Y * right.Z - left.Z * right.Y,
            left.Z * right.X - left.X * right.Z,
            left.X * right.Y - left.Y * right.X);

    /// <summary>
    /// Applies the rotation and scaling of <paramref name="transformation"/> to <paramref name="normal"/> in double precision, ignoring its translation.
    /// </summary>
    /// <param name="normal">The vector to transform.</param>
    /// <param name="transformation">The transformation matrix to apply.</param>
    /// <remarks>Avoids cutting large vectors down to single precision before transforming them.</remarks>
    [Pure]
    public static DoubleVector3 TransformNormal(DoubleVector3 normal, Matrix4x4 transformation)
        => new(
            normal.X * transformation.M11 + normal.Y * transformation.M21 + normal.Z * transformation.M31,
            normal.X * transformation.M12 + normal.Y * transformation.M22 + normal.Z * transformation.M32,
            normal.X * transformation.M13 + normal.Y * transformation.M23 + normal.Z * transformation.M33);

    /// <summary>
    /// Rotates <paramref name="vector"/> by a <see cref="Quaternion"/>.
    /// </summary>
    /// <param name="vector">The vector to rotate.</param>
    /// <param name="rotation">The rotation to apply. Should be normalized.</param>
    [Pure]
    public static DoubleVector3 Transform(DoubleVector3 vector, Quaternion rotation)
    {
        var axis = new DoubleVector3(rotation.X, rotation.Y, rotation.Z);
        var twice = 2 * Cross(axis, vector);
        return vector + rotation.W * twice + Cross(axis, twice);
    }

    /// <summary>
    /// Calculates the length of the vector.
    /// </summary>
    [Pure]
    public readonly double Length() => Math.Sqrt(LengthSquared());

    /// <summary>
    /// Calculates the squared length of the vector.
    /// </summary>
    /// <remarks>Cheaper than <see cref="Length"/> since it avoids a square root; sufficient for comparing distances.</remarks>
    [Pure]
    public readonly double LengthSquared() => X * X + Y * Y + Z * Z;

    /// <summary>
    /// Returns a copy of the vector scaled to a length of 1.
    /// </summary>
    [Pure]
    public readonly DoubleVector3 Normalize()
    {
        var length = Length();
        return length == 0 ? this : new(X / length, Y / length, Z / length);
    }

    /// <summary>
    /// The length up to which a vector is considered too short to have a meaningful direction.
    /// </summary>
    internal const double DirectionTolerance = 1e-9;

    /// <summary>
    /// Returns a copy of the vector scaled to a length of 1; <c>null</c> if the vector is too short to have a meaningful direction.
    /// </summary>
    /// <param name="tolerance">The length up to which the vector is considered too short. This is an absolute value, so choose it to match the scale of the vector.</param>
    [Pure]
    public readonly DoubleVector3? TryNormalize(double tolerance = DirectionTolerance)
        => Length() > tolerance ? Normalize() : null;

    /// <inheritdoc/>
    public readonly override string ToString() => $"({X}, {Y}, {Z})";

    /// <summary>Convert <see cref="Vector3"/> into <see cref="DoubleVector3"/></summary>
    public static explicit operator DoubleVector3(Vector3 vector) => new(vector.X, vector.Y, vector.Z);

    /// <summary>Convert <see cref="DoubleVector3"/> into <see cref="Vector3"/></summary>
    public static explicit operator Vector3(DoubleVector3 vector) => new((float)vector.X, (float)vector.Y, (float)vector.Z);

    /// <inheritdoc/>
    public bool Equals(DoubleVector3 other) => other.X == X && other.Y == Y && other.Z == Z;

    public static bool operator ==(DoubleVector3 left, DoubleVector3 right) => left.Equals(right);
    public static bool operator !=(DoubleVector3 left, DoubleVector3 right) => !left.Equals(right);

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(null, obj)) return false;
        return obj is DoubleVector3 vector3 && Equals(vector3);
    }

    /// <inheritdoc/>
    public readonly override int GetHashCode() => HashCode.Combine(X, Y, Z);
}
