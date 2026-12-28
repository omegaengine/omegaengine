/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System.Collections.Generic;
using AwesomeAssertions;
using OmegaEngine.Assets;
using OmegaEngine.Graphics.Cameras;
using Xunit;

namespace OmegaEngine.Graphics.Renderables;

public class CpuParticleSystemTest : EngineTestBase
{
    [Fact]
    public void UpdatesParticlesWithoutThrowing()
    {
        using var system = new PokableParticleSystem {Preset = new CpuParticlePreset()};

        // Setting the engine creates the sprite vertex buffer and loads the sprite textures
        system.Engine = Engine;

        // Warming up and advancing the simulation must not throw
        system.Invoking(s => s.Poke()).Should().NotThrow();
        system.Invoking(s => s.Poke()).Should().NotThrow();
    }

    [Fact]
    public void SpreadsParticlesSpawnedInOneStepAlongTheirPath()
    {
        var parameters = new CpuParticleParameters {LifeTime = 10, Size = 1};
        using var system = new PokableParticleSystem
        {
            Preset = new()
            {
                LowerParameters1 = parameters,
                UpperParameters1 = parameters,
                SpawnRate = 100,
                Gravity = new(0, 0, -1),
                WarmupTime = 0.1f // Two update steps, spawning about ten particles
            },
            LocalSpace = true
        };
        system.Engine = Engine;
        system.ApplyGravity();

        system.Poke();

        var depths = new List<double>();
        system.ForEachFirstLifeParticle(particle => depths.Add(particle.Position.Z));
        depths.Should().HaveCountGreaterThanOrEqualTo(9);
        depths.Should().OnlyHaveUniqueItems(because: "particles spawned within one step must not start out at the same place");
    }

    [Fact]
    public void UpdatesOncePerFrameWhenRenderedInMultipleViews()
    {
        var parameters = new CpuParticleParameters {LifeTime = 10, Size = 1};
        var system = new CpuParticleSystem
        {
            Preset = new() {LowerParameters1 = parameters, UpperParameters1 = parameters, SpawnRate = 100}
        };
        using var scene = new Scene {Positionables = {system}};
        AddView(scene);
        AddView(scene);

        Render();
        Render(elapsedGameTime: 0.105);

        system.RenderCount.Should().Be(2);
        int count = 0;
        system.ForEachFirstLifeParticle(_ => count++);
        count.Should().Be(10, "particles should be spawned for one frame, not once per view");
    }

    [Fact]
    public void ReplacingPresetReloadsTextures()
    {
        var system = new CpuParticleSystem {Preset = new() {Particle1Texture = "point.png"}};
        using var scene = new Scene {Positionables = {system}};
        AddView(scene);
        Render();
        GetTexture("point.png").ReferenceCount.Should().Be(1);

        system.Preset = new(); // Uses the default texture
        Render();

        system.RenderCount.Should().Be(1);
        GetTexture("point.png").ReferenceCount.Should().Be(0);
        GetTexture("fire.png").ReferenceCount.Should().Be(1);
    }

    [Fact]
    public void ChangingSharedPresetReloadsTexturesForAllSystems()
    {
        var preset = new CpuParticlePreset {Particle1Texture = "point.png"};
        using var scene = new Scene {Positionables = {new CpuParticleSystem {Preset = preset}, new CpuParticleSystem {Preset = preset}}};
        AddView(scene);
        Render();
        GetTexture("point.png").ReferenceCount.Should().Be(2);

        preset.Particle1Texture = "smoke.png";
        Render();

        GetTexture("point.png").ReferenceCount.Should().Be(0);
        GetTexture("smoke.png").ReferenceCount.Should().Be(2);
    }

    private XTexture GetTexture(string name) => XTexture.Get(Engine, System.IO.Path.Combine("Particles", name))!;

    private void AddView(Scene scene)
        => Engine.Views.Add(new View(scene, new ArcballCamera {Radius = 20, NearClip = 1, FarClip = 100}));

    /// <summary>Exposes the protected per-frame update hook for testing.</summary>
    private sealed class PokableParticleSystem : CpuParticleSystem
    {
        public void Poke() => OnPreRender();

        /// <summary>Takes the preset's gravity into the emitter's frame, as rendering a frame would.</summary>
        public void ApplyGravity() => RecalcRenderTransform();
    }
}
