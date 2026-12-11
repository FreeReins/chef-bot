using ChefBot.Contracts.Messages;

namespace ChefBot.Contracts.Services;

/// <summary>
/// Bringing recipes into the library from files, archives, web pages, photos and the sample recipes, and asking an AI
/// model what recipes are missing.
/// </summary>
public interface IRecipeImportManager
{
    /// <summary>
    /// Downloads the photos an import found for a recipe and keeps copies. Only public internet addresses are
    /// downloaded. A photo that can't be downloaded stays waiting.
    /// </summary>
    /// <returns>What went wrong with each photo that couldn't be downloaded; empty when all of them worked.</returns>
    Task<IReadOnlyList<string>> FetchImagesAsync(FetchRecipeImages command, CancellationToken cancellationToken);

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

    /// <summary>
    /// Asks the AI model chosen for completing recipes what one recipe is missing, now, and keeps its suggestions to
    /// look at, replacing any earlier ones. Nothing in the recipe changes until they are applied.
    /// </summary>
    /// <exception cref="NotFoundException">There is no such recipe, or it has been archived.</exception>
    /// <exception cref="RuleViolationException">No AI model is set up.</exception>
    /// <exception cref="AiUnavailableException">The model couldn't be reached, refused, or gave no usable answer.</exception>
    Task<RecipeSuggestionResponse> SuggestDetailsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>A recipe's suggestions, marked stale when the recipe changed after they were made.</summary>
    /// <exception cref="NotFoundException">There is no such recipe, it has been archived, or it has no suggestions.</exception>
    Task<RecipeSuggestionResponse> GetSuggestionAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Makes the chosen suggested changes to a recipe, as an edit would, and marks the suggestions applied.</summary>
    /// <exception cref="NotFoundException">There is no such recipe or suggestion, or it was already applied or dismissed.</exception>
    /// <exception cref="ConflictException">The recipe changed after the suggestions were made.</exception>
    /// <exception cref="RuleViolationException">No change was chosen, or the result isn't a valid recipe.</exception>
    Task<RecipeResponse> ApplySuggestionAsync(Guid id, ApplySuggestionRequest request, CancellationToken cancellationToken);

    /// <summary>Keeps a recipe as it is and sets its suggestions aside, so the library sweep doesn't ask again until it changes.</summary>
    /// <exception cref="NotFoundException">There is no such recipe, or it has been archived.</exception>
    Task DismissSuggestionAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>How many recipes are missing details and how many have suggestions waiting, for offering the library sweep.</summary>
    Task<DetailsSweepStatusResponse> GetDetailsSweepAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Queues every recipe that is missing details, and has no suggestions for how it is now, for the AI model to look
    /// at in the background (<see cref="SuggestRecipeDetails"/>). Suggestions appear on each recipe as they are ready.
    /// </summary>
    /// <exception cref="RuleViolationException">No AI model is set up.</exception>
    Task<DetailsSweepResponse> StartDetailsSweepAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Makes suggestions for one recipe queued by the library sweep. Does nothing when the recipe is gone, has
    /// everything, or already has suggestions for how it is now, so it is safe to run twice.
    /// </summary>
    /// <returns>True when the model was asked.</returns>
    /// <exception cref="RuleViolationException">No AI model is set up any more.</exception>
    /// <exception cref="AiUnavailableException">The model couldn't be reached, refused, or gave no usable answer.</exception>
    Task<bool> SuggestDetailsForSweepAsync(SuggestRecipeDetails command, CancellationToken cancellationToken);

    /// <summary>The setup wizard's sample recipes, marked when already in the library.</summary>
    Task<IReadOnlyList<SampleRecipeResponse>> GetSamplesAsync(CancellationToken cancellationToken);

    /// <summary>Adds the chosen samples. Names already in the library are skipped.</summary>
    Task<AddSamplesResponse> AddSamplesAsync(AddSamplesRequest request, CancellationToken cancellationToken);

}
