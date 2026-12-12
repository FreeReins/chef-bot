using Castaway;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

[MapsTo(typeof(RecipeFeed))]
internal sealed class RecipeFeedEntity
{
    public Guid Id { get; set; }

    public string Url { get; set; } = string.Empty;

    public string? Title { get; set; }

    public DateTimeOffset AddedAt { get; set; }

    public DateTimeOffset? CheckedAt { get; set; }

    public string? LastResult { get; set; }

    public DateTimeOffset? DueAt { get; set; }
}
