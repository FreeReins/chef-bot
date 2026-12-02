using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IAiSettingsAccess"/>
/// <remarks>The API keys are encrypted by <see cref="SecretBox"/> before they are stored.</remarks>
internal sealed partial class AiSettingsAccess(ChefBotDbContext db, SecretBox secrets, ILogger<AiSettingsAccess> logger) : IAiSettingsAccess
{
    public async Task<AiSettings> GetAiAsync(CancellationToken cancellationToken)
    {
        var rows = await db.AiModels.ToListAsync(cancellationToken);
        var models = new List<AiModel>();
        foreach (var row in rows.OrderBy(model => model.Position))
        {
            // A key stored before keys were encrypted is encrypted now, straight away, like sign-in counters.
            if (SecretBox.IsPlain(row.ApiKey))
            {
                var sealedKey = secrets.Seal(row.ApiKey);
                await db.AiModels.Where(model => model.Id == row.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(model => model.ApiKey, sealedKey), cancellationToken);
            }

            var model = row.ToContract();
            if (secrets.Open(row.ApiKey) is { } key)
            {
                model.ApiKey = key;
            }
            else
            {
                model.ApiKey = string.Empty;
                LogUnreadableKey(model.Name);
            }

            models.Add(model);
        }

        return new AiSettings
        {
            Models = models,
            Routes = (await db.AiRoutes.ToListAsync(cancellationToken)).Select(route => route.ToContract()).ToList(),
        };
    }

    public async Task SaveAiAsync(AiSettings ai, CancellationToken cancellationToken)
    {
        var tracked = await db.AiModels.ToDictionaryAsync(model => model.Id, cancellationToken);
        var wanted = ai.Models.Select(model => model.ToEntity()).ToList();
        foreach (var model in wanted)
        {
            model.ApiKey = secrets.Seal(model.ApiKey);
        }

        var wantedIds = wanted.Select(model => model.Id).ToHashSet();

        db.AiModels.RemoveRange(tracked.Values.Where(model => !wantedIds.Contains(model.Id)));
        foreach (var fresh in wanted)
        {
            if (tracked.TryGetValue(fresh.Id, out var row))
            {
                db.CopyInto(row, fresh);
            }
            else
            {
                db.AiModels.Add(fresh);
            }
        }

        var trackedRoutes = await db.AiRoutes.ToDictionaryAsync(route => route.Task, cancellationToken);
        var wantedRoutes = ai.Routes.Select(route => route.ToEntity()).ToList();
        var wantedTasks = wantedRoutes.Select(route => route.Task).ToHashSet();
        db.AiRoutes.RemoveRange(trackedRoutes.Values.Where(route => !wantedTasks.Contains(route.Task)));
        foreach (var fresh in wantedRoutes)
        {
            if (trackedRoutes.TryGetValue(fresh.Task, out var row))
            {
                row.ModelId = fresh.ModelId;
            }
            else
            {
                db.AiRoutes.Add(fresh);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message =
        "The API key for the AI model {Model} can't be read: it was saved by another ChefBot, such as before restoring a " +
        "backup on a new computer. Enter the key again under Settings, AI assistants.")]
    private partial void LogUnreadableKey(string model);
}
