/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using OmegaEngine.Assets;
using OmegaEngine.Foundation.Collections;
using OmegaEngine.Foundation;
using OmegaEngine.Foundation.Geometry;
using OmegaEngine.Graphics.Cameras;
using OmegaEngine.Graphics.VertexDecl;
using OmegaEngine.Foundation.Storage;
using OmegaEngine.Foundation.Light;
using System.Numerics;
using Vortice.Mathematics;
using Vortice.Direct3D9;

namespace OmegaEngine.Graphics.Renderables;

/// <summary>
/// A particle system whose particles are tracked by the CPU.
/// </summary>
public class CpuParticleSystem : PositionableRenderable
{
    private readonly Pool<CpuParticle>
        _firstLifeParticles = new(),
        _secondLifeParticles = new();

    /// <summary>A free-list of <see cref="CpuParticle"/>s to be reused</summary>
    private readonly Stack<CpuParticle> _deadParticles = new();

    private IDirect3DVertexBuffer9? _vb;
    private XMaterial
        _material1 = XMaterial.Default,
        _material2 = XMaterial.Default;

    /// <summary>
    /// The configuration of this particle system.
    /// </summary>
    [Browsable(false)]
    public required CpuParticlePreset Preset
    {
        get;
        set
        {
            Alpha = Math.Max(value.Particle1Alpha, value.Particle2Alpha);
            BoundingSphere = value.CalculateBoundingSphere();
            field = value;
        }
    } = new();

    /// <summary>
    /// Controls whether particles are tracked relative to the particle system instead of world space.
    /// </summary>
    /// <remarks>When <c>true</c>, moving the particle system moves all existing particles along with it.</remarks>
    [Description("Controls whether particles are tracked relative to the particle system instead of world space.")]
    public bool LocalSpace { get; set; }

    /// <summary>
    /// Creates a new particle system.
    /// </summary>
    public CpuParticleSystem()
    {
        Pickable = false;
        RenderIn = ViewType.NormalOnly;
    }

    /// <summary>
    /// Resets the particle system to its initial state.
    /// </summary>
    public void Reset()
    {
        _firstLifeParticles.RemoveAll(_deadParticles.Push);
        _secondLifeParticles.RemoveAll(_deadParticles.Push);
        _newParticlesBuffer = 0;
        _warmedUp = false;
    }

    private bool _warmedUp;

    /// <inheritdoc />
    protected override void OnPreRender()
    {
        base.OnPreRender();

        // Only update once per frame, even when rendered in multiple views
        if (RenderCount > 0) return;

        double elapsedTime = GetElapsedTime();

        using (new ProfilerEvent("Update particles"))
        {
            // Update in fixed intervals to increase accuracy
            const float updateInterval = 0.06f;
            while (elapsedTime > updateInterval)
            {
                UpdateParticles(updateInterval);
                elapsedTime -= updateInterval;
            }
            UpdateParticles((float)elapsedTime);
        }
    }

    private double GetElapsedTime()
    {
        if (!_warmedUp)
        {
            _warmedUp = true;
            return Preset.WarmupTime;
        }

        float maxStep = Math.Max(Preset.WarmupTime, 0.2f);
        return (Math.Abs(Engine.LastFrameGameTime) * Preset.Speed).Clamp(0, maxStep);
    }

    private float _newParticlesBuffer;

    /// <summary>
    /// Updates all particles in the system
    /// </summary>
    /// <param name="elapsedTime">How many seconds have passed since the last call of this function</param>
    private void UpdateParticles(float elapsedTime)
    {
        UpdateFirstLifeParticles(elapsedTime);
        UpdateSecondLifeParticles(elapsedTime);

        // Don't add new particles if the maximum amount has been reached
        if (_firstLifeParticles.Count + _secondLifeParticles.Count >= Preset.MaxParticles) return;

        SpawnNewParticles(elapsedTime);
    }

    private void UpdateFirstLifeParticles(float elapsedTime)
    {
        // Similar to a foreach loop, but allows you to remove elements while iterating
        _firstLifeParticles.RemoveWhere(particle =>
        {
            UpdateParticle(particle, elapsedTime);

            // Identify particles that have died
            if (!particle.Alive)
            {
                _deadParticles.Push(particle);
                return true; // Remove from the pool
            }

            // Identify particles that have begun their second life
            if (particle.SecondLife)
            {
                particle.Color = RandomUtils.GetRandomColor(Preset.LowerParameters2.Color, Preset.UpperParameters2.Color).ToColor4();
                _secondLifeParticles.Add(particle);
                return true; // Remove from the pool
            }

            return false; // Keep in the pool
        });
    }

    private void UpdateSecondLifeParticles(float elapsedTime)
    {
        // Similar to a foreach loop, but allows you to remove elements while iterating
        _secondLifeParticles.RemoveWhere(particle =>
        {
            UpdateParticle(particle, elapsedTime);

            // Identify particles that have died
            if (!particle.Alive)
            {
                _deadParticles.Push(particle);
                return true; // Remove from the pool
            }

            return false; // Keep in the pool
        });
    }

    private void SpawnNewParticles(float elapsedTime)
    {
        // Use a float buffer so that decimals don't get lost
        _newParticlesBuffer += elapsedTime * Preset.SpawnRate;
        while (_newParticlesBuffer >= 1)
        {
            _newParticlesBuffer--;

            var particle = AddParticle();
            float age = _newParticlesBuffer / Preset.SpawnRate;
            if (age > 0) UpdateParticle(particle, age);
        }
    }

    /// <summary>
    /// Updates a specific particle
    /// </summary>
    /// <param name="particle">The particle to update</param>
    /// <param name="elapsedTime">How many seconds have passed since the update of this particle</param>
    private void UpdateParticle(CpuParticle particle, float elapsedTime)
    {
        ApplyGlobalForces(particle, elapsedTime);
        ApplyEmitterForces(particle, elapsedTime);
        particle.Update(elapsedTime);
    }

    private void ApplyGlobalForces(CpuParticle particle, float elapsedTime)
    {
        particle.Velocity += _effectiveGravity * elapsedTime;

        if (Preset.RandomAcceleration > 0)
            particle.Velocity += RandomUtils.GetRandomPointInsideSphere(Preset.RandomAcceleration * (float)Math.Sqrt(elapsedTime));
    }

    /// <summary>
    /// The world-space origin of the emitter's local coordinate system, including any shift from <see cref="PositionableRenderable.PreTransform"/> and parent renderables.
    /// </summary>
    private DoubleVector3 EmitterOrigin => ToWorld(default);

    private void ApplyEmitterForces(CpuParticle particle, float elapsedTime)
    {
        var particleOffset = LocalSpace ? new() : EmitterOrigin;
        Vector3 particlePosition = particle.Position.ApplyOffset(particleOffset);
        float particleDistance = particlePosition.Length();
        Vector3 particleDirection = VectorMath.NormalizeOrZero(particlePosition);

        if (particleDistance < Preset.EmitterRepelRange)
        {
            float repelFactor = 1 - (particleDistance / Preset.EmitterRepelRange);
            particle.Velocity += particleDirection * repelFactor * Preset.EmitterRepelSpeed * elapsedTime;
        }

        if (particleDistance > Preset.EmitterSuctionRange)
        {
            float suctionFactor = (particleDistance / Preset.EmitterSuctionRange) - 1;
            particle.Velocity -= particleDirection * suctionFactor * Preset.EmitterSuctionSpeed * elapsedTime;
        }
    }

    /// <summary>
    /// Adds a new particle with random values
    /// </summary>
    /// <returns>The added particle.</returns>
    private CpuParticle AddParticle()
    {
        var particleOffset = LocalSpace ? new() : EmitterOrigin;
        return AddParticle(
            particleOffset + RandomUtils.GetRandomPointInsideSphere(Preset.SpawnRadius),
            GetFirstLifeParameters(),
            GetSecondLifeParameters());
    }

    private CpuParticleParametersStruct GetFirstLifeParameters()
    {
        // ReSharper disable CompareOfFloatsByEqualityOperator
        return new()
        {
            LifeTime = Preset.InfiniteLifetime1
                ? CpuParticleParameters.InfiniteFlag
                : RandomUtils.GetRandomFloat(Preset.LowerParameters1.LifeTime, Preset.UpperParameters1.LifeTime),
            Size = RandomUtils.GetRandomFloat(Preset.LowerParameters1.Size, Preset.UpperParameters1.Size),
            DeltaSize = RandomUtils.GetRandomFloat(Preset.LowerParameters1.DeltaSize, Preset.UpperParameters1.DeltaSize),
            Friction = RandomUtils.GetRandomFloat(Preset.LowerParameters1.Friction, Preset.UpperParameters1.Friction),
            Color = RandomUtils.GetRandomColor(Preset.LowerParameters1.Color, Preset.UpperParameters1.Color),
            DeltaColor = RandomUtils.GetRandomFloat(Preset.LowerParameters1.DeltaColor, Preset.UpperParameters1.DeltaColor)
        };
        // ReSharper restore CompareOfFloatsByEqualityOperator
    }

    private CpuParticleParametersStruct GetSecondLifeParameters()
    {
        return new()
        {
            LifeTime = Preset.InfiniteLifetime2
                ? CpuParticleParameters.InfiniteFlag
                : RandomUtils.GetRandomFloat(Preset.LowerParameters2.LifeTime, Preset.UpperParameters2.LifeTime),
            Size = RandomUtils.GetRandomFloat(Preset.LowerParameters2.Size, Preset.UpperParameters2.Size),
            DeltaSize = RandomUtils.GetRandomFloat(Preset.LowerParameters2.DeltaSize, Preset.UpperParameters2.DeltaSize),
            Friction = RandomUtils.GetRandomFloat(Preset.LowerParameters2.Friction, Preset.UpperParameters2.Friction),
            Color = RandomUtils.GetRandomColor(Preset.LowerParameters2.Color, Preset.UpperParameters2.Color),
            DeltaColor = RandomUtils.GetRandomFloat(Preset.LowerParameters2.DeltaColor, Preset.UpperParameters2.DeltaColor)
        };
    }

    /// <summary>
    /// Adds a new particle
    /// </summary>
    /// <param name="position">The initial position of the particle</param>
    /// <param name="parameters1">The initial configuration of this particle</param>
    /// <param name="parameters2">The configuration this particle will take in its "second life"</param>
    /// <returns>The added particle.</returns>
    private CpuParticle AddParticle(DoubleVector3 position, CpuParticleParametersStruct parameters1, CpuParticleParametersStruct parameters2)
    {
        CpuParticle particle;
        if (_deadParticles.Count > 0)
        {
            particle = _deadParticles.Pop();
            particle.Alive = true;
            particle.Position = position;
            particle.Velocity = default;
            particle.Parameters1 = parameters1;
            particle.Parameters2 = parameters2;
            particle.Color = parameters1.Color.ToColor4();
            particle.SecondLife = false;
        }
        else particle = new(position, parameters1, parameters2);

        _firstLifeParticles.Add(particle);
        return particle;
    }

    /// <summary>
    /// Calls <paramref name="action"/> for every particle in its first life, for testing.
    /// </summary>
    internal void ForEachFirstLifeParticle(Action<CpuParticle> action) => _firstLifeParticles.ForEach(action);

    /// <summary>
    /// The names of the textures <see cref="_material1"/> and <see cref="_material2"/> were loaded for.
    /// </summary>
    private (string Texture1, string Texture2) _loadedTextures;

    /// <summary>
    /// Loads the textures for the <see cref="CpuParticle"/> sprites if they have not been loaded yet or have changed
    /// </summary>
    private void UpdateSpriteTextures()
    {
        var textures = (Preset.Particle1Texture, Preset.Particle2Texture);
        if (textures == _loadedTextures) return;

        // Release previous textures
        _material1.ReleaseReference();
        _material2.ReleaseReference();

        _material1 = LoadSpriteMaterial(Preset.Particle1Texture);
        _material2 = LoadSpriteMaterial(Preset.Particle2Texture);

        _loadedTextures = textures;
    }

    /// <summary>
    /// Loads a sprite texture from the <c>Particles</c> subdirectory of the <c>Textures</c> content type and holds a reference to it.
    /// </summary>
    /// <param name="textureName">The file name of the texture; empty for none.</param>
    /// <returns>The textured material; <see cref="XMaterial.Default"/> if no texture is set or it cannot be found.</returns>
    private XMaterial LoadSpriteMaterial(string textureName)
    {
        if (string.IsNullOrEmpty(textureName)) return XMaterial.Default;

        string texture = Path.Combine("Particles", textureName);
        if (!ContentManager.FileExists("Textures", texture))
        {
            Log.Warn($"Particle texture '{texture}' not found");
            return XMaterial.Default;
        }

        XMaterial material = XTexture.Get(Engine, texture);
        material.HoldReference();
        return material;
    }

    private Vector3 _effectiveGravity;

    /// <inheritdoc/>
    protected override void RecalcRenderTransform()
    {
        base.RecalcRenderTransform();

        // Gravity is a direction in the emitter's own coordinate system, so it must not be affected by camera-dependent effects
        _effectiveGravity = Vector3.TransformNormal(Preset.Gravity, PhysicalTransform);
    }

    /// <inheritdoc/>
    internal override void Render(RenderContext context)
    {
        base.Render(context);

        // Reload textures when they change
        UpdateSpriteTextures();

        // Note: Particle systems are never lit, and there is no user clip plane here, even if camera.ClipPlane is set.
        // Fixed-function draws with world-space clip planes make drivers mis-clip subsequent shader draws that use clip-space planes (e.g. terrain blocks vanishing in water views).
        // Particle systems are still culled against the clip plane at the body level by the view frustum check.

        RenderParticles(context.Camera);

        // Restore defaults
        Engine.State.ZBufferMode = ZBufferMode.Normal;
    }

    private void RenderParticles(Camera camera)
    {
        // Set shared settings for all particles
        Engine.State.FfpLighting = true;
        Engine.State.SetVertexBuffer(_vb ?? throw new InvalidOperationException());
        Engine.State.ZBufferMode = ZBufferMode.ReadOnly;
        bool fog = Engine.State.Fog;
        Engine.State.Fog = false;

        // Particles are exempt from the linear pipeline: presets are authored for gamma-space blending.
        // Summed in linear space, overlapping additive sprites no longer build up to a bright core and each sprite's
        // soft edge falls off steeply, which makes effects like fire dim and mottled. Particles are never lit, so
        // nothing is lost, and the look no longer depends on whether the driver blends sRGB targets in linear space.
        bool srgbWrite = Engine.State.SrgbWrite;
        Engine.State.SrgbWrite = false;
        Engine.State.SrgbTexture = false;

        var renderOffset = LocalSpace ? EmitterOrigin : new();

        if (_material1.DiffuseMap != null)
        {
            using (new ProfilerEvent("Render first-life particles"))
            {
                Engine.State.AlphaBlend = Preset.Particle1Alpha;
                Engine.State.SetTexture(_material1.DiffuseMap);
                _firstLifeParticles.ForEach(particle => particle.Render(Engine, camera, renderOffset));
            }
        }

        if (_material2.DiffuseMap != null && _secondLifeParticles.Count > 0)
        {
            using (new ProfilerEvent("Render second-life particles"))
            {
                Engine.State.AlphaBlend = Preset.Particle2Alpha;
                Engine.State.SetTexture(_material2.DiffuseMap);
                _secondLifeParticles.ForEach(particle => particle.Render(Engine, camera, renderOffset));
            }
        }

        Engine.State.SrgbWrite = srgbWrite;
        Engine.State.FfpLighting = false;
        Engine.State.Fog = fog;
    }

    protected override void OnEngineSet()
    {
        base.OnEngineSet();

        // Create single vertex for all particles
        PositionTextured[] vertexes =
        [
            new(new Vector3(-0.5f, 0.5f, 0), 0, 0),
            new(new Vector3(0.5f, 0.5f, 0), 1, 0),
            new(new Vector3(-0.5f, -0.5f, 0), 0, 1),
            new(new Vector3(0.5f, -0.5f, 0), 1, 1)
        ];
        _vb = Engine.Device.CreateVertexBuffer(vertexes, PositionTextured.Format);

        // Load textures for the first time
        UpdateSpriteTextures();
    }

    /// <inheritdoc/>
    protected override void OnDispose()
    {
        try
        {
            _material1.ReleaseReference();
            _material2.ReleaseReference();

            _vb?.Dispose();
        }
        finally
        {
            base.OnDispose();
        }
    }
}
