namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>Someone who has marked at least one favourite, by the name they have now.</summary>
public sealed record FavouritePerson(Guid UserId, string Name);
