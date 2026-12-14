namespace ChefBot.Contracts;

/// <summary>ChefBot couldn't find out its latest release, or couldn't start installing it.</summary>
public sealed class UpdateException(string message, Exception? innerException = null)
    : ChefBotException(message, innerException);
