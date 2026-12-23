namespace ChefBot.Recipes.Engines.Transformation;

/// <summary>
/// A recipe as the parts a reader sees, in reading order, for the files people read rather than import: plain text,
/// Markdown and PDF. Each writer lays out the same parts, so the formats say the same things. Made with
/// <see cref="RecipeDocumentExtensions.ToDocument"/>.
/// </summary>
/// <param name="Title">The recipe's name.</param>
/// <param name="Facts">"Serves 4 · Prep 20 min · Cook 10 min · Total 1 h 30 min".</param>
/// <param name="Description">A short summary of the dish, or null.</param>
/// <param name="Ingredients">
/// The ingredient lines as the recipe writes them, in order, with each section's heading line ("Glaze:") before its
/// first line; <see cref="Extensions.SectionLineExtensions.SectionHeading"/> tells them apart.
/// </param>
/// <param name="Steps">
/// The steps, in order, with each section's heading line ("Glaze:") before its first step; see
/// <see cref="RecipeDocumentExtensions.NumberedSteps"/>.
/// </param>
/// <param name="Notes">The cook's own notes, or null.</param>
/// <param name="YieldText">What it makes, such as "8 tacos", or null.</param>
/// <param name="Author">Who wrote it, or null.</param>
/// <param name="SourceUrl">The web page it came from, or null.</param>
/// <param name="Tags">Its tags.</param>
internal sealed record RecipeDocument(
    string Title,
    string Facts,
    string? Description,
    IReadOnlyList<string> Ingredients,
    IReadOnlyList<string> Steps,
    string? Notes,
    string? YieldText,
    string? Author,
    string? SourceUrl,
    IReadOnlyList<string> Tags);
