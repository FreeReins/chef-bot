namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>How many items a to-do app took, and what went wrong when it didn't take them all.</summary>
public sealed record ToDoDelivery(int Sent, string? Problem = null);
