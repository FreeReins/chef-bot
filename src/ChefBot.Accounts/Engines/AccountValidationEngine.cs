using System.Text.RegularExpressions;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Accounts.Engines;

/// <summary>
/// Checks on setup, accounts, passwords, invite links, API tokens and the sign-in rules.
/// </summary>
internal sealed class AccountValidationEngine(IAccountAccess accounts)
{
    public const int MinimumPasswordLength = 8;

    /// <summary>The longest name an API token can have.</summary>
    public const int ApiTokenNameLength = 80;

    private static readonly Regex ValidUsername = new("^[a-z0-9._-]{3,32}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<UserAccount> UserAsync(Guid id, CancellationToken cancellationToken) =>
        (await accounts.FindUserAsync(id, cancellationToken)).OrNotFound("That account no longer exists.");

    public async Task<AccessLink> LinkAsync(Guid id, CancellationToken cancellationToken) =>
        (await accounts.FindLinkAsync(id, cancellationToken)).OrNotFound("That link no longer exists.");

    public async Task SetupIsOpenAsync(CancellationToken cancellationToken)
    {
        Rule.NoConflict(
            await accounts.AnyUsersAsync(cancellationToken),
            "ChefBot is already set up. Sign in, or ask an admin for an invite link.");
    }

    /// <summary>Checks the details for a new account and returns its normalized username.</summary>
    public async Task<string> NewAccountAsync(NewAccount account, CancellationToken cancellationToken)
    {
        var username = account.Username.NormalizeUsername();
        Rule.Require(
            ValidUsername.IsMatch(username),
            "A username needs 3 to 32 characters: letters, numbers, dots, dashes or underscores.");

        Password(account.Password);
        Rule.NoConflict(
            await accounts.FindUserByUsernameAsync(username, cancellationToken) is not null,
            $"The username {username} is already taken.");

        return username;
    }

    public string Password(string? password)
    {
        Rule.Require(
            (password ?? string.Empty).Length >= MinimumPasswordLength,
            $"A password needs at least {MinimumPasswordLength} characters.");
        return password!;
    }

    /// <summary>A trimmed API token name: not blank, and at most <see cref="ApiTokenNameLength"/> characters.</summary>
    public string ApiTokenName(string? name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        Rule.Require(trimmed.Length != 0, "Give the token a name, such as the assistant it is for.");

        Rule.Require(trimmed.Length <= ApiTokenNameLength, $"A token's name can have at most {ApiTokenNameLength} characters.");
        return trimmed;
    }

    /// <summary>How many days a new API token lasts: null for until it is revoked, otherwise 1 to <see cref="SecurityEngine.MaxApiTokenDays"/>.</summary>
    public int? ApiTokenDays(int? days)
    {
        Rule.Require(
            days is null or (>= 1 and <= SecurityEngine.MaxApiTokenDays),
            $"A token can last 1 to {SecurityEngine.MaxApiTokenDays} days, or until you revoke it. Pick one of those.");
        return days;
    }

    public void CanRemove(Guid id, Guid actingUserId)
    {
        Rule.Require(id != actingUserId, "You can't remove your own account.");
    }

    public void SignInRules(SecurityRequest request)
    {
        Rule.Require(request.MaxFailedSignIns is not (< 0 or > 100), "Failed attempts must be between 0 and 100. Zero turns lockout off.");

        Rule.Require(request.LockoutMinutes is not (< 1 or > 1440), "The lockout must last between 1 minute and 24 hours.");
    }
}
