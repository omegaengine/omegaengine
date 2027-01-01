# OmegaEngine source code

The solution is made up of these projects:

| Project                       | NuGet package                 | Description                                                                                                                                               |
| ----------------------------- | ----------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `OmegaEngine.Foundation`      | `OmegaEngine.Foundation`      | Rendering-agnostic infrastructure like storage and data structures                                                                                        |
| `OmegaEngine`                 | `OmegaEngine`                 | The 3D engine itself: rendering, audio and input; based on DirectX 9                                                                                      |
| `OmegaGUI`                    | `OmegaGUI`                    | GUI toolkit with XML file format and Lua scripting                                                                                                        |
| `AlphaFramework\World`        | `AlphaFramework.World`        | Basis for engine-agnostic models of game worlds; no dependency on the engine                                                                              |
| `AlphaFramework\Presentation` | `AlphaFramework.Presentation` | Basis for presenters that visualize game worlds using the engine                                                                                          |
| `AlphaFramework\Editor`       | `AlphaEditor`                 | Toolkit for creating editors for games based on AlphaFramework                                                                                            |
| `FrameOfReference`            |                               | [Frame of Reference](FrameOfReference/README.md), the sample game, split into the same `World`, `Presentation` and `Editor` layers plus the `Game` itself |
| `UnitTests`                   |                               | xUnit tests for `OmegaEngine`, `OmegaEngine.Foundation` and `OmegaGUI`; `AlphaFramework\` and `FrameOfReference\` have their own `UnitTests`              |

All projects target .NET Framework 4.7.2. `OmegaEngine.Foundation`, both `World` projects and `FrameOfReference\UnitTests\` also target .NET 10.
