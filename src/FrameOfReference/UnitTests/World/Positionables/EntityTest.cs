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

using AlphaFramework.World.Components;
using AlphaFramework.World.Paths;
using AwesomeAssertions;
using System.Numerics;
using Xunit;

namespace FrameOfReference.World.Positionables;

public class EntityTest
{
    [Fact]
    public void TestGetCurrentWaypointIndex()
    {
        var entity = new Entity
        {
            Waypoints =
            {
                new() {ActivationTime = 1},
                new() {ActivationTime = 2, ArrivalTime = 3}
            }
        };

        entity.GetCurrentWaypointIndex(0).Should().Be(-1);
        entity.GetCurrentWaypointIndex(1.5).Should().Be(0);
        entity.GetCurrentWaypointIndex(2.5).Should().Be(1);
        entity.GetCurrentWaypointIndex(3.5).Should().Be(-1);
    }

    [Theory, InlineData(30), InlineData(2)]
    public void WalkingTimeIsIndependentOfNodeDistance(int nodeDistance)
    {
        const double stepSize = 0.015;
        var entity = GetWalkingEntity(target: new(600, 0));
        for (int x = nodeDistance; x <= 600; x += nodeDistance)
            entity.CurrentPath!.PathNodes.Enqueue(new(x, 0));

        double elapsedTime = 0;
        while (entity.CurrentPath != null && elapsedTime < 10)
        {
            entity.Update(stepSize);
            elapsedTime += stepSize;
        }

        elapsedTime.Should().BeApproximately(600 / 200.0, precision: stepSize * 1.01);
        entity.Position.Should().Be(new Vector2(600, 0));
    }

    [Fact]
    public void StepEndingExactlyOnNodeWithDuplicate()
    {
        var entity = GetWalkingEntity(target: new(60, 0));
        foreach (int x in new[] {30, 30, 60, 60})
            entity.CurrentPath!.PathNodes.Enqueue(new(x, 0));

        entity.Update(0.15);
        entity.Position.Should().Be(new Vector2(30, 0));

        entity.Update(0.15);
        entity.Position.Should().Be(new Vector2(60, 0));
        entity.CurrentPath.Should().BeNull();
    }

    private static Entity GetWalkingEntity(Vector2 target) => new()
    {
        TemplateData = new() {Name = "Walker", Movement = new Movement {Speed = 200}},
        CurrentPath = new StoredPath<Vector2> {Target = target}
    };
}
