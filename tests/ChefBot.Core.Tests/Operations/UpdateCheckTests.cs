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
        core.Releases.Failure = new UpdateException("ChefBot couldn't reach GitHub.");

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

    [Test]
    public async Task The_version_says_whether_ChefBot_can_update_itself_and_how_the_last_update_went()
    {
        var core = new TestCore();
        core.Updater.CanInstall = true;
        core.Updater.Last = new UpdateInstall(UpdateInstallState.Failed, "1.5.0", "The installer stopped with code 1603.", Latest.PublishedAt);

        var version = core.MaintenanceManager().GetVersion();

        await Assert.That(version.CanInstallUpdates).IsTrue();
        await Assert.That(version.LastInstall).IsEqualTo(new UpdateInstallResponse(UpdateInstallState.Failed, "1.5.0", "The installer stopped with code 1603.", Latest.PublishedAt));
    }

    [Test]
    public async Task Pressing_update_sends_the_install_for_the_background()
    {
        var core = new TestCore();
        core.Updater.CanInstall = true;
        core.Releases.Latest = Latest;

        var check = await core.MaintenanceManager().InstallUpdateAsync(default);

        await Assert.That(check.Status).IsEqualTo(UpdateStatus.UpdateAvailable);
        await Assert.That(core.Messages.Published.OfType<InstallUpdate>().Single().Version).IsEqualTo("1.5.0");
        await Assert.That(core.Updater.Requests).IsEqualTo(0);
    }

    [Test]
    public async Task Only_the_Windows_installers_ChefBot_updates_itself()
    {
        var core = new TestCore();
        core.Releases.Latest = Latest;

        await Assert.That(() => core.MaintenanceManager().InstallUpdateAsync(default)).Throws<RuleViolationException>();
        await Assert.That(core.Messages.Published).IsEmpty();
    }

    [Test]
    public async Task Nothing_is_installed_when_ChefBot_is_already_the_latest()
    {
        var core = new TestCore();
        core.Updater.CanInstall = true;
        core.Releases.RunningVersion = "1.5.0";
        core.Releases.Latest = Latest;

        await Assert.That(() => core.MaintenanceManager().InstallUpdateAsync(default)).Throws<RuleViolationException>();
        await Assert.That(core.Messages.Published).IsEmpty();
    }

    [Test]
    public async Task Installing_backs_up_first_then_asks_the_updater()
    {
        var core = new TestCore();
        core.Updater.CanInstall = true;

        var asked = await core.MaintenanceManager().InstallUpdateNowAsync(new InstallUpdate("1.5.0", Latest.PublishedAt), default);

        await Assert.That(asked).IsTrue();
        await Assert.That(core.Backups.List().Count).IsEqualTo(1);
        await Assert.That(core.Updater.Requests).IsEqualTo(1);
    }

    [Test]
    public async Task Handled_again_once_the_new_version_runs_it_does_nothing()
    {
        var core = new TestCore();
        core.Updater.CanInstall = true;
        core.Releases.RunningVersion = "1.5.0";

        var asked = await core.MaintenanceManager().InstallUpdateNowAsync(new InstallUpdate("1.5.0", Latest.PublishedAt), default);

        await Assert.That(asked).IsFalse();
        await Assert.That(core.Backups.List()).IsEmpty();
        await Assert.That(core.Updater.Requests).IsEqualTo(0);
    }

    [Test]
    public async Task Pages_hear_when_the_updater_writes_down_how_it_is_going()
    {
        var core = new TestCore();
        core.Updater.CanInstall = true;

        var watched = await core.MaintenanceManager().WaitForUpdateProgressAsync(default);

        await Assert.That(watched).IsTrue();
        await Assert.That(core.Messages.Published.OfType<UpdateInstallChanged>().Count()).IsEqualTo(1);
    }

    [Test]
    public async Task Without_an_updater_there_is_nothing_to_watch()
    {
        var core = new TestCore();

        await Assert.That(await core.MaintenanceManager().WaitForUpdateProgressAsync(default)).IsFalse();
        await Assert.That(core.Messages.Published).IsEmpty();
    }
}
