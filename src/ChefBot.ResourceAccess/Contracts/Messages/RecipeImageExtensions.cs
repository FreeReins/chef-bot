namespace ChefBot.ResourceAccess.Contracts.Messages;

public static class RecipeImageExtensions
{
    extension(RecipeImage image)
    {
        /// <summary>True once the photo's bytes have been downloaded and stored.</summary>
        public bool IsStored => image.ContentType is not null;
    }
}
