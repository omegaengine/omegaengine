#if NETFRAMEWORK
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlphaFramework.World.Terrains;
using AwesomeAssertions;
using FrameOfReference.World;
using FrameOfReference.World.Templates;
using NanoByte.Common.Storage;
using Xunit;

namespace FrameOfReference;

public class SavegamesTest
{
    /// <summary>
    /// Keeps the tests away from the user's own savegames.
    /// </summary>
    private sealed class SaveDir : IDisposable
    {
        private readonly TemporaryDirectory _directory = new("frame-of-reference-tests");
        private readonly IDisposable _redirect;

        public SaveDir()
        {
            _redirect = Locations.Redirect(_directory);
            Path.Should().StartWith(_directory);
        }

        public string Path => Locations.GetSaveDataPath(Constants.AppName, isFile: false);

        public string PathOf(string name) => System.IO.Path.Combine(Path, name + Constants.SavegameFileExt);

        public IEnumerable<string> Files => Directory.GetFiles(Path).Select(System.IO.Path.GetFileName);

        public void Dispose()
        {
            _redirect.Dispose();
            _directory.Dispose();
        }
    }

    private readonly Savegames _savegames = new(game: null!, new Session(new Universe(new Terrain<TerrainTemplate>(new TerrainSize(60, 60, stretchH: 10, stretchV: 2)))));

    [Theory]
    [InlineData("My game", "My game")]
    [InlineData("What?", "What")]
    public void SavedGameCanBeFoundAgain(string name, string listedAs)
    {
        using var dir = new SaveDir();

        _savegames.TrySave(name).Should().BeTrue();

        _savegames.GetNames().Should().Equal(listedAs);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("???")]
    public void DoesNotSaveWithoutUsableName(string? name)
    {
        using var dir = new SaveDir();

        _savegames.TrySave(name).Should().BeFalse();

        dir.Files.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Resume")]
    [InlineData("resume")]
    [InlineData("Resume?")]
    public void DoesNotSaveInResumeSlot(string name)
    {
        using var dir = new SaveDir();

        _savegames.TrySave(name).Should().BeFalse();

        dir.Files.Should().BeEmpty();
    }

    [Fact]
    public void DetectsExistingSavegame()
    {
        using var dir = new SaveDir();
        _savegames.Exists("What?").Should().BeFalse();

        _savegames.TrySave("What?").Should().BeTrue();

        _savegames.Exists("What?").Should().BeTrue();
        _savegames.Exists("What").Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("???")]
    [InlineData("Resume")]
    public void DoesNotReportUnusableNamesAsExisting(string? name)
    {
        using var dir = new SaveDir();
        File.WriteAllText(dir.PathOf("Resume"), "");

        _savegames.Exists(name).Should().BeFalse();
    }

    [Fact]
    public void ReportsUnwritableFile()
    {
        using var dir = new SaveDir();
        Directory.CreateDirectory(dir.PathOf("Blocked"));

        _savegames.TrySave("Blocked").Should().BeFalse();
    }
}
#endif
