![OmegaEngine](https://github.com/omegaengine/omegaengine/raw/master/logo.png)

[![Build](https://github.com/omegaengine/omegaengine/actions/workflows/build.yml/badge.svg)](https://github.com/omegaengine/omegaengine/actions/workflows/build.yml)

OmegaEngine is a 3D graphics engine for .NET that you install as a NuGet package and drive entirely from C#. A few lines of code give you a 3D view, in its own window or embedded in your WinForms application.

**[Documentation](https://docs.omegaengine.de/)**

## Why OmegaEngine?

- **A library, not an IDE.** Reference a package, write code, press F5. Your project stays a normal C# project.
- **Embeds in your application.** [RenderPanel](https://docs.omegaengine.de/hosting.html#renderpanel) is a regular WinForms control, so a 3D view sits next to your other controls in editors, viewers and visualization tools.
- **From millimeters to planets.** Positions are stored with [64-bit precision](https://docs.omegaengine.de/api/OmegaEngine.Graphics.Cameras.html#floating-coordinate-system) and [distance compression](https://docs.omegaengine.de/scenes.html#distance-compression) keeps far-away objects in view, so one scene can hold both a spaceship and the planet it orbits.
- **Take only what you need.** Use the engine on its own, or add the complementary OmegaGUI, AlphaFramework and AlphaEditor to build a complete game with its own editor.
- **Moddable by default.** An [overlay filesystem](https://docs.omegaengine.de/api/OmegaEngine.Foundation.Storage.html) lets mods add or replace any content file without touching the original.
- **Small and undemanding.** About 8 MB including all dependencies, and it runs on every GPU with a Windows 10/11 driver.

See [Features](https://docs.omegaengine.de/features.html) for the full list and screenshots.

## First steps

The quickest start is one of the **[project templates](https://www.nuget.org/packages/OmegaEngine.Templates#readme-body-tab)**:

```shell
dotnet new install OmegaEngine.Templates
dotnet new omegaengine-winforms -o MyApp
```

To add the engine to a project of your own instead, create a WinForms project targeting .NET Framework 4.7.2 or newer with the platform set to `x86`.  
Add a reference to the NuGet package `OmegaEngine`. Then add the following code to render a textured sphere:

```csharp
var engine = new Engine(this, new EngineConfig { TargetSize = ClientSize });
var scene = new Scene
{
    Positionables = { Model.Sphere(engine, XTexture.Get(engine, "flag.png")) }
};
var view = new View(scene, new ArcballCamera()) { BackgroundColor = Color.CornflowerBlue };
engine.Views.Add(view);

Paint += delegate { engine.Render(); };
```

You additionally need to ensure these native dependencies are installed or bundled with your application:

- [Visual C++ 2010 Redistributable x86](https://www.microsoft.com/en-us/download/details.aspx?id=26999)
- [DirectX June 2010 Runtime](https://www.microsoft.com/en-us/download/details.aspx?id=8109)

The engine requires a graphics card with Shader Model 3.0 support. Every GPU with a Windows 10/11 driver meets this.

## NuGet packages

| Package                                                                                    | Description                                                         |
| ------------------------------------------------------------------------------------------ | ------------------------------------------------------------------- |
| [OmegaEngine](https://www.nuget.org/packages/OmegaEngine/)                                 | 3D graphics rendering based on DirectX 9.                           |
| [OmegaEngine.Foundation](https://www.nuget.org/packages/OmegaEngine.Foundation/)           | Rendering-agnostic infrastructure like storage and data structures. |
| [OmegaGUI](https://www.nuget.org/packages/OmegaGUI/)                                       | GUI toolkit with XML file format and Lua scripting.                 |
| [AlphaFramework.World](https://www.nuget.org/packages/AlphaFramework.World/)               | Basis for engine-agnostic models of game worlds.                    |
| [AlphaFramework.Presentation](https://www.nuget.org/packages/AlphaFramework.Presentation/) | Basis for presenters that visualize game worlds using the engine.   |
| [AlphaEditor](https://www.nuget.org/packages/AlphaEditor/)                                 | Toolkit for creating editors for games based on AlphaFramework.     |

## Sample game

**[Frame of Reference](https://github.com/omegaengine/omegaengine/tree/master/src/FrameOfReference)** is the official sample game for OmegaEngine. It is included in OmegaEngine source code but is not a part of the released library binaries.

## Source structure

- [`src/`](src/README.md): source code of the engine, the frameworks built on it, the sample game and the unit tests
- [`shaders/`](shaders/): source code for HLSL shaders
- [`content/`](content/README.md): assets loaded at runtime, partly bundled in the `OmegaEngine` NuGet package, the rest for the sample game
- [`templates/`](templates/README.md): project templates for `dotnet new`
- [`doc/`](doc/): source of the [documentation site](https://docs.omegaengine.de/)
- [`feeds/`](feeds/): templates for the sample game's 0install feeds

## Building

Install the [.NET SDK](https://dotnet.microsoft.com/download) (see [`global.json`](global.json) for the version) and run [`src/build.ps1`](src/build.ps1). This produces a Release build of the engine and the sample game. The NuGet packages are placed in `artifacts/Release/`, the sample game and its editor in `artifacts/Release/net472/`. On Linux, [`src/build.sh`](src/build.sh) produces the same Windows binaries.

Run [`src/test.ps1`](src/test.ps1) to execute unit tests against that Release build. Make sure to run `src/build.ps1` first, otherwise you may run stale tests. The tests and the sample game need the native dependencies listed under [First steps](#first-steps).

For a Debug build in `artifacts/Debug/`, run `dotnet build src/OmegaEngine.slnx` or build the solution in your IDE.

[`build.ps1`](build.ps1) in the root runs the Release build and the tests, and then also packages the project templates (to `artifacts/Release/`, requires `nuget` in your `PATH`), builds the documentation (to `artifacts/Documentation/`) and builds the 0install feeds (in `feeds/`).
