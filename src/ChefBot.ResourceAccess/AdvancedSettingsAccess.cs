using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IAdvancedSettingsAccess"/>
internal sealed class AdvancedSettingsAccess(ChefBotDbContext db) : IAdvancedSettingsAccess
{
    public async Task<AdvancedSettings> GetAdvancedAsync(CancellationToken cancellationToken) =>
        await SettingsRows.FindAsync<AdvancedSettingsEntity>(db, cancellationToken) is { } row
            ? new AdvancedSettings
            {
                AvoidRepeatDays = row.AvoidRepeatDays,
                ExpiringSoonDays = row.ExpiringSoonDays,
                PerishableWithinDays = row.PerishableWithinDays,
                Words = new ClassifierWords
                {
                    BreakfastWords = [.. row.BreakfastWords],
                    SnackWords = [.. row.SnackWords],
                    SweetWords = [.. row.SweetWords],
                    DrinkWords = [.. row.DrinkWords],
                    SlowCookerWords = [.. row.SlowCookerWords],
                    NotAMealWords = [.. row.NotAMealWords],
                    MainWords = [.. row.MainWords],
                },
                IsSaved = true,
            }
            : new AdvancedSettings();

    public Task SaveAdvancedAsync(AdvancedSettings settings, CancellationToken cancellationToken) =>
        SettingsRows.SaveAsync(db, new AdvancedSettingsEntity
        {
            AvoidRepeatDays = settings.AvoidRepeatDays,
            ExpiringSoonDays = settings.ExpiringSoonDays,
            PerishableWithinDays = settings.PerishableWithinDays,
            BreakfastWords = [.. settings.Words.BreakfastWords],
            SnackWords = [.. settings.Words.SnackWords],
            SweetWords = [.. settings.Words.SweetWords],
            DrinkWords = [.. settings.Words.DrinkWords],
            SlowCookerWords = [.. settings.Words.SlowCookerWords],
            NotAMealWords = [.. settings.Words.NotAMealWords],
            MainWords = [.. settings.Words.MainWords],
        }, cancellationToken);
}
