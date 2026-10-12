/*
 * Copyright 2006-2014 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using OmegaEngine.Graphics.Cameras;
using OmegaEngine.Graphics.LightSources;
using System.Numerics;
using Vortice.Direct3D9;
using OmegaEngine.Graphics.Renderables;

namespace OmegaEngine.Graphics;

// This file contains code for the actual rendering
partial class View
{
    #region Events
    /// <summary>
    /// Occurs before the bodies in the <see cref="Scene"/> are culled against the <see cref="Camera"/>'s view frustum, once their floating origins are up-to-date.
    /// </summary>
    /// <remarks>
    /// <para>Unlike <see cref="PreRender"/>, changes to the <see cref="Camera"/>'s projection (e.g., its clip planes) made here are reflected in culling and in the <see cref="ChildViews"/>.</para>
    /// <para>Handlers may measure the bodies' floating bounding bodies against the <see cref="Camera"/>, but must not move or replace it.</para>
    /// </remarks>
    public event Action? PreCull;

    /// <summary>
    /// Occurs immediately before the <see cref="Scene"/> begins rendering.
    /// <see cref="ChildViews"/> will have been rendered already.
    /// </summary>
    public event Action? PreRender;
    #endregion

    //--------------------//

    #region Render scene
    /// <summary>
    /// Renders the <see cref="Scene"/> and any <see cref="FloatingModel"/>s to the back buffer.
    /// </summary>
    private void RenderSceneToBackBuffer()
    {
        Engine.Device.BeginScene();
        RenderScene();
        Engine.Device.EndScene();
    }

    /// <summary>
    /// Renders the <see cref="Scene"/> and any <see cref="FloatingModel"/>s to <see cref="RenderTarget"/>.
    /// </summary>
    private void RenderSceneToTexture()
    {
        // No alpha-channel in BackgroundColor, using FullAlpha instead
        _backgroundColor = Color.FromArgb(255, _backgroundColor);

        // Render the scene to a texture
        PrepareRenderTarget();
        RenderTarget.RenderTo(RenderScene);

        // Immediately output simple alpha-blended views
        if (!TextureRenderTarget && _effectivePostShaders.Count == 0)
        {
            Engine.State.SetTexture(RenderTarget);
            OutputRenderTarget(FullAlpha);
        }
    }

    /// <summary>
    /// Renders the <see cref="Scene"/> and any <see cref="FloatingModel"/>s.
    /// </summary>
    private void RenderScene()
    {
        // All shading arithmetic in the scene pass happens in linear space, so the result must be gamma-encoded on write.
        // Set inside Device.BeginScene and RenderTarget.RenderTo, so D3DXRenderToSurface's state save/restore can't strip it.
        Engine.State.SrgbWrite = SrgbOutput;
        try
        {
            RenderSceneHelper();
        }
        finally
        {
            Engine.State.SrgbWrite = false;
        }
    }

    private void RenderSceneHelper()
    {
        using (new ProfilerEvent("Render scene"))
        {
            RenderBackground();

            // Set up normal transformations for bodies
            Engine.State.ViewTransform = Camera.View;
            Engine.State.ProjectionTransform = Camera.Projection;

            if (Lighting)
            {
                foreach (var light in Scene.Lights)
                {
                    // Resolve positions of lights attached to renderables before transforming them into render space
                    if (light is PointLight pointLight) pointLight.UpdatePosition();
                    if (light is IFloatingOriginAware floatingLight) floatingLight.SetFloatingOrigin(Camera);
                }
            }

            #region Render bodies
            // Opaque bodies
            if (_sortedOpaqueBodies.Count > 0)
            {
                using (new ProfilerEvent("Render solid bodies"))
                    _sortedOpaqueBodies.ForEach(RenderBody);
            }

            // Terrain
            if (_sortedTerrains.Count > 0)
            {
                using (new ProfilerEvent("Render terrains"))
                    _sortedTerrains.ForEach(RenderBody);
            }

            // Water
            if (_sortedWaters.Count > 0)
            {
                using (new ProfilerEvent("Render waters"))
                { // Render back-to-front
                    for (int i = _sortedWaters.Count - 1; i >= 0; i--)
                        RenderBody(_sortedWaters[i]);
                }
            }

            // Transparent bodies
            if (_sortedTransparentBodies.Count > 0)
            {
                using (new ProfilerEvent("Render transparent bodies"))
                { // Render back-to-front
                    for (int i = _sortedTransparentBodies.Count - 1; i >= 0; i--)
                        RenderBody(_sortedTransparentBodies[i]);
                }
            }
            #endregion
        }

        #region Floating models
        if (FloatingModels.Count > 0)
        {
            using (new ProfilerEvent("Render floating models"))
            {
                // Clear ZBuffer and turn off view transformation so the models float on top of everything else
                Engine.Device.Clear(ClearFlags.ZBuffer, Color.Black, 1.0f, 0);
                Engine.State.ViewTransform = Matrix4x4.Identity;

                foreach (FloatingModel model in FloatingModels.Where(model => model.Visible))
                {
                    // ReSharper disable once AccessToForEachVariableInClosure
                    using (new ProfilerEvent(() => $"Render {model}"))
                        RenderWithDepthBias(model, new(Camera, Pass));
                }
            }
        }
        #endregion
    }
    #endregion

    #region Render background
    /// <summary>
    /// Renders the back of the <see cref="Scene"/>
    /// </summary>
    protected virtual void RenderBackground()
    {
        #region Clearing
        // BackgroundColor is already gamma-encoded and must land in the render target unchanged.
        // Whether Device.Clear honors SrgbWriteEnable is hardware-dependent (classic Direct3D 9 parts ignore it,
        // DX10-class ones apply it), so turn the conversion off rather than relying on either behavior.
        bool srgbWrite = Engine.State.SrgbWrite;
        Engine.State.SrgbWrite = false;

        if (_backgroundColor.A == 255 && _backgroundColor != Color.Empty)
        {
            using (new ProfilerEvent("Clear ZBuffer and BackBuffer"))
                Engine.Device.Clear(ClearFlags.ZBuffer | ClearFlags.Target, Color.FromArgb(0, BackgroundColor), 1.0f, 0);
        }
        else
        {
            using (new ProfilerEvent("Clear ZBuffer"))
                Engine.Device.Clear(ClearFlags.ZBuffer, Color.Black, 1.0f, 0);

            if (_backgroundColor.A != 255)
            {
                using (new ProfilerEvent("Taint background"))
                {
                    Engine.State.ZBufferMode = ZBufferMode.Off;

                    // Draw alpha blended quad for transparent background color
                    Engine.State.AlphaBlend = 255 - BackgroundColor.A;
                    Engine.DrawQuadColored(BackgroundColor);

                    Engine.State.ZBufferMode = ZBufferMode.Normal;
                }
            }
        }

        Engine.State.SrgbWrite = srgbWrite;
        #endregion

        #region Skybox
        if (Scene.Skybox is { Visible: true } && !Fog)
        {
            // Render first, before all other entities using simplified transformations
            using (new ProfilerEvent(() => $"Render {Scene.Skybox}"))
            {
                // Render Skybox with no ZBuffer and no positioning information
                Engine.State.ZBufferMode = ZBufferMode.Off;
                Engine.State.ViewTransform = Camera.SimpleView;
                Engine.State.ProjectionTransform = Camera.SimpleProjection;
                Scene.Skybox.Render(new(Camera, Pass));
                Engine.State.ZBufferMode = ZBufferMode.Normal;
            }
        }
        #endregion
    }
    #endregion

    #region Render body
    private GetEffectiveLights? _getEffectiveLights;

    /// <summary>
    /// Renders a <see cref="PositionableRenderable"/> from the <see cref="Scene"/>
    /// </summary>
    /// <param name="body">The <see cref="PositionableRenderable"/> to render</param>
    protected virtual void RenderBody(PositionableRenderable body)
    {
        #region Sanity checks
        if (body == null) throw new ArgumentNullException(nameof(body));
        #endregion

        body.SetFloatingOrigin(Camera);

        // Cache the delegate to avoid allocating a new one for every body
        var lights = Lighting ? (_getEffectiveLights ??= Scene.GetEffectiveLights) : null;

        using (new ProfilerEvent(() => $"Render {body}"))
            RenderWithDepthBias(body, new(Camera, Pass, lights));
    }

    /// <summary>
    /// Renders a <see cref="PositionableRenderable"/> with its <see cref="PositionableRenderable.DepthBias"/> and <see cref="PositionableRenderable.SlopeScaleDepthBias"/> applied.
    /// </summary>
    private void RenderWithDepthBias(PositionableRenderable body, RenderContext context)
    {
        Engine.State.DepthBias = body.DepthBias;
        Engine.State.SlopeScaleDepthBias = body.SlopeScaleDepthBias;
        try
        {
            body.Render(context);
        }
        finally
        {
            Engine.State.DepthBias = 0;
            Engine.State.SlopeScaleDepthBias = 0;
        }
    }
    #endregion

    //--------------------//

    /// <summary>
    /// Renders the view
    /// </summary>
    internal virtual void Render()
    {
        #region Sanity checks
        if (IsDisposed) throw new ObjectDisposedException(ToString());
        #endregion

        // Culling-debug information
        RenderedInLastFrame = true;
        Engine.QueueFrameReset(this);

        #region Camera
        // If a transition camera has finished, replace it with the final target
        if (Camera is TransitionCamera { IsComplete: true } && _transitionTargetCamera != null)
        {
            Camera = _transitionTargetCamera;
            _transitionTargetCamera = null;
        }

        // Update transformation matrices
        Camera.Size = new(_viewport.Width, _viewport.Height);
        #endregion

        using (new ProfilerEvent(() => $"Sort bodies for {this}"))
            SortBodies();

        #region Child views
        if (_childViews.Count > 0)
        {
            using (new ProfilerEvent(() => $"Child views of {this}"))
                HandleChildViews();
        }
        #endregion

        using (new ProfilerEvent(() => $"Render {this}"))
        {
            PreRender?.Invoke();

            // Render targets apply their own viewport
            if (!TextureRenderTarget) Engine.Device.Viewport = _viewport;
            Engine.State.CullMode = InvertCull ? Cull.Clockwise : Cull.Counterclockwise;

            // Setup fog
            if (Fog)
            {
                Engine.State.Fog = true;
                Engine.State.FogColor = _backgroundColor;
                Engine.State.FogStart = Camera.NearClip;
                Engine.State.FogEnd = Camera.FarClip;
            }
            else Engine.State.Fog = false;

            // Activate render-to-texture for external render targets and alpha blending
            bool sceneOnBackBuffer = !TextureRenderTarget && FullAlpha == 0;

            // Affects how the scene is rendered, so must happen first
            UpdateEffectivePostShaders();

            // Render scene
            if (sceneOnBackBuffer) RenderSceneToBackBuffer();
            else RenderSceneToTexture();

            // Post-screen shaders
            if (_effectivePostShaders.Count > 0)
            {
                using (new ProfilerEvent("Applying post-screen shaders"))
                    ApplyPostShaders(sceneOnBackBuffer);
            }
        }
    }
}
