using ChefBot.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Operations.Engines;

/// <summary>
/// Compares ChefBot's running version with its latest release. Versions are semantic (1.4.0, 1.4.0-rc.1): a release
/// is newer than the same version's pre-releases. Reads and saves nothing.
/// </summary>
internal sealed class ReleaseEngine
{
    /// <summary>How <paramref name="running"/> compares with <paramref name="latest"/>.</summary>
    /// <param name="running">The running version. A dev build, or one that isn't a version, can't be compared.</param>
    /// <param name="latest">The latest release's version.</param>
    public UpdateStatus Compare(string running, string latest)
    {
        if (!TryRead(running, out var current, out var currentLabel) || IsDevelopment(currentLabel))
        {
            return UpdateStatus.DevelopmentBuild;
        }

        if (!TryRead(latest, out var released, out var releasedLabel))
        {
            return UpdateStatus.Unknown;
        }

        var order = current.CompareTo(released);
        if (order == 0)
        {
            // 1.4.0-rc.1 is older than 1.4.0.
            order = (currentLabel, releasedLabel) switch
            {
                (null, null) => 0,
                (null, _) => 1,
                (_, null) => -1,
                _ => CompareLabels(currentLabel, releasedLabel),
            };
        }

        return order < 0 ? UpdateStatus.UpdateAvailable : UpdateStatus.UpToDate;
    }

    /// <summary>
    /// Semantic versioning's order for pre-release labels: part by part between the dots, numbers as numbers (rc.9
    /// before rc.10), numbers before words, and a label that runs out first is older.
    /// </summary>
    private static int CompareLabels(string left, string right)
    {
        var leftParts = left.Split('.');
        var rightParts = right.Split('.');
        for (var index = 0; index < Math.Min(leftParts.Length, rightParts.Length); index++)
        {
            var leftIsNumber = long.TryParse(leftParts[index], out var leftNumber);
            var rightIsNumber = long.TryParse(rightParts[index], out var rightNumber);
            var order = (leftIsNumber, rightIsNumber) switch
            {
                (true, true) => leftNumber.CompareTo(rightNumber),
                (true, false) => -1,
                (false, true) => 1,
                _ => string.CompareOrdinal(leftParts[index], rightParts[index]),
            };
            if (order != 0)
            {
                return order;
            }
        }

        return leftParts.Length.CompareTo(rightParts.Length);
    }

    /// <summary>Whether ChefBot may install an update now: only through the Windows updater, and only a newer release.</summary>
    /// <param name="canInstall">Whether the Windows updater is there.</param>
    /// <param name="status">How the running version compares with the latest release.</param>
    /// <exception cref="ChefBot.Contracts.RuleViolationException">It can't or needn't update.</exception>
    public void CheckInstallable(bool canInstall, UpdateStatus status)
    {
        Rule.Require(
            canInstall,
            "This ChefBot wasn't installed with the Windows installer, so it can't update itself. See Upgrading in the help for how to update it.");
        Rule.Require(status == UpdateStatus.UpdateAvailable, status switch
        {
            UpdateStatus.UpToDate => "ChefBot is already the latest release.",
            UpdateStatus.DevelopmentBuild => "This is a development build, so it isn't updated to a release.",
            _ => "ChefBot couldn't tell whether the latest release is newer, so it wasn't installed. Check for updates again.",
        });
    }

    private static bool IsDevelopment(string? label) => label is not null && label.StartsWith("dev", StringComparison.OrdinalIgnoreCase);

    /// <summary>Splits 1.4.0-rc.1 into its numbers and its pre-release label; a leading v and any +build are ignored.</summary>
    private static bool TryRead(string text, out Version version, out string? label)
    {
        var plain = text.Trim().TrimStart('v', 'V').Split('+')[0];
        var dash = plain.IndexOf('-');
        label = dash < 0 ? null : plain[(dash + 1)..];
        var numbers = dash < 0 ? plain : plain[..dash];
        if (Version.TryParse(numbers, out var parsed) && parsed.Build >= 0)
        {
            version = new Version(parsed.Major, parsed.Minor, parsed.Build);
            return true;
        }

        version = new Version();
        return false;
    }
}
