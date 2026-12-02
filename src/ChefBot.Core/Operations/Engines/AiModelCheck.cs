using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Operations.Engines;

/// <summary>How ChefBot checks an AI model is reachable and answers as asked.</summary>
internal static class AiModelCheck
{
    /// <summary>A short question that only checks a model answers, and answers in JSON.</summary>
    public static AiQuestion AiTestQuestion() => new(
        "You are checking that a connection works. Answer only with the JSON asked for.",
        "Set ok to true.",
        [],
        """{"type":"object","properties":{"ok":{"type":"boolean"}},"required":["ok"],"additionalProperties":false}""",
        "connection_check");
}
