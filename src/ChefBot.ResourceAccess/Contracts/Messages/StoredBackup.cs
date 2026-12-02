namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>A backup file on disk.</summary>
public sealed record StoredBackup(string Name, DateTimeOffset CreatedAt, long SizeBytes);
