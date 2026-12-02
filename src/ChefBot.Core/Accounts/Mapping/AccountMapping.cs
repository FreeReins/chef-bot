using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Accounts.Mapping;

/// <summary>
/// Turns accounts, sessions, API tokens and the sign-in rules into responses.
/// </summary>
internal static class AccountMapping
{
    public static UserResponse ToResponse(this UserAccount user) =>
        new(user.Id, user.Username, user.DisplayName, user.IsAdmin, user.CreatedAt, user.LockedUntil);

    public static SessionInfo ToSession(this UserAccount user) => new(user.Id, user.Username, user.IsAdmin, user.SessionVersion);

    public static AccountSession ToAccountSession(this UserAccount user) => new(user.ToResponse(), user.ToSession());

    public static ApiTokenResponse ToResponse(this ApiToken token) =>
        new(token.Id, token.Name, token.CreatedAt, token.ExpiresAt, token.LastUsedAt, token.ReadOnly);

    public static SecurityResponse ToResponse(this SecuritySettings rules) =>
        new(rules.MaxFailedSignIns, rules.LockoutMinutes, rules.RequireHttps);
}
