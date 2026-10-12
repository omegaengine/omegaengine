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
using System.ComponentModel;
using System.Linq;
using System.Xml.Serialization;
using AlphaFramework.World;
using AlphaFramework.World.Positionables;
using AlphaFramework.World.Terrains;
using FrameOfReference.World.Positionables;
using FrameOfReference.World.Templates;
using JetBrains.Annotations;
using NanoByte.Common.Native;
using System.Numerics;

namespace FrameOfReference.World;

/// <summary>
/// Contents of a game world. Corresponds to a map file.
/// </summary>
public sealed partial class Universe : CoordinateUniverse<Vector2>
{
    /// <summary>
    /// Creates a new game world.
    /// </summary>
    /// <param name="terrain">The terrain for the game world.</param>
    public Universe(Terrain<TerrainTemplate> terrain)
    {
        TerrainSerialize = terrain;
    }

    private void OnSkyboxChanged() => SkyboxChanged?.Invoke();

    /// <summary>
    /// Occurs when <see cref="Skybox"/> was changed.
    /// </summary>
    public event Action? SkyboxChanged;

    /// <summary>
    /// The name of the skybox to use for this map; may be <c>null</c> or empty.
    /// </summary>
    [DefaultValue(""), Category("Effects"), Description("The name of the skybox to use for this map; may be null or empty.")]
    public string? Skybox { get; set => value.To(ref field, OnSkyboxChanged); }

    /// <inheritdoc/>
    [Browsable(false)]
    [XmlElement(typeof(Entity)), XmlElement(typeof(Water)),
     XmlElement(typeof(Waypoint)), XmlElement(typeof(Trigger)),
     XmlElement(typeof(CameraState<Vector2>), ElementName = "CameraState"), XmlElement(typeof(BenchmarkPoint<Vector2>), ElementName = "BenchmarkPoint")]
    public override MonitoredCollection<Positionable<Vector2>> Positionables { get; } = [];

    /// <summary>
    /// The <see cref="Terrain"/> on which <see cref="Entity"/>s are placed.
    /// </summary>
    /// <exception cref="InvalidOperationException">The <see cref="Terrain"/> could not be properly loaded from the file.</exception>
    /// <remarks>Is not serialized/stored, <see cref="TerrainSerialize"/> is used for that.</remarks>
    [XmlIgnore, Browsable(false)]
    public Terrain<TerrainTemplate> Terrain
    {
        get
        {
            if (TerrainSerialize is {DataLoaded: false} && WindowsUtils.IsWindows7) LoadTerrainData();
            return TerrainSerialize;
        }
        set => TerrainSerialize = value;
    }

    /// <summary>
    /// The current position and direction of the camera in the game.
    /// </summary>
    /// <remarks>This is updated only when leaving the game, not continuously.</remarks>
    [Browsable(false)]
    public CameraState<Vector2>? CurrentCamera { get; set; }

    #region Update
    /// <inheritdoc/>
    public override void Update(double elapsedGameTime)
    {
        WrapWaypoints();
        base.Update(elapsedGameTime);
        LightPhase += (float)(elapsedGameTime * LightPhaseSpeedFactor);
    }

    /// <inheritdoc/>
    protected override void Update(IUpdateable updateable, double elapsedGameTime)
    {
        if (updateable is Entity entity) HandleWaypoints(entity, elapsedGameTime);

        base.Update(updateable, elapsedGameTime);
    }
    #endregion

    #region Entities
    /// <summary>
    /// Retrieves an <see cref="Entity"/> from <see cref="Positionables"/> by its name.
    /// </summary>
    /// <returns>The first matching <see cref="Entity"/>; <c>null</c> if there is no match.</returns>
    public Entity? GetEntity(string name) => Positionables.OfType<Entity>().FirstOrDefault(x => x.Name == name);

    /// <summary>
    /// Retrieves an <see cref="Trigger"/> from <see cref="Positionables"/> by its name.
    /// </summary>
    /// <returns>The first matching <see cref="Trigger"/>; <c>null</c> if there is no match.</returns>
    public Trigger? GetTrigger(string name) => Positionables.OfType<Trigger>().FirstOrDefault(x => x.Name == name);

    /// <summary>
    /// Retrieves an <see cref="CameraState{TCoordinates}"/> from <see cref="Positionables"/> by its name.
    /// </summary>
    /// <returns>The first matching <see cref="CameraState{TCoordinates}"/>; <c>null</c> if there is no match.</returns>
    public CameraState<Vector2>? GetCamera(string name) => Positionables.OfType<CameraState<Vector2>>().FirstOrDefault(x => x.Name == name);

    /// <summary>
    /// Makes a player-controlled <see cref="Entity"/> move towards a <paramref name="target"/>.
    /// </summary>
    public void PlayerMove(Entity entity, Vector2 target)
    {
        #region Sanity checks
        if (entity == null) throw new ArgumentNullException(nameof(entity));
        #endregion

        if (!entity.IsPlayerControlled || entity.TemplateData?.Movement == null) return;

        entity.Waypoints.Add(new() {TargetEntity = entity.Name, ActivationTime = GameTime, Position = target, OriginPosition = entity.Position});
        entity.ActiveWaypointIndex = entity.Waypoints.Count - 1;

        StartMoving(entity, target);
    }

    /// <summary>
    /// Turns a specific <see cref="Entity"/> into a player-controlled character.
    /// </summary>
    /// <exception cref="KeyNotFoundException">Entity not found.</exception>
    [UsedImplicitly]
    public void MakePlayerControlled(string name)
    {
        var entity = GetEntity(name) ?? throw new KeyNotFoundException($"Entity not found: {name}");

        // Remove any recorded paths
        entity.Waypoints.RemoveAll(x => (x.ArrivalTimeSpecified ? x.ArrivalTime : x.ActivationTime) >= GameTime);
        entity.CurrentPath = null;

        // Reactivates all associated triggers
        foreach (var trigger in Positionables.OfType<Trigger>()
                                             .Where(x => x.TargetEntity == name && x.DueTime > GameTime))
            trigger.WasTriggered = false;

        entity.IsPlayerControlled = true;
    }

    /// <summary>
    /// Turns all <see cref="Entity"/>s into NPCs.
    /// </summary>
    [UsedImplicitly]
    public void MakeAllNpc()
    {
        foreach (var entity in Positionables.OfType<Entity>().Where(x => x.IsPlayerControlled))
        {
            entity.IsPlayerControlled = false;

            // Prevent characters from finishing last pathfinding command after player control was removed
            entity.CurrentPath = null;
            foreach (var openWaypoint in entity.Waypoints.Where(x => !x.ArrivalTimeSpecified))
            {
                // Preserve the recorded origin when changing the position
                bool originPositionSpecified = openWaypoint.OriginPositionSpecified;
                openWaypoint.Position = entity.Position;
                openWaypoint.OriginPositionSpecified = originPositionSpecified;

                openWaypoint.ArrivalTime = GameTime;
            }
        }
    }
    #endregion
}
