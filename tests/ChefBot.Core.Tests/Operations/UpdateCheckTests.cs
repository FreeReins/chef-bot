using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Operations.Engines;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests.Operations;

/// <summary>Settings → About: the running version, and whether a newer one has been released.</summary>
public class UpdateCheckTests
{
    private static readonly Release Latest = new("1.5.0", new Uri("https://github.com/FreeReins/chef-bot/releases/tag/v1.5.0"), new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));

    [Test]
    [Arguments("1.4.0", "1.5.0", UpdateStatus.UpdateAvailable)]
    [Arguments("1.4.9", "1.10.0", UpdateStatus.UpdateAvailable)]
    [Arguments("1.5.0", "1.5.0", UpdateStatus.UpToDate)]
    [Arguments("1.6.0", "1.5.0", UpdateStatus.UpToDate)]
    [Arguments("1.5.0-rc.1", "1.5.0", UpdateStatus.UpdateAvailable)]
    [Arguments("1.5.0", "v1.5.0", UpdateStatus.UpToDate)]
    [Arguments("1.5.0+abc123", "1.5.0", UpdateStatus.UpToDate)]
    [Arguments("0.0.0-dev", "1.5.0", UpdateStatus.DevelopmentBuild)]
    [Arguments("not a version", "1.5.0", UpdateStatus.DevelopmentBuild)]
    [Arguments("1.5.0", "latest", UpdateStatus.Unknown)]
    [Arguments("1.5.0-rc.9", "1.5.0-rc.10", UpdateStatus.UpdateAvailable)]
    [Arguments("1.5.0-rc.10", "1.5.0-rc.9", UpdateStatus.UpToDate)]
    [Arguments("1.5.0-beta.11", "1.5.0-rc.1", UpdateStatus.UpdateAvailable)]
    [Arguments("1.5.0-rc", "1.5.0-rc.1", UpdateStatus.UpdateAvailable)]
    public async Task Versions_compare_as_semantic_versions(string running, string latest, UpdateStatus expected)
    {
        await Assert.That(new ReleaseEngine().Compare(running, latest)).IsEqualTo(expected);
    }

    [Test]
    public async Task The_running_version_is_given_without_asking_GitHub()
    {
        var core = new TestCore();
        core.Releases.RunningVersion = "1.4.0";

        var version = core.MaintenanceManager().GetVersion();

        await Assert.That(version.Running).IsEqualTo("1.4.0");
        await Assert.That(core.Releases.Checks).IsEqualTo(0);
    }

    [Test]
    public async Task A_newer_release_is_offered_with_its_page()
    {
        var core = new TestCore();
        core.Releases.RunningVersion = "1.4.0";
        core.Releases.Latest = Latest;

        var check = await core.MaintenanceManager().CheckForUpdateAsync(default);

        await Assert.That(check).IsEqualTo(new UpdateCheckResponse("1.4.0", UpdateStatus.UpdateAvailable, "1.5.0", Latest.Page, Latest.PublishedAt));
        await Assert.That(core.Messages.Commits).IsEqualTo(0);
    }

    [Test]
    public async Task GitHub_failing_is_returned_as_a_problem()
    {
        var core = new TestCore();
        core.Releases.Failure = new ReleaseCheckException("ChefBot couldn't reach GitHub.");

        var check = await core.MaintenanceManager().CheckForUpdateAsync(default);

        await Assert.That(check.Status).IsEqualTo(UpdateStatus.Unknown);
        await Assert.That(check.Problem).IsEqualTo("ChefBot couldn't reach GitHub.");
        await Assert.That(check.Latest).IsNull();
    }

    [Test]
    public async Task A_release_that_isnt_a_version_says_why_it_cant_be_compared()
    {
        var core = new TestCore();
        core.Releases.Latest = Latest with { Version = "release-2026-12" };

        var check = await core.MaintenanceManager().CheckForUpdateAsync(default);

        await Assert.That(check.Status).IsEqualTo(UpdateStatus.Unknown);
        await Assert.That(check.Latest).IsEqualTo("release-2026-12");
        await Assert.That(check.Problem).IsNotNull();
    }

    [Test]
    public async Task No_release_yet_is_said_plainly()
    {
        var core = new TestCore();

        var check = await core.MaintenanceManager().CheckForUpdateAsync(default);

        await Assert.That(check.Status).IsEqualTo(UpdateStatus.Unknown);
        await Assert.That(check.Problem).IsEqualTo("No version of ChefBot has been released yet.");
    }
}
