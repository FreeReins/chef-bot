using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests.Recipes;

/// <summary>Importing a recipe again from its web page, to fix what the first import got wrong.</summary>
public class RecipeReimportTests
{
    private const string SoupUrl = "https://blog.example/recipes/soup";

    private const string SoupPage = """
        <!doctype html><html><head><script type="application/ld+json">
        { "@context": "https://schema.org", "@type": "Recipe", "name": "Tomato Soup", "recipeCategory": "Dinner",
          "prepTime": "PT15M", "keywords": "vegetarian", "description": "A bright soup.",
          "image": ["/img/soup.jpg", "https://cdn.example/soup-wide.jpg"],
          "recipeIngredient": ["2 lb tomatoes", "1 cup basil"],
          "recipeInstructions": ["Roast the tomatoes.", "Blend with the basil."] }
        </script></head></html>
        """;

    private const string BarePage = """
        <!doctype html><html><head><script type="application/ld+json">
        { "@context": "https://schema.org", "@type": "Recipe", "name": "Tomato Soup", "recipeIngredient": ["2 lb tomatoes", "1 cup basil"] }
        </script></head></html>
        """;

    private const string NoRecipePage = "<!doctype html><html><head><title>Soup</title></head><body>Gone fishing.</body></html>";

    /// <summary>A soup whose first import missed its basil and its second step, which the household then corrected.</summary>
    private static Recipe BrokenSoup()
    {
        var recipe = TestData.NewRecipe("Tomato Soup", RecipeCourse.Snack, true, "2 lb tomatoes");
        recipe.SourceUrl = SoupUrl;
        recipe.Instructions = ["Roast the tomatoes."];
        recipe.Notes = "Less salt for Sam.";
        recipe.CookMinutes = 60;
        return recipe;
    }

    private static TestCore With(string page, params Recipe[] recipes)
    {
        var core = new TestCore();
        core.Web.Pages[SoupUrl] = page;
        core.Recipes.Rows.AddRange(recipes);
        return core;
    }

    [Test]
    public async Task Replaces_what_the_page_gives_and_keeps_the_households_own()
    {
        var cookbook = new Cookbook { Name = "Soups" };
        var soup = BrokenSoup();
        soup.CookbookIds = [cookbook.Id];
        var core = With(SoupPage, soup);
        core.Cookbooks.Rows.Add(cookbook);

        var result = await core.RecipeImportManager().ReimportAsync(soup.Id, default);

        var saved = core.Recipes.Rows.Single();
        await Assert.That(result.ReadWith).IsEqualTo("Any site (schema.org)");
        await Assert.That(result.Recipe.Id).IsEqualTo(soup.Id);
        await Assert.That(string.Join(", ", saved.Ingredients.Select(line => line.Text))).IsEqualTo("2 lb tomatoes, 1 cup basil");
        await Assert.That(string.Join(" ", saved.Instructions)).IsEqualTo("Roast the tomatoes. Blend with the basil.");
        await Assert.That(saved.Description).IsEqualTo("A bright soup.");
        await Assert.That(string.Join(", ", saved.Tags)).IsEqualTo("Dinner, vegetarian");
        await Assert.That(saved.PrepMinutes).IsEqualTo(15);
        await Assert.That(saved.CookMinutes).IsNull();
        await Assert.That(saved.Course).IsEqualTo(RecipeCourse.Snack);
        await Assert.That(saved.IsSlowCooker).IsTrue();
        await Assert.That(saved.Notes).IsEqualTo("Less salt for Sam.");
        await Assert.That(saved.CookbookIds).IsEquivalentTo([cookbook.Id]);
        await Assert.That(core.Messages.Published.OfType<RecipeChanged>().Single().RecipeId).IsEqualTo(soup.Id);
        await Assert.That(core.Messages.Commits).IsEqualTo(1);
    }

    [Test]
    [Arguments("""[{ "@type": "HowToSection", "name": "Directions", "itemListElement": [] }]""")]
    [Arguments("""["Directions:"]""")]
    public async Task Steps_are_kept_when_the_page_gives_only_a_heading(string instructions)
    {
        var page = BarePage.Replace("\"1 cup basil\"]", $"\"1 cup basil\"], \"recipeInstructions\": {instructions}", StringComparison.Ordinal);
        var core = With(page, BrokenSoup());

        await core.RecipeImportManager().ReimportAsync(core.Recipes.Rows.Single().Id, default);

        await Assert.That(core.Recipes.Rows.Single().Instructions).IsEquivalentTo(["Roast the tomatoes."]);
    }

    [Test]
    public async Task Details_the_page_doesnt_give_are_kept()
    {
        var soup = BrokenSoup();
        soup.Description = "Sam's favourite.";
        soup.Instructions = ["Roast the tomatoes.", "Blend."];
        soup.PrepMinutes = 10;
        soup.YieldText = "4 bowls";
        soup.Author = "Gran";
        soup.Tags = ["quick"];
        var core = With(BarePage, soup);

        await core.RecipeImportManager().ReimportAsync(soup.Id, default);

        var saved = core.Recipes.Rows.Single();
        await Assert.That(saved.Ingredients.Count).IsEqualTo(2);
        await Assert.That(saved.Description).IsEqualTo("Sam's favourite.");
        await Assert.That(string.Join(" ", saved.Instructions)).IsEqualTo("Roast the tomatoes. Blend.");
        await Assert.That(saved.PrepMinutes).IsEqualTo(10);
        await Assert.That(saved.CookMinutes).IsEqualTo(60);
        await Assert.That(saved.YieldText).IsEqualTo("4 bowls");
        await Assert.That(saved.Author).IsEqualTo("Gran");
        await Assert.That(string.Join(", ", saved.Tags)).IsEqualTo("quick");
    }

    [Test]
    public async Task A_recipe_with_no_photo_to_show_gets_the_pages()
    {
        var soup = BrokenSoup();
        soup.Images = [new RecipeImage { SourceUrl = "https://blog.example/img/old.jpg" }];
        var core = With(SoupPage, soup);

        await core.RecipeImportManager().ReimportAsync(soup.Id, default);

        var saved = core.Recipes.Rows.Single();
        await Assert.That(string.Join(", ", saved.Images.Select(image => image.SourceUrl))).IsEqualTo("https://blog.example/img/soup.jpg");
        var fetch = core.Messages.Published.OfType<FetchRecipeImages>().Single();
        await Assert.That(fetch.Alternates!["https://blog.example/img/soup.jpg"]).IsEquivalentTo(["https://cdn.example/soup-wide.jpg"]);
    }

    [Test]
    public async Task A_photo_that_shows_is_never_swapped_for_one_that_might_not_download()
    {
        var soup = BrokenSoup();
        soup.Images =
        [
            new RecipeImage { SourceUrl = "https://cdn.example/soup-wide.jpg", ContentType = "image/jpeg" },
            new RecipeImage { ContentType = "image/png" },
        ];
        var core = With(SoupPage, soup);

        await core.RecipeImportManager().ReimportAsync(soup.Id, default);

        var saved = core.Recipes.Rows.Single();
        await Assert.That(string.Join(", ", saved.Images.Select(image => image.SourceUrl ?? "uploaded")))
            .IsEqualTo("https://cdn.example/soup-wide.jpg, uploaded");
        await Assert.That(core.Messages.Published.OfType<FetchRecipeImages>().Count()).IsEqualTo(0);
    }

    [Test]
    public async Task A_page_with_no_recipe_changes_nothing()
    {
        var soup = BrokenSoup();
        var core = With(NoRecipePage, soup);

        var error = await TestData.Caught<RuleViolationException>(() => core.RecipeImportManager().ReimportAsync(soup.Id, default));

        await Assert.That(error?.Message).Contains("ChefBot couldn't find a recipe on that page");
        await Assert.That(core.Recipes.Rows.Single().Ingredients.Count).IsEqualTo(1);
        await Assert.That(core.Messages.Commits).IsEqualTo(0);
    }

    [Test]
    public async Task A_page_that_is_gone_fails_as_a_download_and_changes_nothing()
    {
        var core = new TestCore();
        var soup = BrokenSoup();
        core.Recipes.Rows.Add(soup);

        var failure = await TestData.Caught<RecipeSourceException>(() => core.RecipeImportManager().ReimportAsync(soup.Id, default));

        await Assert.That(failure).IsNotNull();
        await Assert.That(core.Recipes.Rows.Single().Ingredients.Count).IsEqualTo(1);
        await Assert.That(core.Messages.Commits).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_with_no_web_page_is_refused()
    {
        var core = new TestCore();
        var toast = TestData.NewRecipe("Toast", RecipeCourse.Breakfast, false, "1 slice bread");
        core.Recipes.Rows.Add(toast);

        var error = await TestData.Caught<RuleViolationException>(() => core.RecipeImportManager().ReimportAsync(toast.Id, default));

        await Assert.That(error?.Message).IsEqualTo(
            "Toast has no web page to import it again from. Add the page's address in the recipe form, then try again.");
        await Assert.That(core.Web.Requested.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_name_another_recipe_has_is_refused_and_nothing_changes()
    {
        var soup = BrokenSoup();
        soup.Name = "Red Soup";
        var other = TestData.NewRecipe("Tomato Soup", RecipeCourse.Main, false, "1 can tomatoes");
        var core = With(SoupPage, soup, other);

        var error = await TestData.Caught<ConflictException>(() => core.RecipeImportManager().ReimportAsync(soup.Id, default));

        await Assert.That(error?.Message).Contains("another of your recipes is called");
        await Assert.That(core.Recipes.Rows.Single(recipe => recipe.Id == soup.Id).Name).IsEqualTo("Red Soup");
        await Assert.That(core.Messages.Commits).IsEqualTo(0);
    }

    [Test]
    public async Task An_archived_recipe_is_not_found()
    {
        var soup = BrokenSoup();
        soup.IsArchived = true;
        var core = With(SoupPage, soup);

        var error = await TestData.Caught<NotFoundException>(() => core.RecipeImportManager().ReimportAsync(soup.Id, default));

        await Assert.That(error).IsNotNull();
        await Assert.That(core.Web.Requested.Count).IsEqualTo(0);
    }

    [Test]
    public async Task The_pages_notes_never_replace_the_households_and_fill_them_in_only_when_there_are_none()
    {
        var page = SoupPage.Replace("\"description\": \"A bright soup.\",", "\"description\": \"A bright soup.\", \"notes\": \"Freezes well.\",", StringComparison.Ordinal);
        var soup = BrokenSoup();
        var bare = BrokenSoup();
        bare.Name = "Plain Soup";
        bare.Notes = null;
        bare.SourceUrl = "https://blog.example/recipes/plain-soup";
        var core = With(page, soup, bare);
        core.Web.Pages[bare.SourceUrl] = page.Replace("Tomato Soup", "Plain Soup", StringComparison.Ordinal);

        await core.RecipeImportManager().ReimportAsync(soup.Id, default);
        await core.RecipeImportManager().ReimportAsync(bare.Id, default);

        await Assert.That(core.Recipes.Rows.Single(recipe => recipe.Id == soup.Id).Notes).IsEqualTo("Less salt for Sam.");
        await Assert.That(core.Recipes.Rows.Single(recipe => recipe.Id == bare.Id).Notes).IsEqualTo("Freezes well.");
    }

    [Test]
    public async Task A_page_another_recipe_came_from_is_refused_and_nothing_changes()
    {
        var soup = BrokenSoup();
        var other = TestData.NewRecipe("Red Soup", RecipeCourse.Main, false, "1 can tomatoes");
        other.SourceUrl = "https://www.blog.example/recipes/soup/";
        var core = With(SoupPage, soup, other);

        var error = await TestData.Caught<ConflictException>(() => core.RecipeImportManager().ReimportAsync(soup.Id, default));

        await Assert.That(error?.Message).IsEqualTo(
            "That page is already in your recipes as Red Soup, so nothing changed. Change the source link of that one, then import this again.");
        await Assert.That(core.Recipes.Rows.Single(recipe => recipe.Id == soup.Id).Ingredients.Count).IsEqualTo(1);
        await Assert.That(core.Messages.Commits).IsEqualTo(0);
    }
}
