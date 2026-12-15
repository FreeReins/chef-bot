using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Recipes.Engines;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests.Recipes;

/// <summary>Recipe health: what each recipe is missing, and names and tags to tidy up across the library.</summary>
public class RecipeHealthTests
{
    private static Recipe Complete(string name, params string[] tags)
    {
        var recipe = TestData.NewRecipe(name, RecipeCourse.Main, false, "1 cup quinoa", "2 cups chicken broth", "salt, to taste");
        recipe.Description = "Plain quinoa.";
        recipe.TotalMinutes = 20;
        recipe.Tags = tags.Length == 0 ? ["side"] : [.. tags];
        recipe.Instructions = ["Rinse the quinoa well under cold water until it runs clear.", "Simmer it in the broth with the lid on for eighteen minutes, then rest it off the heat for five minutes before serving."];
        recipe.Images = [new RecipeImage { ContentType = "image/jpeg" }];
        return recipe;
    }

    private static string Issues(Recipe recipe) => string.Join(", ", new RecipeHealthEngine().Issues(recipe));

    [Test]
    public async Task A_complete_recipe_has_no_issues_and_lines_that_need_no_amount_are_not_counted()
    {
        await Assert.That(Issues(Complete("Rice"))).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Ingredients_the_catalog_doesnt_know_are_not_held_against_the_recipe()
    {
        var recipe = Complete("Quinoa Bowl");
        recipe.Ingredients = TestData.Transformation.FromLines(["1 cup quinoa", "1/4 cup tahini", "2 tbsp hoisin sauce"]);

        await Assert.That(Issues(recipe)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task A_bare_recipe_has_every_issue()
    {
        var bare = TestData.NewRecipe("Mystery", RecipeCourse.Main, false, "zorblax fruit");

        await Assert.That(Issues(bare)).IsEqualTo("NoPhoto, NoDescription, NoTimes, NoTags, ThinSteps, MissingAmounts");
    }

    [Test]
    public async Task A_photo_that_was_never_downloaded_is_not_a_photo()
    {
        var recipe = Complete("Rice");
        recipe.Images = [new RecipeImage { SourceUrl = "https://example.com/rice.jpg" }];

        await Assert.That(Issues(recipe)).IsEqualTo("NoPhoto");
    }

    [Test]
    public async Task The_report_counts_recipes_with_no_photo_whose_page_can_be_read_again()
    {
        var core = new TestCore();
        var cookbook = new Cookbook { Name = "Soups" };
        core.Cookbooks.Rows.Add(cookbook);
        var fromWeb = Complete("Soup");
        fromWeb.Images = [];
        fromWeb.SourceUrl = "https://blog.example/soup";
        fromWeb.CookbookIds = [cookbook.Id];
        var waiting = Complete("Stew");
        waiting.Images = [new RecipeImage { SourceUrl = "https://blog.example/stew.jpg" }];
        waiting.SourceUrl = "https://blog.example/stew";
        var typedIn = Complete("Toast");
        typedIn.Images = [];
        var withPhoto = Complete("Rice");
        withPhoto.SourceUrl = "https://blog.example/rice";
        core.Recipes.Rows.AddRange([fromWeb, waiting, typedIn, withPhoto]);

        var library = await core.RecipeManager().GetHealthAsync(null, default);
        var soups = await core.RecipeManager().GetHealthAsync(cookbook.Id, default);

        await Assert.That(library.Checks[0].Recipes.Count).IsEqualTo(3);
        await Assert.That(library.PhotosToFetch).IsEqualTo(2);
        await Assert.That(soups.PhotosToFetch).IsEqualTo(1);
    }

    [Test]
    public async Task The_report_lists_each_check_duplicates_and_rare_tags_leaving_archived_recipes_out()
    {
        var core = new TestCore();
        var rice = Complete("Rice", "side", "weeknight");
        var chili = Complete("Chili", "weeknight", "Spicy");
        var chiliAgain = Complete("chili!", "weeknight");
        chiliAgain.Description = null;
        var archived = TestData.NewRecipe("Old Chili", RecipeCourse.Main, false, "zorblax fruit");
        archived.IsArchived = true;
        archived.Tags = ["spicy"];
        core.Recipes.Rows.AddRange([rice, chili, chiliAgain, archived]);

        var health = await core.RecipeManager().GetHealthAsync(null, default);

        await Assert.That(health.Recipes).IsEqualTo(3);
        await Assert.That(health.Complete).IsEqualTo(2);
        await Assert.That(string.Join(", ", health.Checks.Select(check => $"{check.Issue} {check.Recipes.Count}")))
            .IsEqualTo("NoPhoto 0, NoDescription 1, NoTimes 0, NoTags 0, ThinSteps 0, MissingAmounts 0");
        await Assert.That(health.Checks[1].Recipes.Single().Name).IsEqualTo("chili!");
        await Assert.That(string.Join(" | ", health.Duplicates.Select(group => string.Join(", ", group.Recipes.Select(recipe => recipe.Name)))))
            .IsEqualTo("Chili, chili!");
        await Assert.That(string.Join(", ", health.RareTags.Select(rare => $"{rare.Tag} on {rare.Recipe.Name}"))).IsEqualTo("side on Rice, Spicy on Chili");
    }

    [Test]
    public async Task Removing_a_rare_tag_takes_it_off_the_recipe_and_out_of_the_report()
    {
        var core = new TestCore();
        var rice = Complete("Rice", "side", "Veggie", "weeknight");
        var chili = Complete("Chili", "weeknight");
        core.Recipes.Rows.AddRange([rice, chili]);
        var manager = core.RecipeManager();

        var response = await manager.RemoveTagAsync(rice.Id, " veggie ", default);
        var health = await manager.GetHealthAsync(null, default);

        await Assert.That(string.Join(", ", response.Tags)).IsEqualTo("side, weeknight");
        await Assert.That(string.Join(", ", health.RareTags.Select(rare => rare.Tag))).IsEqualTo("side");
        await Assert.That(core.Messages.Published.OfType<RecipeChanged>().Count()).IsEqualTo(1);
    }

    [Test]
    public async Task Removing_a_tag_the_recipe_doesnt_have_changes_nothing()
    {
        var core = new TestCore();
        var rice = Complete("Rice", "side");
        var updatedAt = rice.UpdatedAt;
        core.Recipes.Rows.Add(rice);

        var response = await core.RecipeManager().RemoveTagAsync(rice.Id, "veggie", default);

        await Assert.That(string.Join(", ", response.Tags)).IsEqualTo("side");
        await Assert.That(rice.UpdatedAt).IsEqualTo(updatedAt);
        await Assert.That(core.Messages.Published.OfType<RecipeChanged>().Any()).IsFalse();
    }

    [Test]
    public async Task Removing_a_tag_needs_a_tag()
    {
        var core = new TestCore();
        var rice = Complete("Rice", "side");
        core.Recipes.Rows.Add(rice);

        await Assert.That(async () => await core.RecipeManager().RemoveTagAsync(rice.Id, " ", default)).Throws<RuleViolationException>();
        await Assert.That(string.Join(", ", rice.Tags)).IsEqualTo("side");
    }

    [Test]
    public async Task A_recipe_in_full_says_what_it_is_missing()
    {
        var core = new TestCore();
        var recipe = Complete("Rice");
        recipe.Tags = [];
        core.Recipes.Rows.Add(recipe);

        var response = await core.RecipeManager().GetAsync(recipe.Id, default);

        await Assert.That(string.Join(", ", response.Issues!)).IsEqualTo("NoTags");
    }
}
