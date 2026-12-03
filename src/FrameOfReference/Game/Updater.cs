using System;
using System.Threading.Tasks;
using NanoByte.Common.Info;
using ZeroInstall.Client;
using ZeroInstall.Model;

namespace FrameOfReference;

/// <summary>
/// Checks for and applies updates to the game via Zero Install.
/// </summary>
public sealed class Updater
{
    private readonly IZeroInstallClient _client = ZeroInstallClient.Detect;
    private readonly Requirements _requirements;
    private readonly Task<ImplementationVersion?> _check;
    private readonly Game _game;

    private Updater(FeedUri feedUri, Game game)
    {
        _requirements = new(feedUri, Command.NameRun);
        _check = CheckAsync();
        _game = game;
    }

    /// <summary>
    /// Starts a background check for updates.
    /// </summary>
    /// <returns>The updater; <c>null</c> if the game was not launched via Zero Install.</returns>
    public static Updater? Start(Game game)
        => ZeroInstallEnvironment.FeedUri is {} feedUri
            ? new(feedUri, game)
            : null;

    private async Task<ImplementationVersion?> CheckAsync()
    {
        try
        {
            var current = ImplementationVersion.FromSemVer(AppInfo.Current.Version ?? throw new InvalidOperationException("Unable to determine current version."));
            var selections = await _client.SelectAsync(_requirements, refresh: true).ConfigureAwait(false);
            var latest = selections.MainImplementation.Version;
            Log.Info($"Update check: current version {current}, latest version {latest}");
            return latest > current ? latest : null;
        }
        #region Error handling
        catch (Exception ex)
        {
            Log.Warn("Failed to check for updates", ex);
            return null;
        }
        #endregion
    }

    /// <summary>
    /// The newer version of the game that is available; <c>null</c> if there is none or the check has not completed yet.
    /// </summary>
    public string? NewVersion
        => _check.Status == TaskStatus.RanToCompletion
            ? _check.Result?.ToString()
            : null;

    /// <summary>
    /// Launches the newest version of the game via Zero Install, showing a progress dialog while it is downloaded.
    /// Exits the currently running game.
    /// </summary>
    public void Apply()
    {
        try
        {
            _client.Run(_requirements, refresh: true);
            _game.Exit();
        }
        #region Error handling
        catch (Exception ex)
        {
            Log.Error("Failed to start update", ex);
        }
        #endregion
    }
}
