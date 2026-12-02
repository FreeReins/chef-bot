namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>The bytes of one recipe photo.</summary>
public sealed record RecipeImageFile(Guid ImageId, string ContentType, byte[] Data);
