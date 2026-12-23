using ChefBot.Contracts.Messages;

namespace ChefBot.Contracts.Services;

/// <summary>
/// Bringing recipes into the library from files, archives, web pages, photos and the sample recipes.
/// </summary>
public interface IRecipeImportManager
{
    /// <summary>
    /// Downloads the photos an import found for a recipe and keeps copies. Only public internet addresses are
    /// downloaded. A photo that can't be downloaded stays waiting.
    /// </summary>
    /// <returns>What went wrong with each photo that couldn't be downloaded; empty when all of them worked.</returns>
    Task<IReadOnlyList<string>> FetchImagesAsync(FetchRecipeImages command, CancellationToken cancellationToken);

    /// <summary>
    /// Asks for the web page of each recipe with no photo to be read again for its photo, in the background, one
    /// <see cref="FetchRecipePhoto"/> per recipe. Recipes without a web address are left alone.
    /// </summary>
    /// <param name="cookbookId">Only the recipes in this cookbook; null for the whole library.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <exception cref="NotFoundException">The cookbook doesn't exist.</exception>
    Task<PhotoFetchResponse> FetchMissingPhotosAsync(Guid? cookbookId, CancellationToken cancellationToken);

    /// <summary>
    /// Reads the recipe's web page again and queues its photo for download, changing nothing else on the recipe. Does
    /// nothing when the recipe is gone, archived, already has a photo or has no web address, so it is safe to run twice.
    /// </summary>
    /// <returns>Why no photo was found on the page; null when one was queued or there was nothing to do.</returns>
    /// <exception cref="RuleViolationException">ChefBot can't read the page's recipe any more.</exception>
    /// <exception cref="RecipeSourceException">The page couldn't be downloaded.</exception>
    Task<string?> FetchPhotoAsync(FetchRecipePhoto command, CancellationToken cancellationToken);

    /// <summary>The kinds of recipe file that can be imported.</summary>
    IReadOnlyList<RecipeFileFormatResponse> GetFileFormats();

    /// <summary>
    /// Adds the recipes in an uploaded file, and puts them in the request's cookbook when it names one. Importing the
    /// same file again adds nothing new.
    /// </summary>
    Task<FileImportResult> ImportFileAsync(ImportFileRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Adds the recipes in an uploaded archive, such as a Mealie backup .zip, with their photos. A recipe already in
    /// the library is left alone, except that one with no photos gets the archive's. Importing the same archive again
    /// adds nothing new.
    /// </summary>
    /// <param name="fileName">The archive's name, which decides the format.</param>
    /// <param name="archive">The archive's bytes. It must allow seeking.</param>
    /// <param name="cookbookId">A cookbook to put the recipes added in; null for none.</param>
    /// <param name="cancellationToken">Stops the import.</param>
    /// <exception cref="RuleViolationException">The file isn't an archive ChefBot can read.</exception>
    /// <exception cref="NotFoundException">The cookbook doesn't exist.</exception>
    Task<FileImportResult> ImportArchiveAsync(string fileName, Stream archive, Guid? cookbookId, CancellationToken cancellationToken);

    /// <summary>
    /// Adds the recipe on a web page, read with the reader for its site (<see cref="WebImportResponse.ReadWith"/>
    /// names it), and queues its photos for download. Only public internet addresses are downloaded.
    /// </summary>
    /// <exception cref="RuleViolationException">The address isn't a web address, or the page has no recipe ChefBot can read.</exception>
    /// <exception cref="ConflictException">That page, or a recipe with the same name, is already in the library.</exception>
    /// <exception cref="RecipeSourceException">The page couldn't be downloaded.</exception>
    Task<WebImportResponse> ImportFromWebAsync(WebRecipeRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Reads a recipe's web page again and replaces what was imported from it: name, ingredients, steps, times, tags
    /// and the other details, with the page's photos queued for download. The recipe keeps its cookbooks, favourites,
    /// reviews, history and uploaded photos, and its notes and photos when the page has none. Use it when the first
    /// import went wrong or the page has changed.
    /// </summary>
    /// <param name="id">The recipe.</param>
    /// <param name="cancellationToken">Stops the import.</param>
    /// <returns>The recipe as saved, and the reader that read the page.</returns>
    /// <exception cref="NotFoundException">The recipe doesn't exist or has been archived.</exception>
    /// <exception cref="RuleViolationException">The recipe has no web address, or the page has no recipe ChefBot can read.</exception>
    /// <exception cref="ConflictException">The page now names the recipe after another recipe in the library.</exception>
    /// <exception cref="RecipeSourceException">The page couldn't be downloaded.</exception>
    Task<WebImportResponse> ReimportAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// <see cref="ImportFromWebAsync(WebRecipeRequest, CancellationToken)"/>, with the cookbook named rather than
    /// chosen by id, as an AI assistant gives it.
    /// </summary>
    /// <param name="url">The recipe page's address.</param>
    /// <param name="cookbookName">The cookbook to put the recipe in, in any case; null or empty for none.</param>
    /// <param name="cancellationToken">Stops the import.</param>
    /// <exception cref="NotFoundException">There is no cookbook with that name.</exception>
    Task<WebImportResponse> ImportFromWebAsync(string url, string? cookbookName, CancellationToken cancellationToken);

    /// <summary>
    /// Reads a recipe from photos of it with the AI model chosen for reading photos, ready to check in the recipe
    /// form. Nothing is saved.
    /// </summary>
    /// <exception cref="RuleViolationException">
    /// The photos aren't images, are too many or too large, no AI model is set up, or no recipe could be read from them.
    /// </exception>
    /// <exception cref="AiUnavailableException">The model couldn't be reached, refused, or gave no usable answer.</exception>
    Task<RecipePhotoResponse> ReadRecipePhotoAsync(RecipePhotoRequest request, CancellationToken cancellationToken);

    /// <summary>The setup wizard's sample recipes, marked when already in the library.</summary>
    Task<IReadOnlyList<SampleRecipeResponse>> GetSamplesAsync(CancellationToken cancellationToken);

    /// <summary>Adds the chosen samples. Names already in the library are skipped.</summary>
    Task<AddSamplesResponse> AddSamplesAsync(AddSamplesRequest request, CancellationToken cancellationToken);
}
