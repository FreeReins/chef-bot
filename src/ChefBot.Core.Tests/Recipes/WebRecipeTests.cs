using System.Net;
using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Recipes.Engines.Transformation;
using ChefBot.Recipes.Managers;
using ChefBot.ResourceAccess;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests.Recipes;

public class WebRecipeTests
{
    private const string SoupUrl = "https://blog.example/recipes/soup";

    private static readonly TransformationEngine Reader = TestData.Transformation;

    private static string Page(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Pages", name));

    private static string JsonLdPage(string json) => $"""
        <!doctype html><html><head><title>A page</title>
        <script type="application/ld+json">{json}</script>
        </head><body><h1>Something else</h1></body></html>
        """;

    private const string Soup = """
        { "@context": "https://schema.org", "@type": "Recipe", "name": "Tomato &amp; Basil Soup",
          "recipeCategory": "Dinner", "recipeYield": ["4", "4 bowls"], "prepTime": "PT15M",
          "image": ["/img/soup.jpg", "https://cdn.example/soup-wide.jpg"],
          "recipeIngredient": ["2 lb tomatoes", "1 cup <b>fresh</b> basil", "  "],
          "recipeInstructions": [{ "@type": "HowToStep", "text": "Roast the tomatoes." },
                                 { "@type": "HowToStep", "text": "Blend with the basil." }] }
        """;

    private static RecipeText Read(string html, string url = SoupUrl)
    {
        var address = new Uri(url);
        return Reader.ReadPage(Reader.PageReader(address), address, new WebPage(address, html));
    }

    private static (TestCore Core, RecipeImportManager Imports) WithPage(string url, string html)
    {
        var core = new TestCore();
        core.Web.Pages[url] = html;
        return (core, core.RecipeImportManager());
    }

    [Test]
    public async Task Reads_a_json_ld_recipe_from_a_page()
    {
        var soup = Read(JsonLdPage(Soup), SoupUrl + "#comments");

        await Assert.That(soup.Name).IsEqualTo("Tomato & Basil Soup");
        await Assert.That(soup.Ingredients).IsEquivalentTo(["2 lb tomatoes", "1 cup fresh basil"]);
        await Assert.That(soup.Instructions!).IsEquivalentTo(["Roast the tomatoes.", "Blend with the basil."]);
        await Assert.That(soup.Servings).IsEqualTo(4m);
        await Assert.That(soup.YieldText).IsEqualTo("4 bowls");
        await Assert.That(soup.PrepMinutes).IsEqualTo(15);
        await Assert.That(soup.Course).IsEqualTo(RecipeCourse.Main);
        await Assert.That(soup.SourceUrl).IsEqualTo(SoupUrl);
        await Assert.That(soup.ImageUrls!).IsEquivalentTo(["https://blog.example/img/soup.jpg"]);
        await Assert.That(soup.AlternateImageUrls!).IsEquivalentTo(["https://cdn.example/soup-wide.jpg"]);
    }

    [Test]
    public async Task Keeps_a_step_whole_when_its_text_wraps_across_lines()
    {
        var json = """
            { "@context": "https://schema.org", "@type": "Recipe", "name": "Hot Chocolate Cookies",
              "recipeIngredient": ["1 cup flour"],
              "recipeInstructions": [
                { "@type": "HowToStep", "text": "Bake cookies, rotating halfway\nthrough, 10–12 minutes." },
                { "@type": "HowToStep", "text": "Let cool.\nDo Ahead: Cookies can be baked 3 days ahead." }] }
            """;

        var cookies = Read(JsonLdPage(json));

        await Assert.That(cookies.Instructions!).IsEquivalentTo([
            "Bake cookies, rotating halfway through, 10–12 minutes.",
            "Let cool. Do Ahead: Cookies can be baked 3 days ahead.",
        ]);
    }

    [Test]
    public async Task Reads_a_plain_instructions_string_one_step_per_line()
    {
        var json = """
            { "@context": "https://schema.org", "@type": "Recipe", "name": "Toast",
              "recipeIngredient": ["1 slice bread"],
              "recipeInstructions": "Toast the bread.\nButter it." }
            """;

        await Assert.That(Read(JsonLdPage(json)).Instructions!).IsEquivalentTo(["Toast the bread.", "Butter it."]);
    }

    [Test]
    public async Task Joins_a_wrapped_step_in_a_list_of_strings()
    {
        var json = """
            { "@context": "https://schema.org", "@type": "Recipe", "name": "Cookies",
              "recipeIngredient": ["1 cup flour"],
              "recipeInstructions": ["Bake cookies, rotating halfway\nthrough, 10–12 minutes.", "Let cool."] }
            """;

        await Assert.That(Read(JsonLdPage(json)).Instructions!).IsEquivalentTo(["Bake cookies, rotating halfway through, 10–12 minutes.", "Let cool."]);
    }

    [Test]
    public async Task Splits_numbered_steps_a_site_put_in_one_step()
    {
        var json = """
            { "@context": "https://schema.org", "@type": "Recipe", "name": "Cake",
              "recipeIngredient": ["1 cup flour"],
              "recipeInstructions": [{ "@type": "HowToStep", "text": "1. Mix the flour.\n2. Add eggs.\n3. Bake 20 minutes." }] }
            """;

        await Assert.That(Read(JsonLdPage(json)).Instructions!).IsEquivalentTo(["1. Mix the flour.", "2. Add eggs.", "3. Bake 20 minutes."]);
    }

    [Test]
    public async Task Reads_a_step_given_only_by_name_with_the_same_rule()
    {
        var json = """
            { "@context": "https://schema.org", "@type": "Recipe", "name": "Oven",
              "recipeIngredient": ["1 cup flour"],
              "recipeInstructions": [{ "@type": "HowToStep", "name": "Step 1\nPreheat the oven\nto 350°." }] }
            """;

        await Assert.That(Read(JsonLdPage(json)).Instructions!).IsEquivalentTo(["Step 1", "Preheat the oven to 350°."]);
    }

    [Test]
    public async Task Finds_the_recipe_in_a_graph_after_a_broken_script()
    {
        var html = $$"""
            <html><head>
            <script type="application/ld+json">{ not json</script>
            <script type="application/ld+json">{ "@type": "Organization", "name": "A Blog" }</script>
            <script type="application/LD+JSON">{ "@context": "https://schema.org", "@graph": [
              { "@type": "WebPage", "name": "Soup page" },
              {{Soup}} ] }</script>
            </head></html>
            """;

        await Assert.That(Read(html).Name).IsEqualTo("Tomato & Basil Soup");
    }

    [Test]
    public async Task Finds_a_recipe_that_is_a_pages_main_entity()
    {
        var html = JsonLdPage($$"""{ "@type": "WebPage", "name": "Soup page", "mainEntity": {{Soup}} }""");

        await Assert.That(Read(html).Name).IsEqualTo("Tomato & Basil Soup");
    }

    [Test]
    public async Task Reads_a_microdata_recipe_when_there_is_no_json_ld()
    {
        var soup = Read(Page("microdata-recipe.html"), "https://made-up.example/lentil-soup");

        await Assert.That(soup.Name).IsEqualTo("Lentil Soup");
        await Assert.That(soup.Ingredients).IsEquivalentTo(["1 cup red lentils", "2 carrots, diced", "4 cups stock"]);
        await Assert.That(soup.Instructions!.Count).IsEqualTo(2);
        await Assert.That(soup.Description).IsEqualTo("A warming soup & a pantry staple.");
        await Assert.That(soup.Author).IsEqualTo("Sam Cook");
        await Assert.That(soup.Servings).IsEqualTo(6m);
        await Assert.That(soup.PrepMinutes).IsEqualTo(10);
        await Assert.That(soup.CookMinutes).IsEqualTo(40);
        await Assert.That(soup.ImageUrls!.Single()).IsEqualTo("https://made-up.example/photos/lentil-soup.jpg");
    }

    [Test]
    public async Task A_page_without_a_recipe_says_so()
    {
        var error = Assert.Throws<RuleViolationException>(() => Read("<html><body><h1>Ten soups to try</h1></body></html>"));

        await Assert.That(error!.Message).Contains("couldn't find a recipe");
    }

    [Test]
    public async Task A_site_reader_comes_before_the_one_for_any_site()
    {
        var engine = new TransformationEngine(
            TestData.Catalog, [], [new FakeSitePage(TestData.Schema), new SchemaOrgPage(TestData.Schema)]);
        var fussy = new Uri("https://www.fussy.example/soup/");

        var reader = engine.PageReader(fussy);
        var page = JsonLdPage(Soup).Replace("<h1>", "<ul><li class=\"ingredient\">3 lb tomatoes</li></ul><h1>", StringComparison.Ordinal);
        var soup = engine.ReadPage(reader, fussy, new WebPage(reader.PageToFetch(fussy), page));

        await Assert.That(reader.Name).IsEqualTo("Fussy Example");
        await Assert.That(reader.PageToFetch(fussy).AbsoluteUri).IsEqualTo("https://www.fussy.example/soup/print");
        await Assert.That(soup.Ingredients.Single()).IsEqualTo("3 lb tomatoes");
        await Assert.That(soup.SourceUrl).IsEqualTo("https://www.fussy.example/soup/");
        await Assert.That(engine.PageReader(new Uri(SoupUrl)).Name).IsEqualTo("Any site (schema.org)");
    }

    [Test]
    public async Task Importing_a_page_saves_the_recipe_and_asks_for_its_photos()
    {
        var (core, imports) = WithPage(SoupUrl, JsonLdPage(Soup));

        var result = await imports.ImportFromWebAsync(new WebRecipeRequest(" blog.example/recipes/soup "), CancellationToken.None);

        var saved = core.Recipes.Rows.Single();
        await Assert.That(core.Web.Requested.Single().AbsoluteUri).IsEqualTo(SoupUrl);
        await Assert.That(result.ReadWith).IsEqualTo("Any site (schema.org)");
        await Assert.That(result.Recipe.Name).IsEqualTo("Tomato & Basil Soup");
        await Assert.That(saved.SourceUrl).IsEqualTo(SoupUrl);
        await Assert.That(saved.Images.Count).IsEqualTo(1);
        var fetch = core.Messages.Published.OfType<FetchRecipeImages>().Single();
        await Assert.That(fetch.RecipeId).IsEqualTo(saved.Id);
        await Assert.That(fetch.Alternates!["https://blog.example/img/soup.jpg"]).IsEquivalentTo(["https://cdn.example/soup-wide.jpg"]);
        await Assert.That(core.Messages.Commits).IsEqualTo(1);
    }

    [Test]
    public async Task A_page_can_go_into_a_cookbook_named_in_any_case()
    {
        var (core, imports) = WithPage(SoupUrl, JsonLdPage(Soup));
        var weeknight = await core.RecipeManager().CreateCookbookAsync(new CookbookDraft("Weeknight"), default);

        var missing = await TestData.Caught<NotFoundException>(() => imports.ImportFromWebAsync(SoupUrl, "Brunch", default));
        var result = await imports.ImportFromWebAsync(SoupUrl, " weeknight ", default);

        await Assert.That(missing?.Message).IsEqualTo("There is no cookbook called Brunch. The cookbooks are: Weeknight.");
        await Assert.That(core.Recipes.Rows.Single().CookbookIds).IsEquivalentTo([weeknight.Id]);
        await Assert.That(result.Recipe.Name).IsEqualTo("Tomato & Basil Soup");
    }

    [Test]
    public async Task The_same_page_or_name_is_not_imported_twice()
    {
        var (core, imports) = WithPage(SoupUrl, JsonLdPage(Soup));
        core.Web.Pages["https://other.example/soup"] = JsonLdPage(Soup);
        await imports.ImportFromWebAsync(new WebRecipeRequest(SoupUrl), CancellationToken.None);

        var samePage = await TestData.Caught<ConflictException>(() =>
            core.RecipeImportManager().ImportFromWebAsync(new WebRecipeRequest("https://www.blog.example/recipes/soup/"), CancellationToken.None));
        var sameName = await TestData.Caught<ConflictException>(() =>
            core.RecipeImportManager().ImportFromWebAsync(new WebRecipeRequest("https://other.example/soup"), CancellationToken.None));

        await Assert.That(samePage?.Message).Contains("That page is already in your recipes");
        await Assert.That(sameName?.Message).Contains("Tomato & Basil Soup is already in your recipes");
        await Assert.That(core.Recipes.Rows.Count).IsEqualTo(1);
        await Assert.That(core.Web.Requested.Select(page => page.Host)).IsEquivalentTo(["blog.example", "other.example"]);
    }

    [Test]
    [Arguments("")]
    [Arguments("soup")]
    [Arguments("ftp://blog.example/soup")]
    public async Task An_address_that_isnt_a_web_page_is_refused(string url)
    {
        var (core, imports) = WithPage(SoupUrl, JsonLdPage(Soup));

        var error = await TestData.Caught<RuleViolationException>(() => imports.ImportFromWebAsync(new WebRecipeRequest(url), CancellationToken.None));

        await Assert.That(error).IsNotNull();
        await Assert.That(core.Web.Requested.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments("8.8.8.8", true)]
    [Arguments("2606:4700:4700::1111", true)]
    [Arguments("127.0.0.1", false)]
    [Arguments("10.1.2.3", false)]
    [Arguments("172.20.0.1", false)]
    [Arguments("192.168.1.10", false)]
    [Arguments("169.254.169.254", false)]
    [Arguments("100.100.1.1", false)]
    [Arguments("0.0.0.0", false)]
    [Arguments("::1", false)]
    [Arguments("fd00::1", false)]
    [Arguments("fe80::1", false)]
    [Arguments("::ffff:192.168.1.10", false)]
    [Arguments("64:ff9b::808:808", true)]           // NAT64 to 8.8.8.8
    [Arguments("64:ff9b::c0a8:10a", false)]         // NAT64 to 192.168.1.10
    [Arguments("64:ff9b::a9fe:a9fe", false)]        // NAT64 to 169.254.169.254
    [Arguments("64:ff9b:1::808:808", false)]        // NAT64 for local use
    [Arguments("2002:808:808::1", true)]            // 6to4 from 8.8.8.8
    [Arguments("2002:7f00:1::1", false)]            // 6to4 from 127.0.0.1
    [Arguments("2002:a00:1::1", false)]             // 6to4 from 10.0.0.1
    [Arguments("::10.0.0.1", false)]                // IPv4-compatible
    [Arguments("::ffff:0:a00:1", false)]            // IPv4-translated 10.0.0.1
    [Arguments("2001:0:4136:e378::1", false)]       // Teredo
    [Arguments("2001:db8::1", false)]               // documentation
    [Arguments("100::1", false)]                    // discard-only
    [Arguments("2001:4860:4860::8888", true)]       // an ordinary public address under 2001::/16
    public async Task Only_public_internet_addresses_are_downloaded_from(string address, bool isPublic)
    {
        await Assert.That(IPAddress.Parse(address).IsPublic()).IsEqualTo(isPublic);
    }
}
