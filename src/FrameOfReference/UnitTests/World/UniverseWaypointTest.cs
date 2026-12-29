using System;
using AlphaFramework.World.Components;
using AlphaFramework.World.Terrains;
using AwesomeAssertions;
using FrameOfReference.World.Positionables;
using FrameOfReference.World.Templates;
using SlimDX;
using Xunit;

namespace FrameOfReference.World;

public class UniverseWaypointTest
{
    private readonly Universe _universe = new(new Terrain<TerrainTemplate>(new TerrainSize(60, 60, stretchH: 10, stretchV: 2)));

    private readonly Entity _entity = new()
    {
        Name = "Walker",
        Position = new(100, 100),
        TemplateData = new() {Name = "Walker", Movement = new Movement {Speed = 200}}
    };

    public UniverseWaypointTest()
    {
        _universe.Positionables.Add(_entity);
    }

    [Theory]
    [InlineData(100, 100, 500, 100)]
    [InlineData(100, 100, 100, 500)]
    [InlineData(100, 100, 500, 500)]
    [InlineData(105, 105, 495, 105)] // Not aligned with the pathfinding grid
    [InlineData(105, 105, 495, 495)]
    [InlineData(495, 105, 105, 105)]
    public void UnitFacesWalkingDirectionAfterRewind(float originX, float originY, float targetX, float targetY)
    {
        _entity.Position = new(originX, originY);
        _universe.Positionables.Add(new Waypoint {TargetEntity = "Walker", ActivationTime = 1, Position = new(targetX, targetY)});
        var session = new Session(_universe);

        session.UpdateTo(1.03); // Just started walking
        float walkingRotation = _entity.Rotation;

        session.UpdateTo(6);
        _entity.Position.Should().Be(new Vector2(targetX, targetY));

        session.UpdateTo(0.5);
        _entity.Position.Should().Be(new Vector2(originX, originY));
        Math.Cos((_entity.Rotation - walkingRotation) * Math.PI / 180).Should().BeApproximately(1, precision: 0.001);
    }
}
