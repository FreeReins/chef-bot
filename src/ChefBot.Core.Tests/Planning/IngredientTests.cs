using ChefBot.Contracts.Messages;
using ChefBot.Recipes.Engines.Transformation;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Core.Tests.Planning;

public class IngredientTests
{
    [Test]
    public async Task Every_ingredient_in_the_catalog_has_a_part_of_the_store()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "config", "ingredients.json");
        var catalog = IngredientCatalog.FromJson(File.ReadAllText(file));

        var unplaced = catalog.Entries.Where(entry => entry.Area == StoreArea.Other).Select(entry => entry.Name).ToList();

        await Assert.That(catalog.Entries.Count).IsGreaterThan(100);
        await Assert.That(unplaced).IsEmpty();
        await Assert.That(catalog.Get("canned tomatoes")?.Area).IsEqualTo(StoreArea.CannedAndDry);
        await Assert.That(catalog.Get("carrot")?.Area).IsEqualTo(StoreArea.Produce);
    }

    [Test]
    public async Task The_shipped_catalog_never_buys_water_and_buys_rice_and_butter_by_amount()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "config", "ingredients.json");
        var catalog = IngredientCatalog.FromJson(File.ReadAllText(file));

        await Assert.That(catalog.Get("water")?.NeverBought).IsTrue();
        await Assert.That(catalog.Get("salt")?.PantryStaple).IsTrue();
        await Assert.That(catalog.Get("rice")?.PantryStaple).IsFalse();
        await Assert.That(catalog.Get("butter")?.PantryStaple).IsFalse();
    }

    [Test]
    public async Task A_catalog_without_the_never_bought_flag_still_never_buys_water()
    {
        var older = CoreRegistration.LoadIngredientCatalog("{\"ingredients\": [{\"name\": \"water\", \"pantryStaple\": true}]}");
        var flagged = CoreRegistration.LoadIngredientCatalog(
            "{\"ingredients\": [{\"name\": \"water\"}, {\"name\": \"tap water\", \"neverBought\": true}]}");

        await Assert.That(older.Get("water")?.NeverBought).IsTrue();
        await Assert.That(flagged.Get("water")?.NeverBought).IsFalse();
        await Assert.That(flagged.Get("tap water")?.NeverBought).IsTrue();
    }

    [Test]
    public async Task The_catalog_keeps_varieties_apart_and_forms_together()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "config", "ingredients.json");
        var catalog = IngredientCatalog.FromJson(File.ReadAllText(file));

        var shallot = catalog.Identify("2 shallots, minced");
        var juice = catalog.Identify("lemon juice");

        await Assert.That(shallot.Key).IsEqualTo("shallot");
        await Assert.That(shallot.DisplayName).IsEqualTo("shallot");
        await Assert.That(shallot.OrInstead()).IsEqualTo("onion");
        await Assert.That(catalog.Identify("cherry tomatoes").Key).IsEqualTo("cherry tomato");
        await Assert.That(juice.Key).IsEqualTo("lemon");
        await Assert.That(juice.OrInstead() is null).IsTrue();
        await Assert.That(catalog.Get("lemon")?.Each).IsEqualTo(new CatalogSize(3m, "tbsp"));
        await Assert.That(catalog.Identify("Zest of 1 medium orange").Key).IsEqualTo("orange");
        await Assert.That(catalog.Identify("2 cups orange juice").Key).IsNotEqualTo("orange");
        await Assert.That(catalog.Get("orange")?.Each).IsEqualTo(new CatalogSize(5m, "tbsp"));
        await Assert.That(catalog.Get("garlic")?.Each?.CountUnit).IsEqualTo("clove");
    }

    [Test]
    public async Task Recognizes_aliases_and_plurals()
    {
        await Assert.That(TestData.Catalog.Find("Scallions, thinly sliced")?.Name).IsEqualTo("green onion");
        await Assert.That(TestData.Catalog.Find("3 carrots")?.Name).IsEqualTo("carrot");
        await Assert.That(TestData.Catalog.Find("diced tomatoes")?.Name).IsEqualTo("canned tomatoes");
    }

    [Test]
    public async Task Processed_food_is_not_the_fresh_ingredient()
    {
        await Assert.That(TestData.Catalog.Find("sun-dried tomatoes") is null).IsTrue();
        await Assert.That(TestData.Catalog.Find("tomato juice") is null).IsTrue();
        await Assert.That(TestData.Catalog.Find("chicken broth")?.Name).IsEqualTo("chicken broth");
        await Assert.That(TestData.Catalog.Find("beef stock") is null).IsTrue();
    }

    [Test]
    public async Task Proteins_keep_their_exact_cut_but_match_the_catalog()
    {
        var thigh = TestData.Catalog.Identify("chicken thigh");

        await Assert.That(thigh.Key).IsEqualTo("chicken thigh");
        await Assert.That(thigh.CatalogName).IsEqualTo("chicken");
        await Assert.That(thigh.MatchName()).IsEqualTo("chicken");
    }

    [Test]
    public async Task Different_wordings_of_one_cut_share_a_key()
    {
        var keys = new[] { "chicken breasts", "boneless skinless chicken breasts", "large chicken breast" }
            .Select(text => TestData.Catalog.Identify(text))
            .ToList();

        await Assert.That(keys.Select(identity => identity.Key).Distinct()).IsEquivalentTo(["chicken breast"]);
        await Assert.That(keys[1].DisplayName).IsEqualTo("chicken breast");
        await Assert.That(TestData.Catalog.Identify("cod fillets").Key).IsEqualTo("cod");
        await Assert.That(TestData.Catalog.Identify("chicken").Key).IsEqualTo("chicken");
    }

    [Test]
    public async Task Specific_names_prefer_the_alias_over_the_general_name()
    {
        var squash = TestData.Catalog.Identify("1 butternut squash");

        await Assert.That(squash.Key).IsEqualTo("butternut squash");
        await Assert.That(squash.CatalogName).IsEqualTo("winter squash");
    }

    [Test]
    public async Task Ordinary_ingredients_share_one_key()
    {
        var scallion = TestData.Catalog.Identify("scallions");

        await Assert.That(scallion.Key).IsEqualTo("green onion");
        await Assert.That(scallion.DisplayName).IsEqualTo("green onion");
    }

    [Test]
    public async Task Unknown_ingredients_are_kept_as_typed()
    {
        var saffron = TestData.Catalog.Identify("Saffron threads");

        await Assert.That(saffron.Key).IsEqualTo("saffron threads");
        await Assert.That(saffron.CatalogName is null).IsTrue();
        await Assert.That(saffron.DisplayName).IsEqualTo("Saffron threads");
    }

    [Test]
    public async Task Parses_amount_unit_and_name()
    {
        var rice = "1 1/2 cups brown rice".ParseIngredientLine();
        var chicken = "2 lbs of chicken thighs".ParseIngredientLine();
        var carrots = "3 carrots".ParseIngredientLine();

        await Assert.That(rice.Quantity == 1.5m).IsTrue();
        await Assert.That(rice.Unit).IsEqualTo("cup");
        await Assert.That(rice.Name).IsEqualTo("brown rice");
        await Assert.That(chicken.Quantity == 2m).IsTrue();
        await Assert.That(chicken.Unit).IsEqualTo("lb");
        await Assert.That(chicken.Name).IsEqualTo("chicken thighs");
        await Assert.That(carrots.Quantity == 3m).IsTrue();
        await Assert.That(carrots.Unit).IsEqualTo(string.Empty);
        await Assert.That(carrots.Name).IsEqualTo("carrots");
    }

    [Test]
    [Arguments("2 ½ cups half and half", 2.5, "cup", "half and half")]
    [Arguments("1½ lb chicken breast", 1.5, "lb", "chicken breast")]
    [Arguments("1⁄2 pound ground beef", 0.5, "lb", "ground beef")]
    [Arguments("▢ 1/2 pound bacon", 0.5, "lb", "bacon")]
    [Arguments("¾ tsp. salt", 0.75, "tsp", "salt")]
    [Arguments("2-4 chicken breasts, shredded", 4, "", "chicken breasts")]
    [Arguments("1 to 2 cups milk", 2, "cup", "milk")]
    [Arguments("1 (14 oz) can diced tomatoes", 1, "can", "diced tomatoes")]
    [Arguments("2 lbs chicken breasts , (boneless, skinless)", 2, "lb", "chicken breasts")]
    [Arguments("1 fl oz vanilla", 1, "fl oz", "vanilla")]
    [Arguments("2 T olive oil", 2, "tbsp", "olive oil")]
    public async Task Reads_fractions_ranges_and_prep_notes(string line, double quantity, string unit, string name)
    {
        var parsed = line.ParseIngredientLine();

        await Assert.That(parsed.Quantity).IsEqualTo((decimal)quantity);
        await Assert.That(parsed.Unit).IsEqualTo(unit);
        await Assert.That(parsed.Name).IsEqualTo(name);
    }

    [Test]
    [Arguments("Zest of 1 medium orange", 1, "medium orange")]
    [Arguments("Finely grated zest and juice of 2 limes", 2, "limes")]
    [Arguments("juice from ½ lemon", 0.5, "lemon")]
    [Arguments("Zest of a lemon", 1, "lemon")]
    [Arguments("Juice of 1 to 2 limes", 2, "limes")]
    public async Task Zest_or_juice_of_a_whole_fruit_counts_the_fruit(string line, double quantity, string name)
    {
        var parsed = line.ParseIngredientLine();

        await Assert.That(parsed.Quantity).IsEqualTo((decimal)quantity);
        await Assert.That(parsed.Unit).IsEqualTo(string.Empty);
        await Assert.That(parsed.Name).IsEqualTo(name);
    }

    [Test]
    public async Task Juice_from_a_can_is_not_a_count_of_fruit()
    {
        var parsed = "Pineapple juice from a 20-oz can".ParseIngredientLine();

        await Assert.That(parsed.Quantity is null).IsTrue();
    }

    [Test]
    public async Task Zest_with_an_amount_first_keeps_its_unit()
    {
        var parsed = "1 tbsp zest of lemon".ParseIngredientLine();

        await Assert.That(parsed.Quantity).IsEqualTo(1m);
        await Assert.That(parsed.Unit).IsEqualTo("tbsp");
    }

    [Test]
    public async Task Lines_without_an_amount_are_all_name()
    {
        var salt = "salt to taste".ParseIngredientLine();

        await Assert.That(salt.Quantity is null).IsTrue();
        await Assert.That(salt.Name).IsEqualTo("salt to taste");
    }

    [Test]
    public async Task Classifies_recipes_by_whole_word_labels()
    {
        var words = new ClassifierWords
        {
            BreakfastWords = ["breakfast"],
            SnackWords = [],
            SweetWords = ["dessert", "cake"],
            DrinkWords = [],
            SlowCookerWords = ["slow cooker"],
            NotAMealWords = ["side", "sides"],
        };

        var potRoast = RecipeClassifier.Classify("Pot Roast", ["Slow-Cooker", "Dinner"], words);
        await Assert.That(potRoast.Course).IsEqualTo(RecipeCourse.Main);
        await Assert.That(potRoast.IsSlowCooker).IsTrue();
        await Assert.That(RecipeClassifier.Classify("Lemon Bars", ["Dessert"], words).Course).IsEqualTo(RecipeCourse.Sweet);
        await Assert.That(RecipeClassifier.Classify("Pancakes", ["Breakfast"], words).Course).IsEqualTo(RecipeCourse.Breakfast);
        await Assert.That(RecipeClassifier.Classify("Coleslaw", ["Sides"], words).Course).IsEqualTo(RecipeCourse.Other);

        // "cake" must not match inside "Pancakes", and names are not used to pick a course.
        await Assert.That(RecipeClassifier.Classify("Crab Cakes", ["Pancakes night"], words).Course).IsEqualTo(RecipeCourse.Main);
    }
}
