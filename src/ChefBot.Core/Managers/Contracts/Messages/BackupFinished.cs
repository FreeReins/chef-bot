using Wolverine.Attributes;

namespace ChefBot.Core.Managers.Contracts.Messages;

/// <summary>Event: a backup, asked for or scheduled, finished or failed. The outcome is in the backup settings.</summary>
/// <param name="Succeeded">Whether a new backup file was written.</param>
[MessageIdentity("chefbot.backup-finished.v1")]
public sealed record BackupFinished(bool Succeeded);
