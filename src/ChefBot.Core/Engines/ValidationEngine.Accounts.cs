using ChefBot.Core.Managers.Contracts.Messages;
using ChefBot.Core.Utilities;

namespace ChefBot.Core.Engines;

/// <content>Checks on accounts, passwords and API tokens.</content>
internal sealed partial class ValidationEngine
{
    public async Task SetupIsOpenAsync(CancellationToken cancellationToken)
    {
        Rule.NoConflict(
            await accounts.AnyUsersAsync(cancellationToken),
            "ChefBot is already set up. Sign in, or ask an admin for an invite link.");
    }

    /// <summary>Checks the details for a new account and returns its normalized username.</summary>
    public async Task<string> NewAccountAsync(NewAccount account, CancellationToken cancellationToken)
    {
        var username = Usernames.Normalize(account.Username);
        Rule.Require(
            ValidUsername.IsMatch(username),
            "A username needs 3 to 32 characters: letters, numbers, dots, dashes or underscores.");

        Password(account.Password);
        Rule.NoConflict(
            await accounts.FindUserByUsernameAsync(username, cancellationToken) is not null,
            $"The username {username} is already taken.");

        return username;
    }

    public static string Password(string? password)
    {
        Rule.Require(
            (password ?? string.Empty).Length >= MinimumPasswordLength,
            $"A password needs at least {MinimumPasswordLength} characters.");
        return password!;
    }

    /// <summary>A trimmed API token name: not blank, and at most <see cref="ApiTokenNameLength"/> characters.</summary>
    public static string ApiTokenName(string? name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        Rule.Require(trimmed.Length != 0, "Give the token a name, such as the assistant it is for.");

        Rule.Require(trimmed.Length <= ApiTokenNameLength, $"A token's name can have at most {ApiTokenNameLength} characters.");
        return trimmed;
    }

    /// <summary>How many days a new API token lasts: null for until it is revoked, otherwise 1 to <see cref="SecurityEngine.MaxApiTokenDays"/>.</summary>
    public static int? ApiTokenDays(int? days)
    {
        Rule.Require(
            days is null or (>= 1 and <= SecurityEngine.MaxApiTokenDays),
            $"A token can last 1 to {SecurityEngine.MaxApiTokenDays} days, or until you revoke it. Pick one of those.");
        return days;
    }

    /// <summary>A trimmed inbox note: not blank, and at most <see cref="InboxNoteLength"/> characters.</summary>
    public static string InboxNote(string? text)
    {
        var trimmed = (text ?? string.Empty).Trim();
        Rule.Require(trimmed.Length != 0, "An inbox message needs some text.");

        Rule.Require(trimmed.Length <= InboxNoteLength, $"An inbox message can have at most {InboxNoteLength} characters.");
        return trimmed;
    }

    public static void CanRemove(Guid id, Guid actingUserId)
    {
        Rule.Require(id != actingUserId, "You can't remove your own account.");
    }
}
