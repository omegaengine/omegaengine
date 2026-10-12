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
using System.Drawing;
using System.Linq;
using OmegaEngine.Foundation.Geometry;
using OmegaEngine.Foundation.Light;
using OmegaEngine.Graphics.Cameras;
using OmegaEngine.Graphics.Renderables;
using OmegaEngine.Graphics.Shaders;
using System.Numerics;
using Vortice.Mathematics;
using Color = System.Drawing.Color;
using Viewport = Vortice.Direct3D9.Viewport;
using Vortice.Direct3D9;

namespace OmegaEngine.Graphics;

/// <summary>
/// Controls the rendering of a <see cref="OmegaEngine.Graphics.Scene"/> using a <see cref="Cameras.Camera"/>.
/// </summary>
/// <remarks>Multiple <see cref="View"/>s can share the same <see cref="OmegaEngine.Graphics.Scene"/>, but they should all have separate <see cref="Cameras.Camera"/>s.</remarks>
public partial class View : EngineElement, IFrameResettable, IViewpoint
{
    #region Variables
    #region Content
    private readonly bool _disposeScene;
    #endregion

    #region Background
    /// <summary>Does the background qaud need to be recreated?</summary>
    protected bool BackgroundQuadDirty = true;
    #endregion

    #region Render-to-texture
    /// <summary>An alternative surface to render onto instead of the back-buffer</summary>
    protected RenderTarget? RenderTarget;

    private RenderTarget? _secondaryRenderTarget;

    private Viewport _viewport;
    #endregion

    #endregion

    #region Properties
    /// <summary>
    /// Was this view rendered in this frame?
    /// </summary>
    /// <remarks>Used to debug culling methods</remarks>
    [Description("Was this view rendered in this frame?"), Category("Appearance")]
    public bool RenderedInLastFrame { get; private set; }

    #region Name
    /// <summary>
    /// Text value to make it easier to identify a particular view
    /// </summary>
    [Description("Text value to make it easier to identify a particular view"), Category("Design")]
    public string? Name { get; set; }

    public override string ToString()
    {
        string value = GetType().Name;
        if (!string.IsNullOrEmpty(Name))
            value += $": {Name}";
        return value;
    }
    #endregion

    #region Area
    /// <summary>
    /// The screen area this view should fill (all zero for fullscreen)
    /// </summary>
    [Description("The screen area this view should fill (all zero for fullscreen)"), Category("Layout")]
    public Rectangle Area
    {
        get;
        set
        {
            #region Sanity checks
            if (value.X < 0 || value.Y < 0 || value.Width < 0 || value.Height < 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            #endregion

            if (field.Size != value.Size)
            { // If the size of the area changes, the render targets will need to be recreated
                if (RenderTarget != null)
                {
                    RenderTarget.Dispose();
                    RenderTarget = null;
                }

                if (_secondaryRenderTarget != null)
                {
                    _secondaryRenderTarget.Dispose();
                    _secondaryRenderTarget = null;
                }
            }

            value.To(ref field, delegate
            {
                // Otherwise handled by OnEngineSet()
                if (IsEngineSet) UpdateViewport();
            });
        }
    }

    /// <summary>
    /// The center point of the actual render viewport in screen space.
    /// </summary>
    [Browsable(false)]
    public Point ViewportCenter => new(
        _viewport.X + _viewport.Width / 2,
        _viewport.Y + _viewport.Height / 2);
    #endregion

    #region Flags
    /// <summary>
    /// Shall the scene be rendered?
    /// </summary>
    [Description("Shall the scene be rendered?"), Category("Appearance")]
    public bool Visible { get; set; } = true;

    /// <summary>
    /// Cull clockwise instead of counter-clockwise?
    /// </summary>
    [Description("Cull clockwise instead of counter-clockwise?"), Category("Behavior")]
    public bool InvertCull { get; set; }

    /// <summary>
    /// The level of transparency from 0 (solid) to 255 (invisible) for the complete scene
    /// </summary>
    [Description("The level of transparency from 0 (solid) to 255 (invisible) for the complete scene"), Category("Appearance")]
    public virtual int FullAlpha { get; set; }

    /// <summary>
    /// Automatically apply a fog using <see cref="BackgroundColor"/> and the <see cref="Camera"/>s clip planes
    /// </summary>
    [Description("Automatically apply a fog using the background color and the camera clip planes"), Category("Appearance")]
    public virtual bool Fog { get; set; }

    /// <summary>
    /// Is lighting used in <see cref="RenderScene"/>?
    /// </summary>
    [Description("Is lighting used in rendering?"), Category("Appearance")]
    public virtual bool Lighting { get; set; }

    /// <summary>
    /// Does this <see cref="View"/> render to a texture <see cref="RenderTarget"/>? Only <c>true</c> for <see cref="TextureView"/>s.
    /// </summary>
    protected virtual bool TextureRenderTarget => false;

    /// <summary>
    /// Shall the output of <see cref="RenderScene"/> be gamma-encoded? <c>false</c> for views that hold data rather than color.
    /// </summary>
    /// <seealso cref="EngineState.SrgbWrite"/>
    protected virtual bool SrgbOutput => true;

    /// <summary>
    /// The kind of output <see cref="RenderScene"/> produces.
    /// </summary>
    internal virtual RenderPass Pass => RenderPass.Scene;
    #endregion

    #region Content
    private readonly EngineElementCollection<TextureView> _childViews = new();

    /// <summary>
    /// A list of <see cref="TextureView"/>s that are to be <see cref="Render"/>ed before this <see cref="View"/>.
    /// Usually only <see cref="Render"/>ed if a <see cref="PositionableRenderable"/> in <see cref="OmegaEngine.Graphics.Scene.Positionables"/> has it listed in <see cref="PositionableRenderable.RequiredViews"/>.
    /// </summary>
    /// <remarks>Will be disposed when <see cref="EngineElement.Dispose"/> is called.</remarks>
    [Browsable(false)]
    public ICollection<TextureView> ChildViews => _childViews;

    private Color _backgroundColor = Color.Black;

    /// <summary>
    /// The background color and fog color of this scene - <see cref="Color.Empty"/> for no background, may use alpha-channel if <see cref="FullAlpha"/> is not set
    /// </summary>
    [Description("The background color and fog color of this scene - Color.Empty for no background, may use alpha-channel if FullAlpha is not set"), Category("Appearance")]
    public Color BackgroundColor { set => value.To(ref _backgroundColor, ref BackgroundQuadDirty); get => _backgroundColor; }

    /// <summary>
    /// The scene containing the <see cref="PositionableRenderable"/>s to be rendered.
    /// </summary>
    /// <remarks>Will NOT be disposed when <see cref="EngineElement.Dispose"/> is called.</remarks>
    [Browsable(false)]
    public Scene Scene { get; }

    private readonly EngineElementCollection<FloatingModel> _floatingModels = new();

    /// <summary>
    /// A list of <see cref="FloatingModel"/>s to be overlayed on top of the <see cref="Scene"/>. Use this for UI-like elements, e.g. axis-arrows.
    /// </summary>
    /// <remarks>Will be disposed when <see cref="EngineElement.Dispose"/> is called.</remarks>
    [Browsable(false)]
    public ICollection<FloatingModel> FloatingModels => _floatingModels;

    private readonly EngineElementCollection<PostShader> _postShaders = new();

    /// <summary>
    /// A list of post-processing shaders to be applied after rendering the scene
    /// </summary>
    /// <remarks>Will be disposed when <see cref="EngineElement.Dispose"/> is called.</remarks>
    [Browsable(false)]
    public ICollection<PostShader> PostShaders => _postShaders;

    /// <summary>
    /// The camera describing how to look at the scene
    /// </summary>
    [Browsable(false)]
    public Camera Camera { get; set; }

    DoubleVector3 IViewpoint.Position => Camera.Position;
    Vector3 IViewpoint.Forward => Camera.Forward;
    Vector3 IViewpoint.Up => Camera.Up;
    #endregion

    #endregion

    #region Constructor
    /// <summary>
    /// Creates a new view for rendering
    /// </summary>
    /// <param name="scene">The scene containing the <see cref="PositionableRenderable"/>s to be rendered. Will NOT be disposed when <see cref="EngineElement.Dispose"/> is called.</param>
    /// <param name="camera">The <see cref="Camera"/> to look at the <see cref="Scene"/> with</param>
    /// <param name="area">The screen area this view should fill (leave empty for fullscreen)</param>
    public View(Scene scene, Camera camera, Rectangle area = new())
    {
        #region Sanity checks
        if (scene == null) throw new ArgumentNullException(nameof(scene));
        if (camera == null) throw new ArgumentNullException(nameof(camera));
        if (area.X < 0 || area.Y < 0 || area.Width < 0 || area.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(area));
        #endregion

        RegisterChild(_childViews);
        RegisterChild(_floatingModels);
        RegisterChild(_postShaders);

        RegisterChild(Scene = scene, autoDispose: false);
        Area = area;
        Camera = camera;
    }

    /// <summary>
    /// Creates a new view for rendering a plain color fullscreen
    /// </summary>
    /// <param name="color">The plain color to render</param>
    public View(Color color)
        : this(new Scene(), new ArcballCamera())
    {
        _backgroundColor = color;
        _disposeScene = true;
    }
    #endregion

    //--------------------//

    #region Handle child views
    /// <summary>
    /// Handles the rendering of the <see cref="ChildViews"/>, intelligently filtering out those that aren't needed
    /// </summary>
    private void HandleChildViews()
    {
        foreach (var view in _childViews)
        {
            if (!view.Visible || view.IsDisposed) continue;
            switch (view)
            {
                case GlowView glowView when Engine.Effects.PostScreenEffects:
                    glowView.Render();
                    break;

                case DepthView depthView when Engine.Effects.PostScreenEffects:
                    depthView.Render();
                    break;

                case WaterView waterView:
                    var effectLevel = waterView.Reflection ? WaterEffectsType.ReflectTerrain : WaterEffectsType.RefractionOnly;
                    if (Engine.Effects.WaterEffects >= effectLevel &&
                        _sortedWaters.Exists(water => water.RequiredViews.Contains(waterView)))
                    {
                        waterView.Fog = Fog;
                        waterView.Render();
                    }
                    break;

                case LazyView lazyView:
                    lazyView.Fog = Fog;
                    if (_sortedOpaqueBodies.Exists(body => body.RequiredViews.Contains(lazyView)) ||
                        _sortedTransparentBodies.Exists(body => body.RequiredViews.Contains(lazyView)))
                        lazyView.Render();
                    break;
            }
        }
    }
    #endregion

    #region Reset
    /// <inheritdoc/>
    void IFrameResettable.FrameReset()
    {
        RenderedInLastFrame = false;
    }
    #endregion

    #region Picking
    /// <summary>
    /// Generates a 3D picking ray.
    /// </summary>
    /// <param name="location">The screen space location to start the ray from (usually mouse coordinates)</param>
    /// <returns>A ray in render space (floating space, relative to <see cref="Cameras.Camera.FloatingOrigin"/>) starting at the <see cref="Camera"/> position moving towards the specified <paramref name="location"/>.</returns>
    /// <seealso cref="PositionableRenderable.Intersects(Ray,out float)"/>
    public Ray PickingRay(Point location)
    {
        Matrix4x4 m = Camera.ViewInverse;

        // The point of origin is the camera position in render space
        var point = new Vector3(m.M41, m.M42, m.M43);

        // Determine the screen space ray direction
        var direction = new Vector3(
            ((2.0f * (location.X - _viewport.X) / _viewport.Width) - 1) / Camera.Projection.M11,
            ((-2.0f * (location.Y - _viewport.Y) / _viewport.Height) + 1) / Camera.Projection.M22,
            1.0f);

        // Transform from screen space into world space
        direction = new(
            direction.X * m.M11 + direction.Y * m.M21 + direction.Z * m.M31,
            direction.X * m.M12 + direction.Y * m.M22 + direction.Z * m.M32,
            direction.X * m.M13 + direction.Y * m.M23 + direction.Z * m.M33);

        return new(point, direction);
    }

    /// <summary>
    /// Pick an <see cref="PositionableRenderable"/> in 3D-space using the mouse
    /// </summary>
    /// <param name="location">The screen space location to start the ray from (usually mouse coordinates)</param>
    /// <returns>The picked <see cref="PositionableRenderable"/> or <c>null</c>.</returns>
    public PositionableRenderable? Pick(Point location)
        => GetClosestBody(PickingRay(location), out _);

    /// <summary>
    /// Pick an <see cref="PositionableRenderable"/> in 3D-space using the mouse
    /// </summary>
    /// <param name="location">The screen space location to start the ray from (usually mouse coordinates)</param>
    /// <param name="position">Returns the absolute world space position of the intersection on the picked body's physical shape, see <see cref="PositionableRenderable.Intersects(Ray,out DoubleVector3)"/>.</param>
    /// <returns>The picked <see cref="PositionableRenderable"/> or <c>null</c>.</returns>
    public PositionableRenderable? Pick(Point location, out DoubleVector3 position)
    {
        var pickingRay = PickingRay(location);

        // Reuse the distance from the search instead of intersecting the winner a second time
        if (GetClosestBody(pickingRay, out float distance) is {} body)
        {
            position = body.GetWorldHitPosition(pickingRay, distance);
            return body;
        }

        position = default;
        return null;
    }

    private PositionableRenderable? GetClosestBody(Ray pickingRay, out float closestDistance)
    {
        PositionableRenderable? closestBody = null;
        closestDistance = float.PositiveInfinity;

        foreach (PositionableRenderable body in _sortedBodies)
        {
            // Find bodies that intersect the ray
            if (body.Pickable && body.Intersects(pickingRay, out float distance))
            {
                // Check if new hit is closer that the previous best
                if (distance < closestDistance)
                {
                    closestBody = body;
                    closestDistance = distance;
                }
            }
        }

        return closestBody;
    }
    #endregion

    //--------------------//

    #region Camera effects
    private Camera? _transitionTargetCamera;

    /// <summary>
    /// Switches from the current camera to a new camera using a transition effect
    /// </summary>
    /// <param name="target">The new camera</param>
    /// <param name="options">Options controlling the transition</param>
    /// <example>
    /// <code>
    /// var targetCamera = new FreeFlyCamera { Position = new(100, 50, 0) };
    /// view.TransitionCameraTo(targetCamera, options: new(Duration: TimeSpan.FromSeconds(2)));
    /// </code>
    /// </example>
    public void TransitionCameraTo(Camera target, TransitionCameraOptions? options = null)
    {
        #region Sanity checks
        if (target == null) throw new ArgumentNullException(nameof(target));
        #endregion

        // Create the transitional camera and make it active
        Camera = new TransitionCamera(
            start: Camera,
            end: target,
            options ?? new(Duration: TimeSpan.FromSeconds(1)),
            Engine)
        {
            Name = "Transition to: " + target.Name,
        };
        _transitionTargetCamera = target;
    }
    #endregion

    #region Glow
    private bool _glowSetup;

    /// <summary>
    /// Creates a glow-map of this view and adds it to <see cref="ChildViews"/>
    /// </summary>
    /// <param name="blurStrength">How strongly to blur the glow map - values between 0 and 10</param>
    /// <param name="glowStrength">A factor by which the blurred glow color is multiplied - values between 0 and 100</param>
    /// <remarks>Calling this method multiple times will have no effect</remarks>
    public void SetupGlow(float blurStrength = 3, float glowStrength = 1.5f)
    {
        // Only setup glow once
        if (_glowSetup) return;
        _glowSetup = true;

        // Create the new view, make sure the camera stays in sync, copy default properties
        var newView = new GlowView(this) {Name = $"{Name} Glow" };

        // Apply PostScreen shader to current scene (hooked with output from new scene)
        PostShaders.Add(new PostGlowShader(newView) {BlurStrength = blurStrength, GlowStrength = glowStrength});

        _childViews.Add(newView);
    }
    #endregion

    #region Depth
    private bool _depthSetup;

    /// <summary>
    /// The depth-map child view created by <see cref="SetupDepth"/>, or <c>null</c> if <see cref="SetupDepth"/> has not been called
    /// </summary>
    /// <remarks>Use <see cref="TextureView.GetRenderTarget"/> on this to access the rendered depth texture</remarks>
    [Browsable(false)]
    public DepthView? DepthView { get; private set; }

    /// <summary>
    /// Creates a depth-map of this view and adds it to <see cref="ChildViews"/>
    /// </summary>
    /// <remarks>Calling this method multiple times will have no effect</remarks>
    public void SetupDepth()
    {
        // Only setup depth once
        if (_depthSetup) return;
        _depthSetup = true;

        DepthView = new DepthView(this) {Name = $"{Name} Depth"};

        _childViews.Add(DepthView);
    }
    #endregion

    //--------------------//

    #region Engine
    /// <inheritdoc/>
    protected override void OnEngineSet()
    {
        base.OnEngineSet();

        // Calculate the effective viewport and continuously update it, since it depends on the size of the back buffer
        UpdateViewport();
        Engine.DeviceReset += UpdateViewport;
    }
    #endregion

    #region Dispose
    /// <inheritdoc/>
    protected override void OnDispose()
    {
        try
        {
            // Unhook device events
            Engine.DeviceReset -= UpdateViewport;

            if (_disposeScene) Scene.Dispose();

            RenderTarget?.Dispose();
            _secondaryRenderTarget?.Dispose();

            // Dispose all water view sources associated to this view, before the child views they created are disposed
            var viewSources = Engine.WaterViewSources.Where(x => x.BaseView == this || x.RefractedView == this || x.ReflectedView == this);
            foreach (var viewSource in viewSources.ToList()) viewSource.Dispose();
        }
        finally
        {
            base.OnDispose();
        }
    }
    #endregion
}
