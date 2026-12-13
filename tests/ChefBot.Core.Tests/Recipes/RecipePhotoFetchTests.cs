using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests.Recipes;

/// <summary>Reading a recipe's web page again for the photo it is missing.</summary>
public class RecipePhotoFetchTests
{
    private const string SoupUrl = "https://blog.example/recipes/soup";

    private const string SoupPage = """
        <!doctype html><html><head><script type="application/ld+json">
        { "@context": "https://schema.org", "@type": "Recipe", "name": "Tomato Soup From The Page",
          "image": ["/img/soup.jpg", "https://cdn.example/soup-wide.jpg"],
          "recipeIngredient": ["9 lb tomatoes"], "recipeInstructions": ["Something else entirely."] }
        </script></head></html>
        """;

    private const string NoPhotoPage = """
        <!doctype html><html><head><script type="application/ld+json">
        { "@context": "https://schema.org", "@type": "Recipe", "name": "Tomato Soup", "recipeIngredient": ["2 lb tomatoes"] }
        </script></head></html>
        """;

    private static Recipe Soup()
    {
        var recipe = TestData.NewRecipe("Tomato Soup", RecipeCourse.Main, false, "2 lb tomatoes");
        recipe.SourceUrl = SoupUrl;
        recipe.Instructions = ["Roast the tomatoes."];
        return recipe;
    }

    [Test]
    public async Task Queues_a_page_read_for_each_recipe_with_no_photo_and_a_web_address()
    {
        var core = new TestCore();
        var soup = Soup();
        var waiting = Soup();
        waiting.Images = [new RecipeImage { SourceUrl = "https://blog.example/img/old.jpg" }];
        var withPhoto = Soup();
        withPhoto.Images = [new RecipeImage { ContentType = "image/jpeg" }];
        var typedIn = TestData.NewRecipe("Toast", RecipeCourse.Breakfast, false, "1 slice bread");
        var archived = Soup();
        archived.IsArchived = true;
        core.Recipes.Rows.AddRange([soup, waiting, withPhoto, typedIn, archived]);

        var result = await core.RecipeImportManager().FetchMissingPhotosAsync(null, default);

        await Assert.That(result.Queued).IsEqualTo(2);
        await Assert.That(core.Messages.Published.OfType<FetchRecipePhoto>().Select(command => command.RecipeId))
            .IsEquivalentTo([soup.Id, waiting.Id]);
        await Assert.That(core.Messages.Commits).IsEqualTo(1);
    }

    [Test]
    public async Task Only_a_cookbooks_recipes_are_queued_when_one_is_chosen()
    {
        var core = new TestCore();
        var cookbook = new Cookbook { Name = "Soups" };
        core.Cookbooks.Rows.Add(cookbook);
        var inside = Soup();
        inside.CookbookIds = [cookbook.Id];
        core.Recipes.Rows.AddRange([inside, Soup()]);

        var result = await core.RecipeImportManager().FetchMissingPhotosAsync(cookbook.Id, default);
        var missing = await TestData.Caught<NotFoundException>(() => core.RecipeImportManager().FetchMissingPhotosAsync(Guid.NewGuid(), default));

        await Assert.That(result.Queued).IsEqualTo(1);
        await Assert.That(core.Messages.Published.OfType<FetchRecipePhoto>().Single().RecipeId).IsEqualTo(inside.Id);
        await Assert.That(missing).IsNotNull();
    }

    [Test]
    public async Task Reading_the_page_again_queues_its_photo_and_changes_nothing_else()
    {
        var core = new TestCore();
        core.Web.Pages[SoupUrl] = SoupPage;
        var soup = Soup();
        soup.Images = [new RecipeImage { SourceUrl = "https://blog.example/img/old.jpg" }];
        core.Recipes.Rows.Add(soup);

        var problem = await core.RecipeImportManager().FetchPhotoAsync(new FetchRecipePhoto(soup.Id), default);

        var saved = core.Recipes.Rows.Single();
        await Assert.That(problem).IsNull();
        await Assert.That(saved.Name).IsEqualTo("Tomato Soup");
        await Assert.That(string.Join(", ", saved.Instructions)).IsEqualTo("Roast the tomatoes.");
        await Assert.That(saved.Ingredients.Count).IsEqualTo(1);
        await Assert.That(string.Join(", ", saved.Images.Select(image => image.SourceUrl))).IsEqualTo("https://blog.example/img/soup.jpg");
        var fetch = core.Messages.Published.OfType<FetchRecipeImages>().Single();
        await Assert.That(fetch.RecipeId).IsEqualTo(soup.Id);
        await Assert.That(fetch.Alternates!["https://blog.example/img/soup.jpg"]).IsEquivalentTo(["https://cdn.example/soup-wide.jpg"]);
    }

    [Test]
    public async Task A_recipe_that_has_a_photo_by_now_is_left_alone()
    {
        var core = new TestCore();
        core.Web.Pages[SoupUrl] = SoupPage;
        var soup = Soup();
        soup.Images = [new RecipeImage { ContentType = "image/jpeg" }];
        core.Recipes.Rows.Add(soup);

        var problem = await core.RecipeImportManager().FetchPhotoAsync(new FetchRecipePhoto(soup.Id), default);

        await Assert.That(problem).IsNull();
        await Assert.That(core.Web.Requested.Count).IsEqualTo(0);
        await Assert.That(core.Messages.Published.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_page_with_no_photo_says_so()
    {
        var core = new TestCore();
        core.Web.Pages[SoupUrl] = NoPhotoPage;
        var soup = Soup();
        core.Recipes.Rows.Add(soup);

        var problem = await core.RecipeImportManager().FetchPhotoAsync(new FetchRecipePhoto(soup.Id), default);

        await Assert.That(problem).IsEqualTo($"{SoupUrl} has no photo of Tomato Soup.");
        await Assert.That(core.Recipes.Rows.Single().Images.Count).IsEqualTo(0);
        await Assert.That(core.Messages.Published.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_page_that_is_gone_fails_as_a_download()
    {
        var core = new TestCore();
        var soup = Soup();
        core.Recipes.Rows.Add(soup);

        var failure = await TestData.Caught<RecipeSourceException>(
            () => core.RecipeImportManager().FetchPhotoAsync(new FetchRecipePhoto(soup.Id), default));

        await Assert.That(failure).IsNotNull();
    }
}
