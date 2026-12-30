using ChefBot.Accounts.Engines;
using ChefBot.Accounts.Mapping;
using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Accounts.Managers;

/// <inheritdoc cref="IAccountManager"/>
internal sealed class AccountManager(
    IAccountAccess accounts,
    IInboxAccess inbox,
    ISecuritySettingsAccess securitySettings,
    IFeatureSettingsAccess featureSettings,
    IFavouriteAccess favourites,
    IMessageAccess messages,
    AccountValidationEngine accountValidation,
    SecurityEngine security,
    IPasswordHasher passwords,
    TimeProvider clock) : IAccountManager
{
    public async Task<SessionResponse> DescribeSessionAsync(Guid? userId, CancellationToken cancellationToken)
    {
        UserAccount? user = null;
        if (userId is Guid id)
        {
            user = await accounts.FindUserAsync(id, cancellationToken);
        }

        return new SessionResponse(!await accounts.AnyUsersAsync(cancellationToken), user?.ToResponse());
    }

    public async Task<SessionInfo?> FindSessionAsync(Guid userId, CancellationToken cancellationToken) =>
        (await accounts.FindUserAsync(userId, cancellationToken))?.ToSession();

    public async Task<AccountSession> CreateFirstAdminAsync(NewAccount account, CancellationToken cancellationToken)
    {
        await accountValidation.SetupIsOpenAsync(cancellationToken);
        var user = await BuildUserAsync(account, isAdmin: true, cancellationToken);
        await accounts.SaveUserAsync(user, cancellationToken);
        await messages.CommitAsync(cancellationToken, new KitchenOpened(user.Id, user.DisplayName, clock.Today(), clock.GetUtcNow()));
        return user.ToAccountSession();
    }

    public async Task<AccountSession> SignInAsync(SignInRequest request, Guid? knownDeviceUserId, CancellationToken cancellationToken)
    {
        // Every refusal says the same and checks a password once, so neither the message nor the time it takes
        // shows whether the username exists or the account is locked.
        var password = request.Password ?? string.Empty;
        var rules = await securitySettings.GetSecurityAsync(cancellationToken);
        var refused = new NotSignedInException(security.RefusedMessage(rules));
        var user = await accounts.FindUserByUsernameAsync(request.Username.NormalizeUsername(), cancellationToken);
        if (user is null)
        {
            passwords.VerifyNothing(password);
            throw refused;
        }

        // A device the account signed in on before isn't locked out: the lockout is for strangers guessing passwords,
        // who could otherwise keep the owner out for as long as they liked. Its wrong passwords aren't counted
        // either; the limit on sign-ins from one address still applies.
        if (knownDeviceUserId == user.Id)
        {
            return passwords.Verify(user.PasswordHash, password) ? user.ToAccountSession() : throw refused;
        }

        var now = clock.GetUtcNow();
        if (security.IsLocked(user, now))
        {
            passwords.VerifyNothing(password);
            throw refused;
        }

        if (!security.CountsSignIns(rules))
        {
            return passwords.Verify(user.PasswordHash, password) ? user.ToAccountSession() : throw refused;
        }

        // The attempt is counted in the database before the password is checked, so many sign-ins sent at once
        // can't check more passwords between them than the rules allow. These counters don't wait for a commit.
        var attempt = await accounts.CountSignInAttemptAsync(user.Id, now, cancellationToken);
        if (attempt.Number is not int number || security.IsPastLimit(number, rules))
        {
            passwords.VerifyNothing(password);
            throw refused;
        }

        if (passwords.Verify(user.PasswordHash, password))
        {
            await accounts.ClearSignInAttemptsAsync(user.Id, cancellationToken);
            return user.ToAccountSession();
        }

        if (security.LockAfterWrongPassword(number, rules, now) is DateTimeOffset lockedUntil)
        {
            await accounts.LockAsync(user.Id, lockedUntil, cancellationToken);
        }

        throw refused;
    }

    public async Task<LinkDetails> DescribeLinkAsync(string token, CancellationToken cancellationToken)
    {
        var link = await UsableLinkAsync(token, purpose: null, cancellationToken);
        UserAccount? user = null;
        if (link.UserId is Guid userId)
        {
            user = await accounts.FindUserAsync(userId, cancellationToken);
        }

        return new LinkDetails(link.Purpose, user?.Username, link.ExpiresAt);
    }

    public async Task<AccountSession> AcceptInviteAsync(AcceptInviteRequest request, CancellationToken cancellationToken)
    {
        var invite = await UsableLinkAsync(request.Token, LinkPurpose.Invite, cancellationToken);
        var user = await BuildUserAsync(new NewAccount(request.Username, request.DisplayName, request.Password), isAdmin: false, cancellationToken);
        await accounts.SaveUserAsync(user, cancellationToken);
        await accounts.RemoveLinkAsync(invite.Id, cancellationToken);
        await messages.CommitAsync(cancellationToken, new MemberJoined(user.Id, user.DisplayName, clock.Today(), clock.GetUtcNow()));
        return user.ToAccountSession();
    }

    public async Task<AccountSession> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var link = await UsableLinkAsync(request.Token, LinkPurpose.PasswordReset, cancellationToken);
        var user = await accountValidation.UserAsync(link.UserId ?? Guid.Empty, cancellationToken);

        security.SetPassword(user, passwords.Hash(accountValidation.Password(request.Password)));
        await accounts.SaveUserAsync(user, cancellationToken);
        await accounts.RemoveLinkAsync(link.Id, cancellationToken);

        // A reset is how a lost or stolen account is taken back, so whatever its tokens were given to stops working too.
        await RemoveApiTokensAsync(user.Id, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return user.ToAccountSession();
    }

    public async Task<AccountSession> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await accountValidation.UserAsync(userId, cancellationToken);
        Rule.Require(passwords.Verify(user.PasswordHash, request.CurrentPassword ?? string.Empty), "The current password isn't right.");

        security.SetPassword(user, passwords.Hash(accountValidation.Password(request.NewPassword)));
        await accounts.SaveUserAsync(user, cancellationToken);
        if (request.RevokeApiTokens)
        {
            await RemoveApiTokensAsync(user.Id, cancellationToken);
        }

        await messages.CommitAsync(cancellationToken);
        return user.ToAccountSession();
    }

    public async Task<AccountSession> SignOutEverywhereAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await accountValidation.UserAsync(userId, cancellationToken);
        security.EndSessions(user);
        await accounts.SaveUserAsync(user, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return user.ToAccountSession();
    }

    public async Task<IReadOnlyList<UserResponse>> ListUsersAsync(CancellationToken cancellationToken) =>
        (await accounts.ListUsersAsync(cancellationToken)).OrderBy(user => user.CreatedAt).Select(user => user.ToResponse()).ToList();

    public async Task RemoveUserAsync(Guid id, Guid actingUserId, CancellationToken cancellationToken)
    {
        accountValidation.CanRemove(id, actingUserId);
        var user = await accountValidation.UserAsync(id, cancellationToken);
        await RemoveLinksAsync(link => link.UserId == user.Id, cancellationToken);
        await RemoveApiTokensAsync(user.Id, cancellationToken);
        await favourites.RemoveForUserAsync(user.Id, cancellationToken);
        await inbox.ClearAsync(user.Id, cancellationToken);
        await accounts.RemoveUserAsync(user.Id, cancellationToken);
        await messages.CommitAsync(cancellationToken);
    }

    public async Task<UserResponse> UnlockUserAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await accountValidation.UserAsync(id, cancellationToken);
        security.Unlock(user);
        await accounts.SaveUserAsync(user, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return user.ToResponse();
    }

    public async Task<IssuedLink> CreatePasswordResetAsync(Guid id, Guid actingUserId, CancellationToken cancellationToken)
    {
        var user = await accountValidation.UserAsync(id, cancellationToken);
        return await IssueResetAsync(user, actingUserId, cancellationToken);
    }

    public async Task<IssuedLink?> CreateRecoveryLinkAsync(string username, CancellationToken cancellationToken)
    {
        var user = await accounts.FindUserByUsernameAsync(username.NormalizeUsername(), cancellationToken);
        if (user is null)
        {
            return null;
        }

        return await IssueResetAsync(user, createdByUserId: null, cancellationToken);
    }

    public Task<IssuedLink> CreateInviteAsync(Guid actingUserId, CancellationToken cancellationToken) =>
        IssueAsync(LinkPurpose.Invite, userId: null, actingUserId, cancellationToken);

    public async Task<IReadOnlyList<PendingLink>> ListLinksAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var all = await accounts.ListLinksAsync(cancellationToken);
        var expired = all.Where(link => security.IsExpired(link, now)).ToList();
        if (expired.Count > 0)
        {
            foreach (var link in expired)
            {
                await accounts.RemoveLinkAsync(link.Id, cancellationToken);
            }

            await messages.CommitAsync(cancellationToken);
        }

        var names = (await accounts.ListUsersAsync(cancellationToken)).ToDictionary(user => user.Id, user => user.Username);
        return all.Except(expired)
            .OrderByDescending(link => link.CreatedAt)
            .Select(link => new PendingLink(
                link.Id, link.Purpose, link.UserId is Guid userId ? names.GetValueOrDefault(userId) : null, link.CreatedAt, link.ExpiresAt))
            .ToList();
    }

    public async Task<IssuedLink> RegenerateLinkAsync(Guid id, Guid actingUserId, CancellationToken cancellationToken)
    {
        var old = await accountValidation.LinkAsync(id, cancellationToken);
        await accounts.RemoveLinkAsync(old.Id, cancellationToken);
        return await IssueAsync(old.Purpose, old.UserId, actingUserId, cancellationToken);
    }

    public async Task RevokeLinkAsync(Guid id, CancellationToken cancellationToken)
    {
        var link = await accountValidation.LinkAsync(id, cancellationToken);
        await accounts.RemoveLinkAsync(link.Id, cancellationToken);
        await messages.CommitAsync(cancellationToken);
    }

    public async Task<SecurityResponse> GetSecurityAsync(CancellationToken cancellationToken) =>
        (await securitySettings.GetSecurityAsync(cancellationToken)).ToResponse();

    public async Task<SecurityResponse> UpdateSecurityAsync(SecurityRequest request, CancellationToken cancellationToken)
    {
        accountValidation.SignInRules(request);
        var rules = await securitySettings.GetSecurityAsync(cancellationToken);
        rules.MaxFailedSignIns = request.MaxFailedSignIns;
        rules.LockoutMinutes = request.LockoutMinutes;
        rules.RequireHttps = request.RequireHttps;
        await securitySettings.SaveSecurityAsync(rules, cancellationToken);
        await messages.CommitAsync(cancellationToken, new SecuritySettingsChanged(rules.RequireHttps));
        return rules.ToResponse();
    }

    public async Task<SecurityResponse> UseDefaultHttpsRuleAsync(bool servesHttps, CancellationToken cancellationToken)
    {
        var rules = await securitySettings.GetSecurityAsync(cancellationToken);
        if (servesHttps && !rules.IsSaved)
        {
            rules.RequireHttps = true;
            await securitySettings.SaveSecurityAsync(rules, cancellationToken);
            await messages.CommitAsync(cancellationToken);
        }

        return rules.ToResponse();
    }

    /// <summary>A new password reset link for an account. Any earlier reset link for it stops working.</summary>
    private async Task<IssuedLink> IssueResetAsync(UserAccount user, Guid? createdByUserId, CancellationToken cancellationToken)
    {
        await RemoveLinksAsync(link => link.Purpose == LinkPurpose.PasswordReset && link.UserId == user.Id, cancellationToken);
        return await IssueAsync(LinkPurpose.PasswordReset, user.Id, createdByUserId, cancellationToken);
    }

    private async Task<IssuedLink> IssueAsync(LinkPurpose purpose, Guid? userId, Guid? createdByUserId, CancellationToken cancellationToken)
    {
        var issued = security.IssueLink(purpose, userId, createdByUserId, clock.GetUtcNow());
        await accounts.SaveLinkAsync(issued.Link, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return new IssuedLink(issued.Link.Id, purpose, issued.Token, issued.Link.ExpiresAt);
    }

    private async Task RemoveLinksAsync(Func<AccessLink, bool> which, CancellationToken cancellationToken)
    {
        foreach (var link in (await accounts.ListLinksAsync(cancellationToken)).Where(which))
        {
            await accounts.RemoveLinkAsync(link.Id, cancellationToken);
        }
    }

    /// <exception cref="NotFoundException">The link was never valid, was already used, was replaced or has expired.</exception>
    private async Task<AccessLink> UsableLinkAsync(string token, LinkPurpose? purpose, CancellationToken cancellationToken)
    {
        AccessLink? link = null;
        if (!string.IsNullOrWhiteSpace(token))
        {
            link = await accounts.FindLinkByTokenHashAsync(security.HashToken(token), cancellationToken);
        }

        Rule.Found(security.IsUsable(link, purpose, clock.GetUtcNow()), "This link can't be used any more. Ask for a new one.");
        return link!;
    }

    private async Task<UserAccount> BuildUserAsync(NewAccount account, bool isAdmin, CancellationToken cancellationToken)
    {
        var username = await accountValidation.NewAccountAsync(account, cancellationToken);
        return new UserAccount
        {
            Username = username,
            DisplayName = string.IsNullOrWhiteSpace(account.DisplayName) ? username : account.DisplayName.Trim(),
            PasswordHash = passwords.Hash(account.Password),
            IsAdmin = isAdmin,
            CreatedAt = clock.GetUtcNow(),
        };
    }

    public async Task<IReadOnlyList<ApiTokenResponse>> ListApiTokensAsync(Guid userId, CancellationToken cancellationToken) =>
        (await accounts.ListApiTokensAsync(userId, cancellationToken))
            .OrderByDescending(token => token.CreatedAt)
            .Select(token => token.ToResponse())
            .ToList();

    public async Task<IssuedApiToken> CreateApiTokenAsync(Guid userId, CreateApiTokenRequest request, CancellationToken cancellationToken)
    {
        (await featureSettings.GetFeaturesAsync(cancellationToken)).RequireAiTools();
        var name = accountValidation.ApiTokenName(request.Name);
        var days = accountValidation.ApiTokenDays(request.ExpiresInDays);
        var user = await accountValidation.UserAsync(userId, cancellationToken);
        var issued = security.IssueApiToken(user.Id, name, days, request.ReadOnly, clock.GetUtcNow());
        await accounts.SaveApiTokenAsync(issued.Token, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        var token = issued.Token;
        return new IssuedApiToken(token.Id, token.Name, issued.Secret, token.CreatedAt, token.ExpiresAt, token.ReadOnly);
    }

    public async Task RevokeApiTokenAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var token = (await accounts.ListApiTokensAsync(userId, cancellationToken)).FirstOrDefault(token => token.Id == id)
            .OrNotFound("That token no longer exists.");
        await accounts.RemoveApiTokenAsync(token.Id, cancellationToken);
        await messages.CommitAsync(cancellationToken);
    }

    public async Task<ApiTokenSession?> FindApiTokenSessionAsync(string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) || !(await featureSettings.GetFeaturesAsync(cancellationToken)).AiTools)
        {
            return null;
        }

        var now = clock.GetUtcNow();
        var stored = await accounts.FindApiTokenByHashAsync(security.HashToken(token), cancellationToken);
        if (stored is null || security.IsExpired(stored, now))
        {
            return null;
        }

        var user = await accounts.FindUserAsync(stored.UserId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        await accounts.MarkApiTokenUsedAsync(stored.Id, now, now - security.LastUsedPrecision, cancellationToken);
        return new ApiTokenSession(user.ToSession(), stored.ReadOnly);
    }

    private async Task RemoveApiTokensAsync(Guid userId, CancellationToken cancellationToken)
    {
        foreach (var token in await accounts.ListApiTokensAsync(userId, cancellationToken))
        {
            await accounts.RemoveApiTokenAsync(token.Id, cancellationToken);
        }
    }
}
