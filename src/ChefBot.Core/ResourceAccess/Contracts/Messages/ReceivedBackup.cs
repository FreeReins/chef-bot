namespace ChefBot.Core.ResourceAccess.Contracts.Messages;

/// <summary>An uploaded backup file, checked and held under a temporary name until it is kept or discarded.</summary>
/// <param name="TemporaryName">The file's name while it waits; it isn't listed as a backup.</param>
/// <param name="CreatedAt">When the backup was made, from the file; null when the file doesn't say.</param>
/// <param name="Users">How many accounts it holds. Restoring one with none would leave nobody able to sign in.</param>
internal sealed record ReceivedBackup(string TemporaryName, DateTimeOffset? CreatedAt, int Users);
