using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Engines;

/// <summary>
/// The load-or-throw lookups and checks two or more subsystems share. Each subsystem has its own
/// <c>*ValidationEngine</c> for its own rules.
/// </summary>
public sealed class ValidationEngine(IAccountAccess accounts, IRecipeAccess recipes)
{
    public async Task<Recipe> RecipeAsync(Guid id, CancellationToken cancellationToken) =>
        (await recipes.FindAsync(id, cancellationToken)).OrNotFound($"There is no recipe with id {id}.");

    public async Task<UserAccount> UserAsync(Guid id, CancellationToken cancellationToken) =>
        (await accounts.FindUserAsync(id, cancellationToken)).OrNotFound("That account no longer exists.");

    /// <summary>A time of day in its saved form, HH:mm.</summary>
    public static string TimeOfDay(string? time) => DailyTime.Format(DailyTime.Parse(time));
}
