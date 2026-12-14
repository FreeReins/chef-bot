using System.ComponentModel;
using System.Diagnostics;
using System.Security;
using System.Text.Json;
using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IUpdaterAccess"/>
/// <remarks>
/// ChefBot asks by writing event <see cref="RequestEventId"/> from the ChefBot source to the Application log, which
/// starts the task; the event carries nothing for the updater to trust. The updater writes how it went to
/// last-update.json in its own folder, which the service may only read.
/// </remarks>
/// <param name="folder">The updater's folder (C:\ProgramData\ChefBot Updater); null when there is no updater.</param>
internal sealed class WindowsUpdaterAccess(string? folder) : IUpdaterAccess
{
    /// <summary>The event the updater's task waits for. Keep in step with update.ps1.</summary>
    public const int RequestEventId = 9100;

    /// <summary>The event source the Windows installer registers for ChefBot (Package.wxs).</summary>
    private const string Source = "ChefBot";

    /// <summary>Where the updater writes down how its last update went.</summary>
    private const string StatusFile = "last-update.json";

    public bool CanInstall => folder is not null && OperatingSystem.IsWindows();

    public UpdateInstall? LastInstall()
    {
        var file = folder is null ? null : Path.Combine(folder, StatusFile);
        if (file is null || !File.Exists(file))
        {
            return null;
        }

        try
        {
            // Written by Windows PowerShell, with a byte order mark that ReadAllText drops.
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            var root = json.RootElement;
            return new UpdateInstall(
                Enum.Parse<UpdateInstallState>(root.GetProperty("state").GetString()!, ignoreCase: true),
                root.TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.String ? version.GetString() : null,
                root.GetProperty("message").GetString() ?? string.Empty,
                root.GetProperty("at").GetDateTimeOffset());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException
                                              or KeyNotFoundException or InvalidOperationException or ArgumentException or FormatException)
        {
            return null; // half written, or not the updater's: as if it had never run
        }
    }

    public async Task WaitForChangeAsync(CancellationToken cancellationToken)
    {
        if (!CanInstall)
        {
            throw new UpdateException("This ChefBot has no updater to watch.");
        }

        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        FileSystemWatcher watcher;
        try
        {
            watcher = new FileSystemWatcher(folder!, StatusFile) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
        }
        catch (ArgumentException exception)
        {
            throw new UpdateException($"The updater's folder, {folder}, isn't there. Reinstall ChefBot to put it back.", exception);
        }

        using (watcher)
        {
            watcher.Changed += (_, _) => changed.TrySetResult();
            watcher.Created += (_, _) => changed.TrySetResult();
            watcher.Renamed += (_, _) => changed.TrySetResult();
            watcher.Error += (_, _) => changed.TrySetResult(); // missed changes: say something changed, and look again
            watcher.EnableRaisingEvents = true;
            await changed.Task.WaitAsync(cancellationToken);
        }
    }

    public void RequestInstall()
    {
        if (!CanInstall || !OperatingSystem.IsWindows())
        {
            throw new UpdateException("This ChefBot wasn't installed with the Windows installer, so it can't update itself. See Upgrading in the help.");
        }

        try
        {
            EventLog.WriteEntry(Source, "An admin asked for ChefBot's latest release to be installed.", EventLogEntryType.Information, RequestEventId);
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or SecurityException or ArgumentException)
        {
            throw new UpdateException(
                "Windows wouldn't pass the update request on to ChefBot's updater. Install the new version by hand: see Upgrading in the help.", exception);
        }
    }
}
