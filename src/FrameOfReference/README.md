# Frame of Reference

"Frame of Reference" is the official sample game for the OmegaEngine.

## Running

Either download the installer from <https://omegaengine.de/games/frame-of-reference.exe> and run it or use [0install](https://0install.net):

```
0install integrate https://omegaengine.de/feeds/frame-of-reference.xml
```

This gives you the complete game. You can also [build it from source](../../README.md#building) and launch `artifacts/Release/net472/FrameOfReference.exe`, but the basic content in this repository lacks most of the game's 3D models, textures and maps.

## Development

The `FrameOfReference\Game` project places the files `_portable` and `config\Settings.xml` in the build directories which together cause the game content files to be loaded from `\content\`.  
When releasing the binaries as standalone applications these files are not present and game content files are instead expected be located in a subdirectory of the installation path named `content`.

To open the Debug Console when running the sample project press `Ctrl + Alt + Shift + D`.

Command-line arguments for the sample project:

| Usage                    | Description                                             |
| ------------------------ | ------------------------------------------------------- |
| `/map MapName`           | Loads *MapName* in normal game mode                     |
| `/modify MapName`        | Loads *MapName* in modification mode                    |
| `/benchmark`             | Executes the automatic benchmark                        |
| `/menu MapName`          | Loads *MapName* as the background map for the main menu |
| `/savegame SavegameName` | Loads *SavegameName* as the current session             |
