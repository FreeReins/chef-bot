using ChefBot.Accounts.Engines;
using ChefBot.Accounts.Managers;
using ChefBot.Contracts;
using ChefBot.Contracts.Messages;

namespace ChefBot.Core.Tests.Accounts;

public class AccountTests
{
    private static readonly NewAccount Jamie = new("Jamie", "Jamie H", "correct horse battery");
    private static readonly NewAccount Sam = new("sam", "Sam", "another long password");

    private static SignInRequest SignIn(string username, string password) => new(username, password);

    private static AcceptInviteRequest Join(string token, NewAccount account) =>
        new(token, account.Username, account.DisplayName, account.Password);

    private static SecurityRequest Rules(int maxFailed, int lockoutMinutes) => new(maxFailed, lockoutMinutes, RequireHttps: false);

    private static (AccountManager Accounts, TestCore Core) Create()
    {
        var core = new TestCore();
        return (core.AccountManager(), core);
    }

    private static async Task<bool> Throws<TException>(Func<Task> action)
        where TException : Exception =>
        await TestData.Caught<TException>(action) is not null;

    [Test]
    public async Task The_first_account_is_an_admin_and_ends_setup()
    {
        var (accounts, core) = Create();

        await Assert.That((await accounts.DescribeSessionAsync(null, default)).SetupRequired).IsTrue();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);

        await Assert.That(admin.User.IsAdmin).IsTrue();
        await Assert.That(admin.Session.IsAdmin).IsTrue();
        await Assert.That(admin.User.Username).IsEqualTo("jamie");
        await Assert.That(core.Accounts.User("jamie").PasswordHash.Contains(Jamie.Password)).IsFalse();
        await Assert.That((await accounts.DescribeSessionAsync(admin.User.Id, default)).SetupRequired).IsFalse();
    }

    [Test]
    public async Task Setup_can_only_be_done_once()
    {
        var (accounts, _) = Create();
        await accounts.CreateFirstAdminAsync(Jamie, default);

        await Assert.That(await Throws<ConflictException>(() => accounts.CreateFirstAdminAsync(Sam, default))).IsTrue();
    }

    [Test]
    public async Task Signing_in_needs_the_right_password()
    {
        var (accounts, _) = Create();
        await accounts.CreateFirstAdminAsync(Jamie, default);

        var user = await accounts.SignInAsync(SignIn(" JAMIE ", Jamie.Password), null, default);

        await Assert.That(user.User.Username).IsEqualTo("jamie");
        await Assert.That(await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "wrong password"), null, default))).IsTrue();
        await Assert.That(await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("nobody", Jamie.Password), null, default))).IsTrue();
    }

    [Test]
    public async Task Weak_passwords_bad_usernames_and_duplicates_are_refused()
    {
        var (accounts, _) = Create();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);
        var invite = await accounts.CreateInviteAsync(admin.User.Id, default);

        await Assert.That(await Throws<RuleViolationException>(() => accounts.AcceptInviteAsync(Join(invite.Token, Sam with { Password = "short" }), default))).IsTrue();
        await Assert.That(await Throws<RuleViolationException>(() => accounts.AcceptInviteAsync(Join(invite.Token, Sam with { Username = "s m" }), default))).IsTrue();
        await Assert.That(await Throws<ConflictException>(() => accounts.AcceptInviteAsync(Join(invite.Token, Sam with { Username = "JAMIE" }), default))).IsTrue();
    }

    [Test]
    public async Task An_invite_creates_one_ordinary_account_and_is_used_up()
    {
        var (accounts, _) = Create();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);
        var invite = await accounts.CreateInviteAsync(admin.User.Id, default);

        var sam = await accounts.AcceptInviteAsync(Join(invite.Token, Sam), default);

        await Assert.That(sam.User.IsAdmin).IsFalse();
        await Assert.That(sam.Session.IsAdmin).IsFalse();
        await Assert.That((await accounts.ListUsersAsync(default)).Count).IsEqualTo(2);
        await Assert.That((await accounts.ListLinksAsync(default)).Count).IsEqualTo(0);
        await Assert.That(await Throws<NotFoundException>(() => accounts.AcceptInviteAsync(Join(invite.Token, Sam with { Username = "sam2" }), default))).IsTrue();
    }

    [Test]
    public async Task Links_expire_and_can_be_revoked()
    {
        var (accounts, core) = Create();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);
        var expiring = await accounts.CreateInviteAsync(admin.User.Id, default);
        var revoked = await accounts.CreateInviteAsync(admin.User.Id, default);

        await accounts.RevokeLinkAsync(revoked.Id, default);
        await Assert.That(await Throws<NotFoundException>(() => accounts.DescribeLinkAsync(revoked.Token, default))).IsTrue();

        core.Clock.Now += core.Make<SecurityEngine>().InviteLifetime;
        await Assert.That(await Throws<NotFoundException>(() => accounts.DescribeLinkAsync(expiring.Token, default))).IsTrue();
        await Assert.That(await Throws<NotFoundException>(() => accounts.DescribeLinkAsync("not-a-real-token", default))).IsTrue();

        // Listing the links cleans up the expired one.
        await Assert.That((await accounts.ListLinksAsync(default)).Count).IsEqualTo(0);
        await Assert.That(core.Accounts.Links.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Regenerating_a_link_replaces_it_and_stops_the_old_one()
    {
        var (accounts, _) = Create();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);
        var first = await accounts.CreateInviteAsync(admin.User.Id, default);

        var second = await accounts.RegenerateLinkAsync(first.Id, admin.User.Id, default);

        await Assert.That(second.Token == first.Token).IsFalse();
        await Assert.That(second.Purpose).IsEqualTo(LinkPurpose.Invite);
        await Assert.That((await accounts.ListLinksAsync(default)).Count).IsEqualTo(1);
        await Assert.That(await Throws<NotFoundException>(() => accounts.AcceptInviteAsync(Join(first.Token, Sam), default))).IsTrue();
        await Assert.That((await accounts.AcceptInviteAsync(Join(second.Token, Sam), default)).User.Username).IsEqualTo("sam");
    }

    [Test]
    public async Task Too_many_wrong_passwords_lock_the_account_for_a_while()
    {
        var (accounts, core) = Create();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);
        await accounts.UpdateSecurityAsync(Rules(maxFailed: 3, lockoutMinutes: 10), default);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await Assert.That(await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "wrong password"), null, default))).IsTrue();
        }

        // Locked: even the right password is refused.
        await Assert.That(core.Accounts.User("jamie").LockedUntil > core.Clock.Now).IsTrue();
        await Assert.That(await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", Jamie.Password), null, default))).IsTrue();

        core.Clock.Now += TimeSpan.FromMinutes(11);
        await Assert.That((await accounts.SignInAsync(SignIn("jamie", Jamie.Password), null, default)).User.Id == admin.User.Id).IsTrue();
        await Assert.That(core.Accounts.User("jamie").FailedSignIns).IsEqualTo(0);
    }

    [Test]
    public async Task A_refused_sign_in_doesnt_say_whether_the_account_exists_or_is_locked()
    {
        var (accounts, core) = Create();
        await accounts.CreateFirstAdminAsync(Jamie, default);
        await accounts.UpdateSecurityAsync(Rules(maxFailed: 2, lockoutMinutes: 10), default);

        var unknown = await TestData.Caught<NotSignedInException>(() => accounts.SignInAsync(SignIn("nobody", "wrong password"), null, default));
        var wrong = await TestData.Caught<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "wrong password"), null, default));
        var locking = await TestData.Caught<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "wrong password"), null, default));
        var locked = await TestData.Caught<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", Jamie.Password), null, default));

        await Assert.That(core.Accounts.User("jamie").LockedUntil > core.Clock.Now).IsTrue();
        await Assert.That(unknown!.Message).Contains("10 minutes");
        await Assert.That(string.Join("|", new[] { wrong, locking, locked }.Select(error => error!.Message).Distinct())).IsEqualTo(unknown.Message);
    }

    [Test]
    public async Task A_device_that_signed_in_before_isnt_locked_out_by_someone_guessing()
    {
        var (accounts, core) = Create();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);
        await accounts.UpdateSecurityAsync(Rules(maxFailed: 2, lockoutMinutes: 10), default);

        // A stranger locks the account from their own device.
        await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "guess one"), null, default));
        await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "guess two"), null, default));
        await Assert.That(core.Accounts.User("jamie").LockedUntil > core.Clock.Now).IsTrue();

        // The owner's own device still gets in, and its typo doesn't count towards a lock.
        await Assert.That(await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "typo"), admin.User.Id, default))).IsTrue();
        await Assert.That((await accounts.SignInAsync(SignIn("jamie", Jamie.Password), admin.User.Id, default)).User.Id).IsEqualTo(admin.User.Id);

        // A cookie from someone else's account doesn't help, and new devices stay locked out.
        await Assert.That(await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", Jamie.Password), Guid.CreateVersion7(), default))).IsTrue();
        await Assert.That(await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", Jamie.Password), null, default))).IsTrue();
    }

    [Test]
    public async Task Signing_out_everywhere_ends_every_session_and_keeps_tokens()
    {
        var (accounts, _) = Create();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);
        var token = await accounts.CreateApiTokenAsync(admin.User.Id, new CreateApiTokenRequest("Claude"), default);

        var fresh = await accounts.SignOutEverywhereAsync(admin.User.Id, default);

        await Assert.That(fresh.Session.SessionVersion).IsGreaterThan(admin.Session.SessionVersion);
        await Assert.That((await accounts.FindSessionAsync(admin.User.Id, default))!.SessionVersion).IsEqualTo(fresh.Session.SessionVersion);
        await Assert.That(await accounts.FindApiTokenSessionAsync(token.Token, default)).IsNotNull();
    }

    [Test]
    public async Task A_successful_sign_in_clears_earlier_mistakes_and_an_admin_can_unlock()
    {
        var (accounts, core) = Create();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);
        await accounts.UpdateSecurityAsync(Rules(maxFailed: 2, lockoutMinutes: 10), default);

        await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "wrong password"), null, default));
        await accounts.SignInAsync(SignIn("jamie", Jamie.Password), null, default);
        await Assert.That(core.Accounts.User("jamie").FailedSignIns).IsEqualTo(0);

        await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "wrong password"), null, default));
        await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "wrong password"), null, default));
        await Assert.That(core.Accounts.User("jamie").LockedUntil > core.Clock.Now).IsTrue();

        await accounts.UnlockUserAsync(admin.User.Id, default);
        await Assert.That((await accounts.SignInAsync(SignIn("jamie", Jamie.Password), null, default)).User.Id == admin.User.Id).IsTrue();
    }

    [Test]
    public async Task Sign_ins_sent_at_once_cant_check_more_passwords_than_the_limit()
    {
        var (accounts, core) = Create();
        await accounts.CreateFirstAdminAsync(Jamie, default);
        await accounts.UpdateSecurityAsync(Rules(maxFailed: 3, lockoutMinutes: 10), default);

        // Three other attempts have been counted and are still having their passwords checked.
        core.Accounts.User("jamie").FailedSignIns = 3;

        // A fourth isn't checked, so even the right password is refused.
        await Assert.That(await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", Jamie.Password), null, default))).IsTrue();
        await Assert.That(core.Accounts.User("jamie").FailedSignIns).IsEqualTo(4);
    }

    [Test]
    public async Task Every_attempt_is_counted_before_its_password_is_checked()
    {
        var (accounts, core) = Create();
        await accounts.CreateFirstAdminAsync(Jamie, default);
        await accounts.UpdateSecurityAsync(Rules(maxFailed: 3, lockoutMinutes: 10), default);

        await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "wrong password"), null, default));
        await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "wrong password"), null, default));
        await Assert.That(core.Accounts.User("jamie").FailedSignIns).IsEqualTo(2);
        await Assert.That(core.Accounts.User("jamie").LockedUntil is null).IsTrue();

        // The attempt that reaches the limit locks the account. Once the lockout ends, counting starts again.
        await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "wrong password"), null, default));
        await Assert.That(core.Accounts.User("jamie").LockedUntil).IsEqualTo(core.Clock.Now.AddMinutes(10));

        core.Clock.Now += TimeSpan.FromMinutes(11);
        await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "wrong password"), null, default));
        await Assert.That(core.Accounts.User("jamie").FailedSignIns).IsEqualTo(1);
        await Assert.That(core.Accounts.User("jamie").LockedUntil is null).IsTrue();
    }

    [Test]
    public async Task Lockout_can_be_switched_off_and_its_limits_are_checked()
    {
        var (accounts, core) = Create();
        await accounts.CreateFirstAdminAsync(Jamie, default);
        await accounts.UpdateSecurityAsync(Rules(maxFailed: 0, lockoutMinutes: 10), default);

        for (var attempt = 0; attempt < 20; attempt++)
        {
            await Throws<NotSignedInException>(() => accounts.SignInAsync(SignIn("jamie", "wrong password"), null, default));
        }

        await Assert.That(core.Accounts.User("jamie").LockedUntil is null).IsTrue();
        await Assert.That(await Throws<RuleViolationException>(() => accounts.UpdateSecurityAsync(Rules(-1, 10), default))).IsTrue();
        await Assert.That(await Throws<RuleViolationException>(() => accounts.UpdateSecurityAsync(Rules(5, 0), default))).IsTrue();
    }

    [Test]
    public async Task Changing_the_sign_in_rules_tells_the_web_server()
    {
        var (accounts, core) = Create();

        await accounts.UpdateSecurityAsync(new SecurityRequest(5, 15, RequireHttps: true), default);

        await Assert.That(core.Messages.Published.OfType<SecuritySettingsChanged>().Single().RequireHttps).IsTrue();
    }

    [Test]
    public async Task Https_is_required_by_default_when_it_is_served()
    {
        var (accounts, core) = Create();

        await Assert.That((await accounts.UseDefaultHttpsRuleAsync(servesHttps: false, default)).RequireHttps).IsFalse();
        await Assert.That(core.Settings.Security.IsSaved).IsFalse();

        await Assert.That((await accounts.UseDefaultHttpsRuleAsync(servesHttps: true, default)).RequireHttps).IsTrue();
        await Assert.That(core.Settings.Security.RequireHttps).IsTrue();
    }

    [Test]
    public async Task The_https_default_leaves_rules_an_admin_saved_alone()
    {
        var (accounts, core) = Create();
        await accounts.UpdateSecurityAsync(Rules(maxFailed: 5, lockoutMinutes: 15), default);

        await Assert.That((await accounts.UseDefaultHttpsRuleAsync(servesHttps: true, default)).RequireHttps).IsFalse();
        await Assert.That(core.Settings.Security.RequireHttps).IsFalse();
    }

    [Test]
    public async Task A_reset_link_sets_a_new_password_once_and_unlocks_the_account()
    {
        var (accounts, core) = Create();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);
        core.Accounts.User("jamie").LockedUntil = core.Clock.Now.AddHours(1);
        var reset = await accounts.CreatePasswordResetAsync(admin.User.Id, admin.User.Id, default);

        var details = await accounts.DescribeLinkAsync(reset.Token, default);
        var after = await accounts.ResetPasswordAsync(new ResetPasswordRequest(reset.Token, "a brand new password"), default);

        await Assert.That(details.Purpose).IsEqualTo(LinkPurpose.PasswordReset);
        await Assert.That(details.Username).IsEqualTo("jamie");
        await Assert.That((await accounts.SignInAsync(SignIn("jamie", "a brand new password"), null, default)).User.Id == admin.User.Id).IsTrue();
        await Assert.That(after.Session.SessionVersion > admin.Session.SessionVersion).IsTrue();
        await Assert.That(await Throws<NotFoundException>(() => accounts.ResetPasswordAsync(new ResetPasswordRequest(reset.Token, "yet another password"), default))).IsTrue();
    }

    [Test]
    public async Task A_new_reset_link_replaces_the_old_one_and_cannot_be_used_to_join()
    {
        var (accounts, _) = Create();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);
        var first = await accounts.CreatePasswordResetAsync(admin.User.Id, admin.User.Id, default);
        var second = await accounts.CreatePasswordResetAsync(admin.User.Id, admin.User.Id, default);

        await Assert.That(await Throws<NotFoundException>(() => accounts.ResetPasswordAsync(new ResetPasswordRequest(first.Token, "a brand new password"), default))).IsTrue();
        await Assert.That(await Throws<NotFoundException>(() => accounts.AcceptInviteAsync(Join(second.Token, Sam), default))).IsTrue();
        await Assert.That(await Throws<RuleViolationException>(() => accounts.ResetPasswordAsync(new ResetPasswordRequest(second.Token, "short"), default))).IsTrue();
    }

    [Test]
    public async Task The_recovery_setting_issues_a_reset_link_for_an_existing_account_only()
    {
        var (accounts, _) = Create();
        await accounts.CreateFirstAdminAsync(Jamie, default);

        await Assert.That(await accounts.CreateRecoveryLinkAsync(" Jamie ", default) is not null).IsTrue();
        await Assert.That(await accounts.CreateRecoveryLinkAsync("nobody", default) is null).IsTrue();
    }

    [Test]
    public async Task Changing_your_own_password_needs_the_current_one()
    {
        var (accounts, _) = Create();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);

        await Assert.That(await Throws<RuleViolationException>(() =>
            accounts.ChangePasswordAsync(admin.User.Id, new ChangePasswordRequest("not it", "a brand new password"), default))).IsTrue();
        await accounts.ChangePasswordAsync(admin.User.Id, new ChangePasswordRequest(Jamie.Password, "a brand new password"), default);

        await Assert.That((await accounts.SignInAsync(SignIn("jamie", "a brand new password"), null, default)).User.Id == admin.User.Id).IsTrue();
    }

    [Test]
    public async Task Nobody_removes_themselves_and_a_removed_account_has_no_session()
    {
        var (accounts, _) = Create();
        var admin = await accounts.CreateFirstAdminAsync(Jamie, default);
        var invite = await accounts.CreateInviteAsync(admin.User.Id, default);
        var sam = await accounts.AcceptInviteAsync(Join(invite.Token, Sam), default);

        await Assert.That(await Throws<RuleViolationException>(() => accounts.RemoveUserAsync(admin.User.Id, admin.User.Id, default))).IsTrue();

        await accounts.RemoveUserAsync(sam.User.Id, admin.User.Id, default);
        await Assert.That((await accounts.ListUsersAsync(default)).Count).IsEqualTo(1);
        await Assert.That(await accounts.FindSessionAsync(sam.User.Id, default) is null).IsTrue();
        await Assert.That((await accounts.FindSessionAsync(admin.User.Id, default))!.IsAdmin).IsTrue();
    }
}
