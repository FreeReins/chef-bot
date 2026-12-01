using Wolverine.Attributes;

namespace ChefBot.Core.Managers.Contracts.Messages;

/// <summary>
/// Command, sent when an admin asks for a backup now: make one in the background and apply the retention rules.
/// <see cref="BackupFinished"/> says when it is done. A backup finished since it was asked for already covers it, so
/// it is made once however often the command is handled, and a second press while one runs adds nothing.
/// </summary>
/// <param name="RequestedAt">When the backup was asked for.</param>
[MessageIdentity("chefbot.run-backup.v1")]
public sealed record RunBackup(DateTimeOffset RequestedAt);
