using System.Text;
using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Recipes.Engines;
using ChefBot.Recipes.Extensions;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests.Recipes;

/// <summary>Recipes whose ingredients and steps come in parts, such as a cookie dough and its glaze.</summary>
public class RecipeSectionTests
{
    private static readonly RecipeDraft Cookies = new(
        "Candy Cane Cookies",
        RecipeCourse.Sweet,
        ["Cookies:", "1 cup all-purpose flour", "1/4 tsp. peppermint extract", "", "Glaze and assembly:", "3 cups powdered sugar", "1/4 tsp. peppermint extract"],
        Servings: 16,
        Instructions: ["Cookies:", "Mix the flour and peppermint.", "Bake 14 minutes.", "Glaze and assembly:", "Stir the sugar and peppermint.", "Glaze the cookies."]);

    /// <summary>Each ingredient's section, in order, "-" for none.</summary>
    private static string Sections(RecipeResponse recipe) => string.Join(" | ", recipe.IngredientDetails.Select(line => line.Section ?? "-"));

    [Test]
    [Arguments("Glaze:", "Glaze")]
    [Arguments("  For the dressing:  ", "For the dressing")]
    [Arguments("GLAZE AND ASSEMBLY:", "GLAZE AND ASSEMBLY")]
    public async Task A_short_line_ending_in_a_colon_heads_a_section(string line, string heading)
    {
        await Assert.That(line.SectionHeading()).IsEqualTo(heading);
    }

    [Test]
    [Arguments("2 cups flour")]
    [Arguments("1 tbsp:")]
    [Arguments("Garnish: chopped parsley")]
    [Arguments("salt")]
    [Arguments(":")]
    [Arguments("Step 1:")]
    [Arguments("Note: this one is long enough that it is surely a sentence and not the heading of a part:")]
    public async Task Other_lines_are_ingredients(string line)
    {
        await Assert.That(line.SectionHeading()).IsNull();
    }

    [Test]
    public async Task Headings_put_the_lines_after_them_in_their_section_and_are_not_ingredients()
    {
        var cookies = await new TestCore().RecipeManager().CreateAsync(Cookies, default);

        await Assert.That(cookies.Ingredients).IsEquivalentTo([
            "1 cup all-purpose flour", "1/4 tsp. peppermint extract", "3 cups powdered sugar", "1/4 tsp. peppermint extract",
        ]);
        await Assert.That(Sections(cookies)).IsEqualTo("Cookies | Cookies | Glaze and assembly | Glaze and assembly");
    }

    [Test]
    public async Task Lines_before_the_first_heading_have_no_section()
    {
        var lines = TestData.Transformation.FromLines(["1 cup flour", "Glaze:", "1 cup sugar"]);

        await Assert.That(string.Join(" | ", lines.Select(line => line.Section ?? "-"))).IsEqualTo("- | Glaze");
        await Assert.That(lines.Select(line => line.Position)).IsEquivalentTo([0, 1]);
    }

    [Test]
    public async Task A_recipe_of_only_headings_has_no_ingredients_and_is_refused()
    {
        var recipes = new TestCore().RecipeManager();

        var refused = await Assert.ThrowsAsync<RuleViolationException>(() =>
            recipes.CreateAsync(Cookies with { Ingredients = ["Cookies:", "Glaze:"] }, default));

        await Assert.That(refused!.Message).IsEqualTo("A recipe needs at least one ingredient.");
    }

    [Test]
    public async Task Written_out_again_the_lines_keep_their_headings_so_an_edit_keeps_the_sections()
    {
        var core = new TestCore();
        var saved = await core.RecipeManager().CreateAsync(Cookies, default);
        var recipe = core.Recipes.Rows.Single();

        await Assert.That(recipe.ToRecipeText().Ingredients).IsEquivalentTo([
            "Cookies:", "1 cup all-purpose flour", "1/4 tsp. peppermint extract",
            "Glaze and assembly:", "3 cups powdered sugar", "1/4 tsp. peppermint extract",
        ]);

        var edited = await core.RecipeManager().UpdateAsync(saved.Id, Cookies with { Ingredients = recipe.ToRecipeText().Ingredients }, default);
        await Assert.That(Sections(edited)).IsEqualTo("Cookies | Cookies | Glaze and assembly | Glaze and assembly");
    }

    [Test]
    public async Task Bon_appetit_headings_are_read_from_the_page_and_put_before_their_first_ingredient()
    {
        const string url = "https://www.bonappetit.com/recipe/bas-best-carrot-cake";
        var address = new Uri(url);
        var page = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Pages", "bonappetit-carrot-cake.html"));
        var reader = TestData.Transformation.PageReader(address);

        var cake = TestData.Transformation.ReadPage(reader, address, new WebPage(address, page));

        await Assert.That(reader.Name).IsEqualTo("Bon Appétit");
        await Assert.That(cake.Ingredients.Count).IsEqualTo(26);
        await Assert.That(cake.Ingredients[0]).IsEqualTo("Cake:");
        await Assert.That(cake.Ingredients[1]).IsEqualTo("Nonstick vegetable oil spray");
        await Assert.That(cake.Ingredients[19]).IsEqualTo("Cream cheese frosting and assembly:");
        await Assert.That(cake.Ingredients[20]).IsEqualTo("12 oz. cream cheese, room temperature");
        await Assert.That(cake.Instructions![0]).IsEqualTo("Cake:");
        await Assert.That(cake.Instructions).Contains("Cream cheese frosting and assembly:");
    }

    [Test]
    public async Task A_bon_appetit_page_whose_list_does_not_line_up_keeps_the_schema_org_ingredients()
    {
        const string json = """
            { "@context": "https://schema.org", "@type": "Recipe", "name": "Toast",
              "recipeIngredient": ["1 slice bread", "1 Tbsp. butter"] }
            """;
        var html = $"""
            <html><head><script type="application/ld+json">{json}</script></head><body>
            <div data-testid="IngredientList"><h2>Ingredients</h2><div><h3>Toast</h3><p>1</p><div>slice bread</div></div></div>
            </body></html>
            """;
        var address = new Uri("https://www.bonappetit.com/recipe/toast");

        var toast = TestData.Transformation.ReadPage(TestData.Transformation.PageReader(address), address, new WebPage(address, html));

        await Assert.That(toast.Ingredients).IsEquivalentTo(["1 slice bread", "1 Tbsp. butter"]);
    }

    [Test]
    public async Task Headings_a_site_writes_among_its_schema_org_ingredients_become_sections()
    {
        const string json = """
            { "@context": "https://schema.org", "@type": "Recipe", "name": "Lemon Cake",
              "recipeIngredient": ["For the cake:", "2 cups flour", "For the glaze:", "1 cup powdered sugar"] }
            """;
        var html = $"""<html><head><script type="application/ld+json">{json}</script></head><body></body></html>""";
        var core = new TestCore();
        core.Web.Pages["https://blog.example/lemon-cake"] = html;

        var imported = await core.RecipeImportManager().ImportFromWebAsync(new WebRecipeRequest("https://blog.example/lemon-cake"), default);
        var cake = await core.RecipeManager().GetAsync(imported.Recipe.Id, default);

        await Assert.That(Sections(cake)).IsEqualTo("For the cake | For the glaze");
    }

    [Test]
    public async Task Exports_write_each_heading_before_its_lines()
    {
        var core = new TestCore();
        var saved = await core.RecipeManager().CreateAsync(Cookies, default);

        var text = Encoding.UTF8.GetString((await core.RecipeManager().ExportAsync(saved.Id, RecipeExportFormat.Text, default)).Data);
        var markdown = Encoding.UTF8.GetString((await core.RecipeManager().ExportAsync(saved.Id, RecipeExportFormat.Markdown, default)).Data);
        var json = Encoding.UTF8.GetString((await core.RecipeManager().ExportAsync(saved.Id, RecipeExportFormat.Json, default)).Data);

        await Assert.That(text).Contains("Ingredients\nCookies:\n- 1 cup all-purpose flour\n- 1/4 tsp. peppermint extract\nGlaze and assembly:\n- 3 cups");
        await Assert.That(markdown).Contains("## Ingredients\n\n**Cookies**\n\n- 1 cup all-purpose flour\n- 1/4 tsp. peppermint extract\n\n**Glaze and assembly**\n\n- 3 cups");
        await Assert.That(json).Contains("\"Glaze and assembly:\"");
        var reread = TestData.Transformation.ReadFile("cookies.json", json).Recipes.Single();
        await Assert.That(reread.Ingredients[0]).IsEqualTo("Cookies:");
        await Assert.That(text).Contains("Steps\nCookies:\n1. Mix the flour and peppermint.\n2. Bake 14 minutes.\nGlaze and assembly:\n3. Stir");
        await Assert.That(markdown).Contains("## Steps\n\n**Cookies**\n\n1. Mix the flour and peppermint.\n2. Bake 14 minutes.\n\n**Glaze and assembly**\n\n3. Stir");
        await Assert.That(json).Contains("\"name\": \"Glaze and assembly\"");
        await Assert.That(reread.Instructions!).IsEquivalentTo(Cookies.Instructions!);
    }

    [Test]
    public async Task Step_headings_give_the_steps_after_them_their_section_and_are_not_steps()
    {
        var cookies = await new TestCore().RecipeManager().CreateAsync(Cookies, default);

        await Assert.That(cookies.Instructions).IsEquivalentTo([
            "Mix the flour and peppermint.", "Bake 14 minutes.", "Stir the sugar and peppermint.", "Glaze the cookies.",
        ]);
        await Assert.That(string.Join(" | ", cookies.StepDetails.Select(step => step.Section ?? "-")))
            .IsEqualTo("Cookies | Cookies | Glaze and assembly | Glaze and assembly");
        await Assert.That(cookies.StepDetails[1].Timers.Single().Seconds).IsEqualTo(14 * 60);
    }

    [Test]
    public async Task Step_headings_are_kept_when_the_recipe_is_written_out_again()
    {
        var core = new TestCore();
        await core.RecipeManager().CreateAsync(Cookies, default);

        await Assert.That(core.Recipes.Rows.Single().ToRecipeText().Instructions!).IsEquivalentTo(Cookies.Instructions!);
    }

    [Test]
    public async Task Step_headings_do_not_count_as_steps_when_judging_whether_steps_are_thin()
    {
        var recipe = TestData.NewRecipe("Cookies", RecipeCourse.Sweet, false, "1 cup flour");
        // One step of 30 words is thin; counted as two lines, the heading would hide that.
        recipe.Instructions = ["Cookies:", string.Join(' ', Enumerable.Repeat("Mix", 30))];

        await Assert.That(new RecipeHealthEngine().Issues(recipe)).Contains(RecipeIssue.ThinSteps);
    }

    [Test]
    public async Task An_amount_suggested_for_an_ingredient_lands_on_that_line_past_the_headings()
    {
        var recipe = TestData.NewRecipe("Cookies", RecipeCourse.Sweet, false, "Cookies:", "1 cup flour", "Glaze:", "powdered sugar");
        var change = new SuggestedChange(1, RecipeField.IngredientAmount, ["powdered sugar"], ["3 cups powdered sugar"], 1);

        var text = new RecipeHealthEngine().Apply(recipe.ToRecipeText(), [change]);

        await Assert.That(text.Ingredients).IsEquivalentTo(["Cookies:", "1 cup flour", "Glaze:", "3 cups powdered sugar"]);
    }

    [Test]
    public async Task One_heading_over_every_line_says_nothing_and_is_left_out()
    {
        const string json = """
            { "@context": "https://schema.org", "@type": "Recipe", "name": "Toast",
              "recipeIngredient": ["Toast:", "1 slice bread"],
              "recipeInstructions": [{ "@type": "HowToSection", "name": "Directions", "itemListElement": [
                { "@type": "HowToStep", "text": "Toast the bread." }, { "@type": "HowToStep", "text": "Butter it." } ] }] }
            """;
        var html = $"""<html><head><script type="application/ld+json">{json}</script></head><body></body></html>""";
        var core = new TestCore();
        core.Web.Pages["https://blog.example/toast"] = html;

        var toast = (await core.RecipeImportManager().ImportFromWebAsync(new WebRecipeRequest("https://blog.example/toast"), default)).Recipe;

        await Assert.That(Sections(toast)).IsEqualTo("-");
        await Assert.That(string.Join(" | ", toast.StepDetails.Select(step => step.Section ?? "-"))).IsEqualTo("- | -");
        await Assert.That(core.Recipes.Rows.Single().Instructions).IsEquivalentTo(["Toast the bread.", "Butter it."]);
    }

    [Test]
    public async Task A_heading_partway_down_is_kept_though_it_is_the_only_one()
    {
        var lines = TestData.Transformation.FromLines(["1 cup flour", "Glaze:", "1 cup sugar"]);

        await Assert.That(lines[1].Section).IsEqualTo("Glaze");
    }

    [Test]
    public async Task An_amount_suggested_for_a_recipe_saved_with_a_heading_as_an_ingredient_lands_on_its_line()
    {
        // Saved before sections were kept: "For the glaze:" is an ingredient row, with no section.
        var recipe = TestData.NewRecipe("Cookies", RecipeCourse.Sweet, false, "1 cup flour", "powdered sugar");
        recipe.Ingredients.Insert(1, new RecipeIngredient { Text = "For the glaze:", DisplayName = "For the glaze" });
        for (var position = 0; position < recipe.Ingredients.Count; position++) recipe.Ingredients[position].Position = position;
        var health = new RecipeHealthEngine();

        var line = health.LinesWithoutAmounts(recipe).Single();
        var text = health.Apply(recipe.ToRecipeText(), [new SuggestedChange(1, RecipeField.IngredientAmount, ["powdered sugar"], ["3 cups powdered sugar"], line)]);

        await Assert.That(line).IsEqualTo(1);
        await Assert.That(text.Ingredients).IsEquivalentTo(["1 cup flour", "For the glaze:", "3 cups powdered sugar"]);
    }

    [Test]
    public async Task Steps_in_sections_are_never_offered_to_be_replaced_by_a_model()
    {
        var recipe = TestData.NewRecipe("Cookies", RecipeCourse.Sweet, false, "1 cup flour");
        recipe.Instructions = ["Cookies:", "Mix.", "Glaze:", "Glaze."];
        const string answer = """{ "instructions": ["Mix the flour well.", "Bake 12 minutes.", "Glaze them."] }""";
        var health = new RecipeHealthEngine();

        await Assert.That(health.Gaps(recipe)).DoesNotContain("clear steps (they are short or missing)");
        await Assert.That(health.Changes(recipe, answer).Any(change => change.Field == RecipeField.Instructions)).IsFalse();
    }
}
