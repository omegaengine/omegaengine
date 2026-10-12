using System;
using System.IO;
using AlphaFramework.World.Components;
using AlphaFramework.World.Terrains;
using AwesomeAssertions;
using FrameOfReference.World.Positionables;
using FrameOfReference.World.Templates;
using NanoByte.Common.Storage;
using System.Numerics;
using Xunit;

namespace FrameOfReference.World;

[CollectionDefinition(nameof(UniverseWaypointTest), DisableParallelization = true)] // Saving a Universe temporarily masks the TemplateData of all entities
[Collection(nameof(UniverseWaypointTest))]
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

    [Fact]
    public void SavingMidWalkDoesNotRecordArrival()
    {
        using var tempDir = new TemporaryDirectory("omegaengine-test");
        _universe.Positionables.Add(new Waypoint {TargetEntity = "Walker", ActivationTime = 0, Position = new(500, 100)});
        var session = CreateSessionWithMap(tempDir);
        session.UpdateTo(1);
        var positionAtSave = _entity.Position;

        session = SaveAndLoad(session, tempDir);
        var entity = session.Universe.GetEntity("Walker")!;
        var waypoint = entity.Waypoints[0];

        session.UpdateTo(1.1);
        entity.Position.X.Should().BeGreaterThan(positionAtSave.X, because: "it should keep walking");
        waypoint.ArrivalTimeSpecified.Should().BeFalse();

        session.UpdateTo(5);
        entity.Position.Should().Be(new Vector2(500, 100));
        waypoint.ArrivalTime.Should().BeApproximately(2, precision: 0.05);

        session.UpdateTo(-0.1);
        entity.Position.Should().Be(new Vector2(100, 100));
    }

    [Fact]
    public void UnreachableTargetCountsAsArrived()
    {
        var waypoint = new Waypoint {TargetEntity = "Walker", ActivationTime = 0, Position = new(-100, -100)};
        _universe.Positionables.Add(waypoint);

        new Session(_universe).UpdateTo(0.1);

        _entity.Position.Should().Be(new Vector2(100, 100));
        waypoint.ArrivalTimeSpecified.Should().BeTrue();
    }

    [Fact]
    public void MakeAllNpcPreservesWaypointOrigin()
    {
        using var tempDir = new TemporaryDirectory("omegaengine-test");
        _entity.IsPlayerControlled = true;
        var session = CreateSessionWithMap(tempDir);
        _universe.PlayerMove(_entity, target: new(500, 100));
        session.UpdateTo(1);

        _universe.MakeAllNpc();
        session = SaveAndLoad(session, tempDir);

        var entity = session.Universe.GetEntity("Walker")!;
        entity.Waypoints[0].Position.Should().Be(entity.Position);
        entity.Waypoints[0].OriginPosition.Should().Be(new Vector2(100, 100));

        session.UpdateTo(-0.1);
        entity.Position.Should().Be(new Vector2(100, 100));
    }

    [Fact]
    public void MakeAllNpcStopsWalkingUnits()
    {
        _entity.IsPlayerControlled = true;
        var session = new Session(_universe);
        _universe.PlayerMove(_entity, target: new(500, 100));
        session.UpdateTo(1);
        var positionAtStop = _entity.Position;

        _universe.MakeAllNpc();
        session.UpdateTo(1.5);
        _entity.Position.Should().Be(positionAtStop);

        session.UpdateTo(-0.1);
        _entity.Position.Should().Be(new Vector2(100, 100));
    }

    /// <summary>
    /// Creates a session for <see cref="_universe"/> with a map file that terrain data can be loaded from.
    /// </summary>
    private Session CreateSessionWithMap(string directory)
    {
        string mapPath = Path.Combine(directory, "test.FrameOfReferenceMap");
        new Universe(_universe.Terrain).Save(mapPath);
        return new(_universe) {MapSourceFile = mapPath};
    }

    private static Session SaveAndLoad(Session session, string directory)
    {
        string savePath = Path.Combine(directory, "test.FrameOfReferenceSave");
        session.Save(savePath);
        return Session.Load(savePath);
    }
}
