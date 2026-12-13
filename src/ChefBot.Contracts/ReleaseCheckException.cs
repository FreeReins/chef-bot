namespace ChefBot.Contracts;

/// <summary>ChefBot couldn't find out which version of itself was released last.</summary>
public sealed class ReleaseCheckException(string message, Exception? innerException = null)
    : ChefBotException(message, innerException);
