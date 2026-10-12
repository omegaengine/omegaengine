/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using AwesomeAssertions;
using System.Numerics;
using Vortice.Mathematics;
using Xunit;

namespace OmegaEngine.Foundation.Geometry;

/// <summary>
/// Contains test methods for <see cref="VectorMath"/>.
/// </summary>
public class VectorMathTest
{
    [Fact]
    public void Slerp_FactorZero_ReturnsFrom()
    {
        var result = VectorMath.Slerp(DoubleVector3.UnitX, DoubleVector3.UnitY, 0);

        result.X.Should().BeApproximately(1, 1e-10);
        result.Y.Should().BeApproximately(0, 1e-10);
        result.Z.Should().BeApproximately(0, 1e-10);
    }

    [Fact]
    public void Slerp_FactorOne_ReturnsTo()
    {
        var result = VectorMath.Slerp(DoubleVector3.UnitX, DoubleVector3.UnitY, 1);

        result.X.Should().BeApproximately(0, 1e-10);
        result.Y.Should().BeApproximately(1, 1e-10);
        result.Z.Should().BeApproximately(0, 1e-10);
    }

    [Fact]
    public void Slerp_FactorHalf_ReturnsMidpointOnArc()
    {
        var result = VectorMath.Slerp(DoubleVector3.UnitX, DoubleVector3.UnitY, 0.5);

        double expected = Math.Sqrt(0.5);
        result.X.Should().BeApproximately(expected, 1e-10);
        result.Y.Should().BeApproximately(expected, 1e-10);
        result.Z.Should().BeApproximately(0, 1e-10);
    }

    [Fact]
    public void ByteToAngle_MapsByteRangeToRadians()
    {
        ((byte)0).ByteToAngle().Should().Be(0);
        ((byte)255).ByteToAngle().Should().BeApproximately(Math.PI, 1e-10);
        ((byte)128).ByteToAngle().Should().BeApproximately(Math.PI / 2, 0.01);
    }

    [Fact]
    public void RotateAroundAxis_RotatesVectorByGivenAngle()
    {
        var vector = DoubleVector3.UnitX;
        var axis = DoubleVector3.UnitZ;
        var rotated = vector.RotateAroundAxis(axis, Math.PI / 2);

        rotated.X.Should().BeApproximately(0, precision: 1e-10);
        rotated.Y.Should().BeApproximately(1, precision: 1e-10);
        rotated.Z.Should().BeApproximately(0, precision: 1e-10);
    }

    [Fact]
    public void GetRotationTo_ReturnsAngleAndAxisBetweenVectors()
    {
        var from = DoubleVector3.UnitX;
        var to = DoubleVector3.UnitY;
        (var axis, double rotation) = from.GetRotationTo(to);

        rotation.Should().BeApproximately(Math.PI / 2, 1e-10);
        axis.Z.Should().BeApproximately(1, 1e-10);
    }

    [Fact]
    public void GetRotationTo_OppositeVectors_ReturnsPiWithUnitAxis()
    {
        var from = DoubleVector3.UnitX;
        var to = new DoubleVector3(-1, 0, 0);
        (var axis, double rotation) = from.GetRotationTo(to);

        rotation.Should().BeApproximately(Math.PI, 1e-9);
        axis.Length().Should().BeApproximately(1, 1e-10);
    }

    [Fact]
    public void GetRotationTo_SameDirection_ReturnsZeroRotationAndNoAxis()
    {
        // Normalizing this vector yields components that square to slightly more than 1, which would make unclamped Acos() return NaN
        var vector = new DoubleVector3(1, 1, 1);
        (var axis, double rotation) = vector.GetRotationTo(vector);

        rotation.Should().Be(0);
        axis.Length().Should().Be(0, because: "there is no axis to turn a vector into itself about");
    }

    [Fact]
    public void AngleTo_IgnoresLengths()
    {
        new DoubleVector3(5, 0, 0).AngleTo(new(0, 0.1, 0)).Should().BeApproximately(Math.PI / 2, 1e-10);
        new DoubleVector3(1e-8, 0, 0).AngleTo(new(0, 1e-8, 0)).Should().BeApproximately(Math.PI / 2, 1e-10);
    }

    [Fact]
    public void AngleTo_IsAccurateForNearlyParallelVectors()
    {
        const double angle = 1e-10;
        var vector = new DoubleVector3(1, angle, 0);

        DoubleVector3.UnitX.AngleTo(vector).Should().BeApproximately(angle, 1e-16);
        DoubleVector3.UnitX.AngleTo(-vector).Should().BeApproximately(Math.PI - angle, 1e-15);
    }

    [Fact]
    public void AngleTo_ZeroVector_ReturnsZero()
    {
        DoubleVector3.UnitX.AngleTo(default).Should().Be(0);
        default(DoubleVector3).AngleTo(-DoubleVector3.UnitX).Should().Be(0);
    }

    [Fact]
    public void RejectFrom_RemovesPartAlongAxisOfAnyLength()
        => new DoubleVector3(3, 4, 5).RejectFrom(new(0, 2, 0)).Should().Be(new DoubleVector3(3, 0, 5));

    [Fact]
    public void RejectFrom_IgnoresAxisWithoutDirection()
        => new DoubleVector3(3, 4, 5).RejectFrom(default).Should().Be(new DoubleVector3(3, 4, 5));

    [Fact]
    public void LookRotation_TurnsForwardAndUpAxes()
    {
        var direction = new DoubleVector3(3, -2, 1);
        var up = new DoubleVector3(0, 5, 1);

        var rotation = Quaternion.LookRotation(direction, up);

        rotation.Length().Should().BeApproximately(1, 1e-5f);
        ShouldBeNear(DoubleVector3.Transform(DoubleVector3.UnitZ, rotation), direction.Normalize());
        ShouldBeNear(DoubleVector3.Transform(DoubleVector3.UnitY, rotation), up.RejectFrom(direction).Normalize());
    }

    [Fact]
    public void LookRotation_AlongAxes_ReturnsIdentity()
    {
        var rotation = Quaternion.LookRotation(DoubleVector3.UnitZ, DoubleVector3.UnitY);

        ShouldBeNear(DoubleVector3.Transform(DoubleVector3.UnitX, rotation), DoubleVector3.UnitX);
        ShouldBeNear(DoubleVector3.Transform(DoubleVector3.UnitY, rotation), DoubleVector3.UnitY);
    }

    [Fact]
    public void LookRotation_IgnoresLengths()
    {
        var expected = Quaternion.LookRotation(DoubleVector3.UnitX, DoubleVector3.UnitZ);
        var actual = Quaternion.LookRotation(1e-6 * DoubleVector3.UnitX, 1e-6 * DoubleVector3.UnitZ);

        ShouldBeNear(DoubleVector3.Transform(DoubleVector3.UnitZ, actual), DoubleVector3.Transform(DoubleVector3.UnitZ, expected));
        ShouldBeNear(DoubleVector3.Transform(DoubleVector3.UnitY, actual), DoubleVector3.Transform(DoubleVector3.UnitY, expected));
    }

    [Fact]
    public void LookRotation_UpWithoutUse_StillLooksInDirection()
    {
        foreach (var direction in new[] {DoubleVector3.UnitX, DoubleVector3.UnitY, -DoubleVector3.UnitY, DoubleVector3.UnitZ})
        {
            foreach (var up in new[] {direction, -direction, default})
            {
                var rotation = Quaternion.LookRotation(direction, up);

                rotation.Length().Should().BeApproximately(1, 1e-5f);
                ShouldBeNear(DoubleVector3.Transform(DoubleVector3.UnitZ, rotation), direction);
            }
        }
    }

    [Fact]
    public void LookRotation_ZeroDirection_Throws()
        => FluentActions.Invoking(() => Quaternion.LookRotation(default, DoubleVector3.UnitY)).Should().Throw<ArgumentException>();

    private static void ShouldBeNear(DoubleVector3 actual, DoubleVector3 expected)
        => (actual - expected).Length().Should().BeLessThan(1e-5, because: $"{actual} should be near {expected}");

    [Fact]
    public void AdjustReference_AppliesReferenceFrameRotationToVector()
    {
        var vector = DoubleVector3.UnitX;
        var from = DoubleVector3.UnitX;
        var to = DoubleVector3.UnitY;

        var adjusted = vector.AdjustReference(from, to);
        adjusted.X.Should().BeApproximately(0, 1e-10);
        adjusted.Y.Should().BeApproximately(1, 1e-10);
    }

    [Fact]
    public void PerpendicularDistance_Vector2_PointOnRay_ReturnsZero()
    {
        var ray = new Vector2Ray(position: new Vector2(0, 0), direction: new Vector2(1, 0));
        var pointOnRay = new Vector2(5, 0);

        float distance = ray.PerpendicularDistance(pointOnRay);
        distance.Should().BeApproximately(0, precision: 0.0001f);
    }

    [Fact]
    public void PerpendicularDistance_Vector2_PointOffsetPerpendicularly_ReturnsCorrectDistance()
    {
        var ray = new Vector2Ray(position: new Vector2(2, 0), direction: new Vector2(1, 0));
        var point = new Vector2(5, 4);

        float distance = ray.PerpendicularDistance(point);
        distance.Should().BeApproximately(4, precision: 0.0001f);
    }

    [Fact]
    public void PerpendicularDistance_Vector2_PointBehindRay_StillComputesPerpendicularDistance()
    {
        var ray = new Vector2Ray(position: new Vector2(0, 2), direction: new Vector2(1, 0));
        var point = new Vector2(-2, 5);

        float distance = ray.PerpendicularDistance(point);
        distance.Should().BeApproximately(3, precision: 0.0001f);
    }

    [Fact]
    public void PerpendicularDistance_Vector3_PointOnRay_ReturnsZero()
    {
        var ray = new Ray(position: new Vector3(2, 0, 0), direction: new Vector3(1, 0, 0));
        var pointOnRay = new Vector3(7, 0, 0);

        float distance = ray.PerpendicularDistance(pointOnRay);
        distance.Should().BeApproximately(0, precision: 0.0001f);
    }

    [Fact]
    public void PerpendicularDistance_Vector3_PointOffsetPerpendicularly_ReturnsCorrectDistance()
    {
        var ray = new Ray(position: new Vector3(0, 2, 0), direction: new Vector3(1, 0, 0));
        var point = new Vector3(3, 6, 0);

        float distance = ray.PerpendicularDistance(point);
        distance.Should().BeApproximately(4, precision: 0.0001f);
    }

    [Fact]
    public void PerpendicularDistance_Vector3_PointBehindRay_StillComputesPerpendicularDistance()
    {
        var ray = new Ray(position: new Vector3(0, 0, 2), direction: new Vector3(1, 0, 0));
        var point = new Vector3(-2, 3, 2);

        float distance = ray.PerpendicularDistance(point);
        distance.Should().BeApproximately(3, precision: 0.0001f);
    }

    [Fact]
    public void AnyPerpendicular_ResultIsPerpendicularAndNormalized()
    {
        foreach (var vector in new[]
        {
            DoubleVector3.UnitX,
            DoubleVector3.UnitY,
            DoubleVector3.UnitZ,
            new DoubleVector3(1, 2, 3),
            new DoubleVector3(-5, 0.1, 0.2),
            new DoubleVector3(0, 0, -7)
        })
        {
            var perpendicular = vector.AnyPerpendicular();

            perpendicular.Length().Should().BeApproximately(1, 1e-10);
            DoubleVector3.Dot(perpendicular, vector).Should().BeApproximately(0, 1e-10);
        }
    }
}
